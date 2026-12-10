using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

/// <summary>Passage d'un véhicule devant la caméra d'entrée ou de sortie.</summary>
/// <param name="EncoreGaree">La voiture est toujours dans le parking : un clic la montre sur le plan.</param>
public record EvenementPlaque(DateTime Heure, bool Entree, string Plaque, int PlaceId, string Place, bool Abonne,
                              bool EncoreGaree, string Note)
{
    public string HeureTexte => Heure.ToString("HH:mm");
    public string Detail => (Entree ? "Entrée" : "Sortie") + (Abonne ? " · abonné" : "") + (Note == "" ? "" : $" · {Note}")
                            + (EncoreGaree ? " · clic : voir la voiture sur le plan" : " · véhicule sorti");
}

/// <summary>Résultat de la recherche « tapez votre plaque, retrouvez votre voiture ».</summary>
public record ResultatPlaque(string Plaque, Stationnement? Stationnement, List<string> Suggestions)
{
    public bool Trouve => Stationnement is not null;
}

/// <summary>Lecture des plaques : retrouver une voiture garée, caméra des entrées et sorties.</summary>
public static class PlaqueService
{
    /// <summary>Retrouve un véhicule garé à partir de sa plaque (complète ou partielle, ex. « 12345 »).</summary>
    public static ResultatPlaque Rechercher(string saisie)
    {
        var plaque = Libelles.NormaliserPlaque(saisie);
        using var db = new ParkingContext();
        var garees = db.Stationnements.AsNoTracking()
            .Include(s => s.Place!).ThenInclude(p => p.Niveau)
            .Include(s => s.Abonne)
            .Where(s => s.Statut != StatutStationnement.Termine)
            .ToList();

        var trouvee = garees.FirstOrDefault(s => s.Immatriculation == plaque);
        var suggestions = new List<string>();
        if (trouvee is null && plaque.Length >= 3)
        {
            var proches = garees.Where(s => s.Immatriculation.Replace("-", "").Contains(plaque.Replace("-", ""))).ToList();
            if (proches.Count == 1) trouvee = proches[0];
            else suggestions = proches.Select(s => s.Immatriculation).Take(5).ToList();
        }
        if (trouvee is not null) plaque = trouvee.Immatriculation;

        return new ResultatPlaque(plaque, trouvee, suggestions);
    }

    /// <summary>Stationnements en cours d'un niveau, par place (pour afficher les plaques sur la carte).</summary>
    public static Dictionary<int, Stationnement> GareesParPlace(int niveauId)
    {
        using var db = new ParkingContext();
        return db.Stationnements.AsNoTracking().Include(s => s.Abonne).Include(s => s.Paiement)
                 .Where(s => s.Statut != StatutStationnement.Termine && s.Place!.NiveauId == niveauId)
                 .AsEnumerable()
                 .GroupBy(s => s.PlaceId)
                 .ToDictionary(g => g.Key, g => g.First());
    }

    /// <summary>Derniers passages devant les caméras d'entrée et de sortie.</summary>
    public static List<EvenementPlaque> Evenements(int nombre = 10)
    {
        using var db = new ParkingContext();
        var depuis = DateTime.Now.AddHours(-12);
        var recents = db.Stationnements.AsNoTracking()
            .Include(s => s.Place).Include(s => s.Abonne).Include(s => s.Paiement)
            .Where(s => s.Entree >= depuis || (s.Sortie != null && s.Sortie >= depuis))
            .OrderByDescending(s => s.Id)
            .Take(400)
            .ToList();

        var evenements = new List<EvenementPlaque>();
        foreach (var s in recents)
        {
            bool abonne = s.Abonne is not null;
            bool garee = s.Statut != StatutStationnement.Termine;
            string place = s.Place?.Numero ?? "";
            if (s.Entree >= depuis)
                evenements.Add(new EvenementPlaque(s.Entree, true, s.Immatriculation, s.PlaceId, place, abonne, garee, ""));
            if (s.Sortie is DateTime sortie && sortie >= depuis)
                evenements.Add(new EvenementPlaque(sortie, false, s.Immatriculation, s.PlaceId, place, abonne, false,
                                                   s.Paiement is { TicketPerdu: true } ? "ticket perdu" : ""));
        }
        return evenements.OrderByDescending(e => e.Heure).Take(nombre).ToList();
    }
}
