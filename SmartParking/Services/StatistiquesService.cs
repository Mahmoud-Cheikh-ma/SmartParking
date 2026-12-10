using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

/// <summary>Un point d'un graphique : une étiquette et une valeur.</summary>
public record PointStat(string Label, double Valeur);

/// <summary>Occupation actuelle d'un niveau.</summary>
public record OccupationNiveau(string Niveau, int Occupees, int Total)
{
    public double Taux => Total == 0 ? 0 : 100.0 * Occupees / Total;
    public string Texte => $"{Occupees} / {Total}";
}

/// <summary>Indicateurs affichés en haut du tableau de bord.</summary>
public record Indicateurs(int Total, int Libres, int Occupees, int HorsService, double TauxOccupation,
                          decimal RecettesJour, decimal Recettes30Jours,
                          int TicketsPerdus30Jours, decimal FraisTicketsPerdus30Jours,
                          double DureeMoyenneHeures, List<OccupationNiveau> ParNiveau,
                          int AbonnementsActifs, int AbonnementsBientotExpires, decimal RecettesAbonnements30Jours);

/// <summary>Analyse des données : heures de pointe, semaine / week-end, recettes, abonnements.</summary>
public static class StatistiquesService
{
    private static readonly string[] Jours = { "Lun", "Mar", "Mer", "Jeu", "Ven", "Sam", "Dim" };

    public static Indicateurs Indicateurs()
    {
        using var db = new ParkingContext();
        var places = db.Places.AsNoTracking().Include(p => p.Niveau).ToList();
        int total = places.Count;
        int occupees = places.Count(p => p.Statut == StatutPlace.Occupee);
        int disponibles = places.Count(p => p.Statut != StatutPlace.HorsService);

        var aujourdHui = DateTime.Today;
        var il30Jours = aujourdHui.AddDays(-30);
        var paiements = db.Paiements.AsNoTracking().Where(p => p.Date >= il30Jours)
                          .Select(p => new { p.Date, p.Montant, p.FraisTicketPerdu }).ToList();
        // Argent des abonnés (cartes, mois d'abonnement, cartes perdues) : compte aussi dans les recettes
        var abonnements = db.PaiementsAbonnement.AsNoTracking().Where(p => p.Date >= il30Jours)
                            .Select(p => new { p.Date, p.Montant }).ToList();

        var durees = db.Stationnements.AsNoTracking()
            .Where(s => s.Statut == StatutStationnement.Termine && s.Entree >= il30Jours && s.Sortie != null)
            .Select(s => new { s.Entree, s.Sortie }).ToList()
            .Select(s => (s.Sortie!.Value - s.Entree).TotalHours)
            .ToList();

        var parNiveau = places.GroupBy(p => p.NiveauId)
            .Select(g => (Niveau: g.First().Niveau!, Places: g.ToList()))
            .OrderBy(x => x.Niveau.Ordre)
            .Select(x => new OccupationNiveau(x.Niveau.Nom, x.Places.Count(p => p.Statut == StatutPlace.Occupee), x.Places.Count))
            .ToList();

        // Abonnements valables aujourd'hui
        var actifs = db.Abonnes.AsNoTracking().ToList().Where(a => a.EstActif).ToList();

        return new Indicateurs(
            Total: total,
            Libres: places.Count(p => p.Statut == StatutPlace.Libre),
            Occupees: occupees,
            HorsService: places.Count(p => p.Statut == StatutPlace.HorsService),
            TauxOccupation: disponibles == 0 ? 0 : 100.0 * occupees / disponibles,
            RecettesJour: paiements.Where(p => p.Date >= aujourdHui).Sum(p => p.Montant)
                          + abonnements.Where(p => p.Date >= aujourdHui).Sum(p => p.Montant),
            Recettes30Jours: paiements.Sum(p => p.Montant) + abonnements.Sum(p => p.Montant),
            TicketsPerdus30Jours: paiements.Count(p => p.FraisTicketPerdu > 0),
            FraisTicketsPerdus30Jours: paiements.Sum(p => p.FraisTicketPerdu),
            DureeMoyenneHeures: durees.Count == 0 ? 0 : durees.Average(),
            ParNiveau: parNiveau,
            AbonnementsActifs: actifs.Count,
            AbonnementsBientotExpires: actifs.Count(a => a.ExpireBientot),
            RecettesAbonnements30Jours: abonnements.Sum(p => p.Montant));
    }

    /// <summary>
    /// Nombre de véhicules présents pendant chaque créneau d'une heure des N derniers jours.
    /// Chaque séjour ajoute 1 à toutes les heures qu'il recouvre (méthode rapide, sans double boucle).
    /// </summary>
    private static (Dictionary<DateTime, int> Presences, int TotalPlaces) Presences(int jours)
    {
        using var db = new ParkingContext();
        var debutPeriode = DateTime.Today.AddDays(-jours);
        var maintenant = DateTime.Now;
        int totalPlaces = Math.Max(1, db.Places.Count());

        var sejours = db.Stationnements.AsNoTracking()
            .Where(s => s.Entree >= debutPeriode)
            .Select(s => new { s.Entree, s.Sortie })
            .ToList();

        var presences = new Dictionary<DateTime, int>();
        foreach (var s in sejours)
        {
            var sortie = s.Sortie ?? maintenant;
            var creneau = s.Entree.Date.AddHours(s.Entree.Hour);
            for (; creneau < sortie; creneau = creneau.AddHours(1))
                presences[creneau] = presences.GetValueOrDefault(creneau) + 1;
        }
        return (presences, totalPlaces);
    }

