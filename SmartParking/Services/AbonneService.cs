using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

/// <summary>
/// Gestion des abonnés : liste, inscription (carte + 1, 3 ou 12 mois), renouvellement, carte perdue, carte PMR.
/// Chaque encaissement est enregistré (PaiementAbonnement) : il compte dans les recettes et donne un reçu.
/// </summary>
public static class AbonneService
{
    /// <summary>Durées proposées. 12 mois = 10 mois payés (2 mois offerts).</summary>
    public static readonly int[] Durees = { 1, 3, 12 };

    public static List<Abonne> Lister()
    {
        using var db = new ParkingContext();
        return db.Abonnes.AsNoTracking().OrderBy(a => a.Nom).ThenBy(a => a.Prenom).ToList();
    }

    /// <summary>Abonné à qui appartient cette plaque (null si la plaque est celle d'un visiteur).</summary>
    public static Abonne? ParPlaque(string immatriculation)
    {
        var plaque = Libelles.NormaliserPlaque(immatriculation);
        using var db = new ParkingContext();
        return db.Abonnes.AsNoTracking().FirstOrDefault(a => a.Immatriculation == plaque);
    }

    /// <summary>Prix de la carte (une fois) et d'un mois d'abonnement (réglages de l'administrateur).</summary>
    public static (decimal PrixCarte, decimal PrixMois) Prix()
    {
        using var db = new ParkingContext();
        var r = db.Parametres.AsNoTracking().FirstOrDefault() ?? new Parametres();
        return (r.PrixCarte, r.PrixAbonnementMensuel);
    }

    /// <summary>Prix d'une durée : 1 mois, 3 mois, ou 12 mois au prix de 10.</summary>
    public static decimal PrixPour(int mois) => Prix().PrixMois * (mois == 12 ? 10 : mois);

    public static string LibelleDuree(int mois) => mois == 12 ? "12 mois (10 payés)" : $"{mois} mois";

    /// <summary>Nouvel abonné : il paie la carte + la durée choisie, et son abonnement commence maintenant.</summary>
    public static PaiementAbonnement Ajouter(string prenom, string nom, string immatriculation, bool cartePmr,
                                             int mois = 1, MoyenPaiement moyen = MoyenPaiement.CarteBancaire)
    {
        if (string.IsNullOrWhiteSpace(prenom) || string.IsNullOrWhiteSpace(nom))
            throw new ParkingException("Le nom et le prénom de l'abonné sont obligatoires.");
        var plaque = Libelles.NormaliserPlaque(immatriculation);
        if (!Libelles.PlaqueValide(plaque))
            throw new ParkingException("Plaque invalide. Exemple : 12345-A-6.");
        VerifierDuree(mois);

        using var db = new ParkingContext();
        if (db.Abonnes.Any(a => a.Immatriculation == plaque))
            throw new ParkingException($"La plaque {plaque} appartient déjà à un abonné.");

        var maintenant = Maintenant();
        var abonne = new Abonne
        {
            Prenom = prenom.Trim(), Nom = nom.Trim(), Immatriculation = plaque, CartePmr = cartePmr,
            AbonnementDebut = maintenant,
            AbonnementFin = maintenant.AddMonths(mois)
        };
        db.Abonnes.Add(abonne);
        db.SaveChanges();   // l'Id est connu : le numéro de carte aussi

        var (prixCarte, _) = Prix();
        var paiement = Encaisser(db, abonne, $"Carte + {LibelleDuree(mois)}", mois, prixCarte + PrixPour(mois), moyen, maintenant);
        db.SaveChanges();
        return paiement;
    }

    /// <summary>
    /// Prolonge l'abonnement de 1, 3 ou 12 mois. S'il est encore valable, les mois s'ajoutent à la fin ;
    /// s'il a expiré, la nouvelle période commence maintenant.
    /// </summary>
    public static PaiementAbonnement Renouveler(int abonneId, int mois = 1, MoyenPaiement moyen = MoyenPaiement.CarteBancaire)
    {
        VerifierDuree(mois);
        using var db = new ParkingContext();
        var a = db.Abonnes.Find(abonneId) ?? throw new ParkingException("Abonné introuvable.");
        var maintenant = Maintenant();
        if (a.EstActif)
            a.AbonnementFin = a.AbonnementFin.AddMonths(mois);
        else
        {
            a.AbonnementDebut = maintenant;
            a.AbonnementFin = maintenant.AddMonths(mois);
        }
        var paiement = Encaisser(db, a, LibelleDuree(mois), mois, PrixPour(mois), moyen, maintenant);
        db.SaveChanges();
        return paiement;
    }

