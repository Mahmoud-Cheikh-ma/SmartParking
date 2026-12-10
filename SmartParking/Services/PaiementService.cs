using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Tarification;

namespace SmartParking.Services;

/// <summary>
/// Détail du prix affiché à la caisse. La barrière de sortie ne s'ouvre qu'une fois le ticket payé :
/// il n'existe donc jamais de ticket impayé.
/// </summary>
/// <param name="DureePayee">Temps facturé : tout le séjour (visiteur), le temps après l'expiration (abonné),
/// ou le temps depuis le paiement (délai de sortie dépassé).</param>
public record Facture(Stationnement Stationnement, DateTime Moment, TimeSpan Duree, TimeSpan DureePayee,
                      decimal PrixHoraire, string Regle, decimal Montant, decimal FraisTicketPerdu,
                      bool InclusAbonnement, bool AbonnementExpire, bool Supplement)
{
    public decimal Total => Montant + FraisTicketPerdu;
}

/// <summary>
/// Paiement à la caisse et passage de la barrière de sortie.
/// 1. À la caisse, le visiteur paie le temps passé (+ 50 DH si le ticket est perdu).
/// 2. Il a ensuite 30 minutes pour passer la barrière. En retard : supplément à la caisse.
/// Un abonné ne paie rien : sa carte ouvre la barrière (sauf abonnement expiré pendant le stationnement).
/// </summary>
public static class PaiementService
{
    private static readonly TimeSpan DelaiSortie = TimeSpan.FromMinutes(Parametres.DelaiSortieMinutes);

    /// <summary>Frais de ticket perdu en vigueur (réglage de l'administrateur, 50 DH par défaut).</summary>
    public static decimal FraisTicketPerdu(ParkingContext db) =>
        db.Parametres.AsNoTracking().FirstOrDefault()?.FraisTicketPerdu ?? Parametres.FraisTicketPerduParDefaut;

    private static Stationnement Charger(ParkingContext db, int id, bool suivi) =>
        (suivi ? db.Stationnements : db.Stationnements.AsNoTracking())
            .Include(x => x.Place!).ThenInclude(p => p.Niveau)
            .Include(x => x.Abonne).Include(x => x.Paiement)
            .FirstOrDefault(x => x.Id == id)
        ?? throw new ParkingException("Stationnement introuvable.");

    /// <param name="ticketPerdu">Le visiteur n'a plus son ticket : + 50 DH de frais.</param>
    public static Facture Calculer(int stationnementId, bool ticketPerdu = false)
    {
        using var db = new ParkingContext();
        return Calculer(db, Charger(db, stationnementId, false), DateTime.Now, ticketPerdu);
    }

    private static Facture Calculer(ParkingContext db, Stationnement s, DateTime moment, bool ticketPerdu)
    {
        var type = s.Place?.Type ?? db.Places.Find(s.PlaceId)!.Type;
        var duree = moment - s.Entree;
        var prixHoraire = db.Tarifs.Find(type)?.PrixHoraire ?? Tarifs.PrixParDefaut[type];
        var regle = Tarifs.Pour(type);

        // Déjà payé : la barrière s'ouvre jusqu'à LimiteSortie. En retard, le temps depuis le paiement est facturé.
        if (s.Statut == StatutStationnement.Paye && s.Paiement is { } deja)
        {
            if (moment <= deja.LimiteSortie)
                return new Facture(s, moment, duree, TimeSpan.Zero, prixHoraire,
                                   $"Déjà payé : barrière ouverte jusqu'à {deja.LimiteSortie:HH:mm}", 0m, 0m, false, false, false);
            var depuisPaiement = moment - (deja.LimiteSortie - DelaiSortie);
            return new Facture(s, moment, duree, depuisPaiement, prixHoraire,
                               $"Délai de {Parametres.DelaiSortieMinutes} min dépassé : temps payé depuis le paiement",
                               regle.CalculerPrix(depuisPaiement, prixHoraire), 0m, false, false, true);
        }

        if (s.Abonne is { } abonne)
        {
            // Abonné : pas de ticket (donc pas de ticket perdu), sa carte ouvre la barrière
            if (moment <= abonne.AbonnementFin)
                return new Facture(s, moment, duree, TimeSpan.Zero, 0m, "Inclus dans l'abonnement", 0m, 0m, true, false, false);

            // L'abonnement a expiré pendant qu'il était garé : il paie seulement le temps passé après l'expiration
            var depuis = s.Entree > abonne.AbonnementFin ? s.Entree : abonne.AbonnementFin;
            var apres = moment - depuis;
            return new Facture(s, moment, duree, apres, prixHoraire,
                               $"Abonnement expiré le {abonne.AbonnementFin:dd/MM à HH:mm} : temps payé depuis l'expiration",
                               regle.CalculerPrix(apres, prixHoraire), 0m, false, true, false);
        }

        // Visiteur : le temps passé, plus les frais si le ticket est perdu
        return new Facture(s, moment, duree, duree, prixHoraire, regle.Description, regle.CalculerPrix(duree, prixHoraire),
                           ticketPerdu ? FraisTicketPerdu(db) : 0m, false, false, false);
    }

