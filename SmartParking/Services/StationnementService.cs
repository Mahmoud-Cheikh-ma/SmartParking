using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

/// <summary>
/// Entrées et sorties du parking. Il n'y a pas de réservation : la première voiture arrivée prend la place.
/// À l'entrée, un visiteur prend un ticket (numéro + code-barres) ; un abonné passe sa carte,
/// qui n'ouvre la barrière que si l'abonnement est valable.
/// </summary>
public static class StationnementService
{
    /// <summary>Un véhicule entre et se gare sur une place. Renvoie le stationnement (son ticket).</summary>
    /// <param name="cartePmrPresentee">L'agent a vu une carte PMR (pour un visiteur).</param>
    public static Stationnement Entrer(string immatriculation, int placeId, bool cartePmrPresentee = false)
    {
        var plaque = Libelles.NormaliserPlaque(immatriculation);
        if (!Libelles.PlaqueValide(plaque))
            throw new ParkingException("Plaque invalide. Exemple : 12345-A-6.");

        using var db = new ParkingContext();
        var place = db.Places.Include(p => p.Niveau).FirstOrDefault(p => p.Id == placeId)
                    ?? throw new ParkingException("Place introuvable.");
        if (place.HorsService)
            throw new ParkingException("Cette place est hors service.");
        if (db.Stationnements.Any(s => s.PlaceId == placeId && s.Statut != StatutStationnement.Termine))
            throw new ParkingException("Cette place vient d'être prise : la première voiture arrivée est servie.");
        if (db.Stationnements.Any(s => s.Immatriculation == plaque && s.Statut != StatutStationnement.Termine))
            throw new ParkingException($"Le véhicule {plaque} est déjà dans le parking.");

        // La plaque appartient-elle à un abonné ?
        var abonne = db.Abonnes.FirstOrDefault(a => a.Immatriculation == plaque);

        // Abonnement expiré : la carte est refusée, la barrière ne s'ouvre pas
        if (abonne is { EstActif: false })
            throw new ParkingException($"Carte {abonne.NumeroCarte} refusée : abonnement expiré le " +
                                       $"{abonne.AbonnementFin:dd/MM/yyyy à HH:mm}. La barrière ne s'ouvre pas. " +
                                       "Renouvelez l'abonnement dans l'écran Gestion.");

        // Niveau 1 : réservé aux abonnés
        if (place.Niveau is { ReserveAbonnes: true } && abonne is null)
            throw new ParkingException("Le niveau 1 est réservé aux abonnés : la barrière ne s'ouvre qu'avec une carte d'abonné.");
        if (place.Type == TypePlace.Handicape && !(abonne?.CartePmr ?? false) && !cartePmrPresentee)
            throw new ParkingException("Place PMR : une carte de stationnement pour personne à mobilité réduite est obligatoire.");

        var stationnement = new Stationnement
        {
            PlaceId = placeId,
            AbonneId = abonne?.Id,
            Immatriculation = plaque,
            Entree = DateTime.Now,
            Statut = StatutStationnement.EnCours,
            EntreeManuelle = true
        };
        db.Stationnements.Add(stationnement);
        db.SaveChanges();
        MettreAJourStatuts(db);
        return Charger(stationnement.Id)!;
    }

    /// <summary>Un stationnement avec sa place, son niveau, son abonné et son paiement.</summary>
    public static Stationnement? Charger(int id)
    {
        using var db = new ParkingContext();
        return db.Stationnements.AsNoTracking()
                 .Include(s => s.Place!).ThenInclude(p => p.Niveau)
                 .Include(s => s.Abonne).Include(s => s.Paiement)
                 .FirstOrDefault(s => s.Id == id);
    }

    /// <summary>Retrouve un stationnement à partir du numéro imprimé sur le ticket (ou lu dans le code-barres).</summary>
    public static Stationnement? ParTicket(string numero) =>
        Stationnement.IdDepuisTicket(numero) is int id ? Charger(id) : null;

    /// <summary>Historique des stationnements, du plus récent au plus ancien.</summary>
    public static List<Stationnement> Lister(int maximum = 400)
    {
        using var db = new ParkingContext();
        return db.Stationnements.AsNoTracking()
                 .Include(s => s.Place).Include(s => s.Paiement).Include(s => s.Abonne)
                 .OrderByDescending(s => s.Entree)
                 .Take(maximum)
                 .ToList();
    }

    /// <summary>Véhicules actuellement dans le parking (garés, ou payés et pas encore sortis), du plus récent au plus ancien.</summary>
    public static List<Stationnement> DansLeParking()
    {
        using var db = new ParkingContext();
        return db.Stationnements.AsNoTracking()
                 .Include(s => s.Place!).ThenInclude(p => p.Niveau)
                 .Include(s => s.Abonne).Include(s => s.Paiement)
                 .Where(s => s.Statut != StatutStationnement.Termine)
                 .OrderByDescending(s => s.Entree)
                 .ToList();
    }

    /// <summary>Appelée toutes les 3 secondes : recalcule le statut de chaque place.</summary>
    public static void MettreAJourStatuts(ParkingContext db)
    {
        var occupees = db.Stationnements
            .Where(s => s.Statut != StatutStationnement.Termine)
            .Select(s => s.PlaceId)
            .ToHashSet();

        foreach (var place in db.Places)
        {
            place.Statut = place.HorsService ? StatutPlace.HorsService
                         : occupees.Contains(place.Id) ? StatutPlace.Occupee
                         : StatutPlace.Libre;
        }
        db.SaveChanges();
    }
}