    /// <summary>Taux d'occupation moyen (en %) pour chaque heure, sur les jours qui passent le filtre.</summary>
    private static List<PointStat> ParHeure(Dictionary<DateTime, int> presences, int totalPlaces, int jours,
                                            Func<DateTime, bool> filtreJour, int heureDebut = 0, int heureFin = 23)
    {
        var maintenant = DateTime.Now;
        var resultat = new List<PointStat>();
        for (int h = heureDebut; h <= heureFin; h++)
        {
            double somme = 0;
            int nb = 0;
            for (var jour = DateTime.Today.AddDays(-jours); jour <= DateTime.Today; jour = jour.AddDays(1))
            {
                if (!filtreJour(jour)) continue;
                var creneau = jour.AddHours(h);
                if (creneau > maintenant) continue;
                somme += Math.Min(100.0, 100.0 * presences.GetValueOrDefault(creneau) / totalPlaces);
                nb++;
            }
            resultat.Add(new PointStat($"{h}h", nb == 0 ? 0 : somme / nb));
        }
        return resultat;
    }

    private static bool EstWeekEnd(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>Taux d'occupation moyen par heure (tous les jours) sur 30 jours.</summary>
    public static List<PointStat> OccupationParHeure(int jours = 30)
    {
        var (presences, total) = Presences(jours);
        return ParHeure(presences, total, jours, _ => true);
    }

    /// <summary>Semaine (lundi–vendredi) et week-end comparés, de 8 h à 23 h.</summary>
    public static (List<PointStat> Semaine, List<PointStat> WeekEnd) ComparaisonSemaineWeekEnd(int jours = 30)
    {
        var (presences, total) = Presences(jours);
        return (ParHeure(presences, total, jours, d => !EstWeekEnd(d), 8, 23),
                ParHeure(presences, total, jours, EstWeekEnd, 8, 23));
    }

    /// <summary>Taux d'occupation moyen de chaque jour de la semaine, pendant les heures d'ouverture (9 h–22 h).</summary>
    public static List<PointStat> OccupationParJourSemaine(int jours = 30)
    {
        var (presences, total) = Presences(jours);
        var maintenant = DateTime.Now;
        var resultat = new List<PointStat>();
        for (int j = 0; j < 7; j++)
        {
            var jourVoulu = (DayOfWeek)((j + 1) % 7); // lundi … dimanche
            var valeurs = new List<double>();
            for (var jour = DateTime.Today.AddDays(-jours); jour <= DateTime.Today; jour = jour.AddDays(1))
            {
                if (jour.DayOfWeek != jourVoulu) continue;
                for (int h = 9; h <= 21; h++)
                {
                    var creneau = jour.AddHours(h);
                    if (creneau > maintenant) continue;
                    valeurs.Add(Math.Min(100.0, 100.0 * presences.GetValueOrDefault(creneau) / total));
                }
            }
            resultat.Add(new PointStat(Jours[j], valeurs.Count == 0 ? 0 : valeurs.Average()));
        }
        return resultat;
    }

    /// <summary>Recettes de chaque jour, stationnements + abonnés (les jours sans paiement valent 0).</summary>
    public static List<PointStat> RecettesParJour(int jours = 14)
    {
        using var db = new ParkingContext();
        var debut = DateTime.Today.AddDays(-(jours - 1));
        var parJour = db.Paiements.AsNoTracking().Where(p => p.Date >= debut)
            .Select(p => new { p.Date, p.Montant }).ToList()
            .Concat(db.PaiementsAbonnement.AsNoTracking().Where(p => p.Date >= debut)
                      .Select(p => new { p.Date, p.Montant }).ToList())
            .GroupBy(p => p.Date.Date)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Montant));

        return Enumerable.Range(0, jours)
            .Select(i => debut.AddDays(i))
            .Select(d => new PointStat(d.ToString("dd/MM"), (double)parJour.GetValueOrDefault(d)))
            .ToList();
    }

    /// <summary>Les N heures les plus chargées.</summary>
    public static List<PointStat> HeuresDePointe(List<PointStat> occupation, int nombre = 3) =>
        occupation.OrderByDescending(p => p.Valeur).Take(nombre).ToList();

    /// <summary>Part de chaque moyen de paiement (en %) sur 30 jours : caisse et paiements des abonnés
    /// (sans les sorties d'abonnés à 0 DH).</summary>
    public static List<PointStat> RepartitionPaiements()
    {
        using var db = new ParkingContext();
        var debut = DateTime.Today.AddDays(-30);
        var moyens = db.Paiements.AsNoTracking()
            .Where(p => p.Date >= debut && p.Moyen != MoyenPaiement.Abonnement)
            .Select(p => p.Moyen).ToList()
            .Concat(db.PaiementsAbonnement.AsNoTracking().Where(p => p.Date >= debut).Select(p => p.Moyen).ToList())
            .ToList();
        if (moyens.Count == 0) return new();
        return moyens.GroupBy(m => m)
                     .Select(g => new PointStat(g.Key.Libelle(), 100.0 * g.Count() / moyens.Count))
                     .OrderByDescending(p => p.Valeur)
                     .ToList();
    }
}