    /// <summary>
    /// Encaissement à la caisse. Visiteur : le ticket devient payé (30 min pour sortir).
    /// Délai dépassé : supplément, et un nouveau délai de 30 min. Abonné (inclus) : il sort avec sa carte.
    /// </summary>
    public static Paiement Payer(int stationnementId, MoyenPaiement moyen, bool ticketPerdu = false)
    {
        using var db = new ParkingContext();
        var s = Charger(db, stationnementId, true);
        var paiement = Encaisser(db, s, moyen, DateTime.Now, ticketPerdu);
        db.SaveChanges();
        StationnementService.MettreAJourStatuts(db);
        return paiement;
    }

    internal static Paiement Encaisser(ParkingContext db, Stationnement s, MoyenPaiement moyen, DateTime moment, bool ticketPerdu)
    {
        if (s.Statut == StatutStationnement.Termine)
            throw new ParkingException("Ce véhicule est déjà sorti du parking.");
        var facture = Calculer(db, s, moment, ticketPerdu);

        if (s.Statut == StatutStationnement.Paye)
        {
            var deja = s.Paiement!;
            if (!facture.Supplement)
                throw new ParkingException($"Déjà payé : la barrière est ouverte jusqu'à {deja.LimiteSortie:HH:mm}.");
            deja.Supplement += facture.Montant;
            deja.Montant += facture.Montant;
            deja.LimiteSortie = moment + DelaiSortie;   // nouveau délai de 30 minutes
            return deja;
        }

        // Abonné dont le stationnement est inclus : pas de caisse, sa carte ouvre la barrière tout de suite
        if (facture.InclusAbonnement)
            return Sortir(db, s, moment);

        s.Statut = StatutStationnement.Paye;
        var paiement = new Paiement
        {
            Stationnement = s,
            Montant = facture.Total,
            FraisTicketPerdu = facture.FraisTicketPerdu,
            Date = moment,
            LimiteSortie = moment + DelaiSortie,
            Moyen = moyen,
            Reference = $"PAY-{moment:yyyyMMdd-HHmmss}-{s.PlaceId:D3}"
        };
        db.Paiements.Add(paiement);
        s.Paiement = paiement;
        return paiement;
    }

    /// <summary>
    /// Le véhicule se présente à la barrière de sortie. Elle s'ouvre si le ticket est payé depuis moins de
    /// 30 minutes, ou si la carte d'abonné est valable. Sinon : ParkingException (la barrière reste fermée).
    /// </summary>
    public static Stationnement PasserBarriere(int stationnementId)
    {
        using var db = new ParkingContext();
        var s = Charger(db, stationnementId, true);
        Sortir(db, s, DateTime.Now);
        db.SaveChanges();
        StationnementService.MettreAJourStatuts(db);
        return s;
    }

