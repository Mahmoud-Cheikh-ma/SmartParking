using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Tarification;

namespace SmartParking.Services;

/// <summary>Places libres d'un niveau (panneaux lumineux à l'entrée et sur la carte).</summary>
public record EtatNiveau(int NiveauId, int Ordre, string Nom, bool ReserveAbonnes, int Libres, int Total)
{
    public bool Complet => Libres == 0;
}

/// <summary>Lecture de l'état du parking, tarifs, réglages et gestion des places.</summary>
public static class ParkingService
{
    public static List<Niveau> Niveaux()
    {
        using var db = new ParkingContext();
        return db.Niveaux.AsNoTracking().OrderBy(n => n.Ordre).ToList();
    }

    public static List<Place> Places(int niveauId)
    {
        using var db = new ParkingContext();
        return db.Places.AsNoTracking()
                 .Where(p => p.NiveauId == niveauId)
                 .OrderBy(p => p.Numero)
                 .ToList();
    }

    public static Place? Place(int placeId)
    {
        using var db = new ParkingContext();
        return db.Places.AsNoTracking().Include(p => p.Niveau).FirstOrDefault(p => p.Id == placeId);
    }

    /// <summary>Nombre de places par statut, pour tout le parking ou un niveau.</summary>
    public static Dictionary<StatutPlace, int> Compter(int? niveauId = null)
    {
        using var db = new ParkingContext();
        var requete = db.Places.AsNoTracking();
        if (niveauId is int id) requete = requete.Where(p => p.NiveauId == id);
        var comptes = requete.GroupBy(p => p.Statut)
                             .Select(g => new { g.Key, Nombre = g.Count() })
                             .ToDictionary(x => x.Key, x => x.Nombre);
        foreach (var s in Enum.GetValues<StatutPlace>())
            comptes.TryAdd(s, 0);
        return comptes;
    }

    /// <summary>Places libres de chaque niveau, dans l'ordre des niveaux.</summary>
    public static List<EtatNiveau> EtatNiveaux()
    {
        using var db = new ParkingContext();
        var places = db.Places.AsNoTracking().Select(p => new { p.NiveauId, p.Statut }).ToList();
        return db.Niveaux.AsNoTracking().OrderBy(n => n.Ordre).ToList()
                 .Select(n => new EtatNiveau(n.Id, n.Ordre, n.Nom, n.ReserveAbonnes,
                                             places.Count(p => p.NiveauId == n.Id && p.Statut == StatutPlace.Libre),
                                             places.Count(p => p.NiveauId == n.Id)))
                 .ToList();
    }

    public static void ChangerHorsService(int placeId, bool horsService)
    {
        using var db = new ParkingContext();
        var place = db.Places.Find(placeId) ?? throw new ParkingException("Place introuvable.");
        if (horsService && db.Stationnements.Any(s => s.PlaceId == placeId && s.Statut != StatutStationnement.Termine))
            throw new ParkingException("Impossible : un véhicule est actuellement garé sur cette place.");
        place.HorsService = horsService;
        db.SaveChanges();
        StationnementService.MettreAJourStatuts(db);
    }

    // ---------- Tarifs ----------

    public static List<TarifConfig> TarifsActuels()
    {
        using var db = new ParkingContext();
        return db.Tarifs.AsNoTracking().ToList().OrderBy(t => (int)t.Type).ToList();
    }

    public static void EnregistrerTarifs(IEnumerable<TarifConfig> tarifs)
    {
        using var db = new ParkingContext();
        foreach (var t in tarifs)
        {
            if (t.PrixHoraire < 0)
                throw new ParkingException($"Le prix du type {t.Type.Libelle()} ne peut pas être négatif.");
            var existant = db.Tarifs.Find(t.Type);
            if (existant is null) db.Tarifs.Add(new TarifConfig { Type = t.Type, PrixHoraire = t.PrixHoraire });
            else existant.PrixHoraire = t.PrixHoraire;
        }
        db.SaveChanges();
    }

    public static decimal PrixHoraire(TypePlace type)
    {
        using var db = new ParkingContext();
        return db.Tarifs.Find(type)?.PrixHoraire ?? Tarifs.PrixParDefaut[type];
    }

    /// <summary>Prix estimé d'un stationnement (utilise la règle polymorphe du type de place).</summary>
    public static decimal EstimerPrix(TypePlace type, TimeSpan duree) =>
        Tarifs.Pour(type).CalculerPrix(duree, PrixHoraire(type));

    // ---------- Réglages : frais de ticket perdu, prix de la carte et de l'abonnement ----------

    public static Parametres Reglages()
    {
        using var db = new ParkingContext();
        return db.Parametres.AsNoTracking().FirstOrDefault() ?? new Parametres();
    }

    public static void EnregistrerReglages(decimal fraisTicketPerdu, decimal prixAbonnement, decimal prixCarte)
    {
        if (fraisTicketPerdu < 0 || prixAbonnement < 0 || prixCarte < 0)
            throw new ParkingException("Les montants ne peuvent pas être négatifs.");
        using var db = new ParkingContext();
        var p = db.Parametres.FirstOrDefault();
        if (p is null) db.Parametres.Add(p = new Parametres());
        p.FraisTicketPerdu = fraisTicketPerdu;
        p.PrixAbonnementMensuel = prixAbonnement;
        p.PrixCarte = prixCarte;
        db.SaveChanges();
    }
}