    /// <summary>Carte perdue : nouvelle carte payante, nouveau numéro. L'ancienne carte n'ouvre plus la barrière.</summary>
    public static PaiementAbonnement CartePerdue(int abonneId, MoyenPaiement moyen = MoyenPaiement.CarteBancaire)
    {
        using var db = new ParkingContext();
        var a = db.Abonnes.Find(abonneId) ?? throw new ParkingException("Abonné introuvable.");
        string ancienne = a.NumeroCarte;
        a.VersionCarte++;
        var paiement = Encaisser(db, a, $"Carte perdue (ancienne {ancienne} bloquée)", 0, Prix().PrixCarte, moyen, Maintenant());
        db.SaveChanges();
        return paiement;
    }

    private static PaiementAbonnement Encaisser(ParkingContext db, Abonne a, string motif, int mois, decimal montant,
                                                MoyenPaiement moyen, DateTime date)
    {
        var paiement = new PaiementAbonnement
        {
            Abonne = a, AbonneId = a.Id, Date = date, Motif = motif, Mois = mois, Montant = montant, Moyen = moyen,
            NumeroCarte = a.NumeroCarte, ValableJusquau = a.AbonnementFin,
            Reference = $"ABO-{date:yyyyMMdd-HHmmss}-{a.Id:D4}"
        };
        db.PaiementsAbonnement.Add(paiement);
        return paiement;
    }

    private static void VerifierDuree(int mois)
    {
        if (!Durees.Contains(mois))
            throw new ParkingException("Durée possible : 1, 3 ou 12 mois.");
    }

    /// <summary>Historique des paiements d'un abonné, du plus récent au plus ancien.</summary>
    public static List<PaiementAbonnement> Paiements(int abonneId)
    {
        using var db = new ParkingContext();
        return db.PaiementsAbonnement.AsNoTracking().Include(p => p.Abonne)
                 .Where(p => p.AbonneId == abonneId).OrderByDescending(p => p.Date).ToList();
    }

    /// <summary>Enregistre la carte PMR de chaque abonné (cases cochées dans l'écran Gestion).</summary>
    public static void EnregistrerCartesPmr(IEnumerable<Abonne> abonnes)
    {
        using var db = new ParkingContext();
        foreach (var a in abonnes)
            if (db.Abonnes.Find(a.Id) is { } existant)
                existant.CartePmr = a.CartePmr;
        db.SaveChanges();
    }

    /// <summary>Texte du reçu d'un paiement d'abonné (affiché, imprimable, enregistrable en .txt).</summary>
    public static string Recu(PaiementAbonnement p)
    {
        var sb = new StringBuilder();
        sb.AppendLine("==========================================");
        sb.AppendLine("      SMART PARKING · CENTRE COMMERCIAL    ");
        sb.AppendLine("           REÇU D'ABONNEMENT               ");
        sb.AppendLine("==========================================");
        sb.AppendLine($"Référence   : {p.Reference}");
        sb.AppendLine($"Date        : {p.Date:dd/MM/yyyy HH:mm}");
        sb.AppendLine($"Abonné      : {p.Abonne?.NomComplet}");
        sb.AppendLine($"Plaque      : {p.Abonne?.Immatriculation}");
        sb.AppendLine($"Carte       : {p.NumeroCarte}");
        sb.AppendLine("------------------------------------------");
        sb.AppendLine($"Objet       : {p.Motif}");
        sb.AppendLine($"Paiement    : {p.Moyen.Libelle()}");
        sb.AppendLine($"TOTAL       : {p.Montant:0.00} DH");
        sb.AppendLine("------------------------------------------");
        sb.AppendLine($"Valable jusqu'au {p.ValableJusquau:dd/MM/yyyy à HH:mm}");
        sb.AppendLine("La carte ouvre la barrière à tous les niveaux.");
        sb.AppendLine("==========================================");
        sb.Append("            Merci de votre confiance        ");
        return sb.ToString();
    }

    /// <summary>L'heure actuelle, à la minute (les secondes ne servent à rien sur une carte d'abonné).</summary>
    private static DateTime Maintenant()
    {
        var n = DateTime.Now;
        return new DateTime(n.Year, n.Month, n.Day, n.Hour, n.Minute, 0);
    }
}