    internal static Paiement Sortir(ParkingContext db, Stationnement s, DateTime moment)
    {
        switch (s.Statut)
        {
            case StatutStationnement.Termine:
                throw new ParkingException("Ce véhicule est déjà sorti du parking.");

            case StatutStationnement.Paye when moment > s.Paiement!.LimiteSortie:
                var retard = Calculer(db, s, moment, false);
                throw new ParkingException($"Délai de {Parametres.DelaiSortieMinutes} min dépassé (limite {s.Paiement.LimiteSortie:HH:mm}) : " +
                                           $"la barrière reste fermée. Supplément de {retard.Montant:0.00} DH à payer à la caisse.");

            case StatutStationnement.Paye:
                s.Sortie = moment;
                s.Statut = StatutStationnement.Termine;
                return s.Paiement!;
        }

        // Pas encore payé : seule une carte d'abonné valable ouvre la barrière
        var facture = Calculer(db, s, moment, false);
        if (!facture.InclusAbonnement)
            throw new ParkingException(s.Abonne is { } a
                ? $"Carte {a.NumeroCarte} refusée : abonnement expiré le {a.AbonnementFin:dd/MM à HH:mm}. " +
                  "Payez le temps après l'expiration à la caisse, ou renouvelez l'abonnement."
                : "Ticket non payé : la barrière reste fermée. Payez d'abord à la caisse.");

        s.Sortie = moment;
        s.Statut = StatutStationnement.Termine;
        var paiement = new Paiement
        {
            Stationnement = s, Montant = 0m, Date = moment, LimiteSortie = moment,
            Moyen = MoyenPaiement.Abonnement, Reference = $"ABO-{moment:yyyyMMdd-HHmmss}-{s.PlaceId:D3}"
        };
        db.Paiements.Add(paiement);
        s.Paiement = paiement;
        return paiement;
    }

    public static Paiement? PaiementDe(int stationnementId)
    {
        using var db = new ParkingContext();
        return db.Paiements.AsNoTracking()
                 .Include(p => p.Stationnement!).ThenInclude(s => s.Place)
                 .Include(p => p.Stationnement!).ThenInclude(s => s.Abonne)
                 .FirstOrDefault(p => p.StationnementId == stationnementId);
    }

    /// <summary>Texte du reçu (affiché à l'écran et enregistrable en .txt).</summary>
    public static string Recu(Paiement p)
    {
        var s = p.Stationnement!;
        var sb = new StringBuilder();
        sb.AppendLine("==========================================");
        sb.AppendLine("      SMART PARKING · CENTRE COMMERCIAL    ");
        sb.AppendLine("==========================================");
        sb.AppendLine($"Référence   : {p.Reference}");
        sb.AppendLine(s.Abonne is { } carte ? $"Carte       : {carte.NumeroCarte}" : $"Ticket      : {Libelles.TicketLisible(s.NumeroTicket)}");
        sb.AppendLine($"Client      : {(s.Abonne is null ? "Visiteur" : $"{s.Client} ({s.Formule})")}");
        sb.AppendLine($"Plaque      : {s.Immatriculation}");
        sb.AppendLine($"Place       : {s.Place?.Numero} ({s.Place?.Type.Libelle()})");
        sb.AppendLine("------------------------------------------");
        sb.AppendLine($"Entrée      : {s.Entree:dd/MM/yyyy HH:mm}");
        sb.AppendLine($"Payé le     : {p.Date:dd/MM/yyyy HH:mm}");
        sb.AppendLine($"Durée       : {(p.Date - s.Entree).Lisible()}");
        sb.AppendLine($"Paiement    : {p.Moyen.Libelle()}");
        sb.AppendLine("------------------------------------------");
        if (s.Abonne is { } a && p.MontantStationnement > 0)
            sb.AppendLine($"Abonnement expiré le {a.AbonnementFin:dd/MM/yyyy à HH:mm}");
        if (p.TicketPerdu || p.Supplement > 0)
            sb.AppendLine($"Stationnement   : {p.MontantStationnement,8:0.00} DH");
        if (p.TicketPerdu)
            sb.AppendLine($"Ticket perdu    : {p.FraisTicketPerdu,8:0.00} DH");
        if (p.Supplement > 0)
            sb.AppendLine($"Supplément      : {p.Supplement,8:0.00} DH");
        sb.AppendLine($"TOTAL       : {p.Montant:0.00} DH");
        sb.AppendLine("------------------------------------------");
        sb.AppendLine(s.Sortie is { } sortie
            ? $"Sortie      : {sortie:dd/MM/yyyy HH:mm}"
            : $"Sortie avant {p.LimiteSortie:HH:mm} ({Parametres.DelaiSortieMinutes} min)");
        sb.AppendLine("==========================================");
        sb.Append("     Merci de votre visite, à bientôt !    ");
        return sb.ToString();
    }
}
