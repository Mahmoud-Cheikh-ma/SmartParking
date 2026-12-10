using System.Windows;
using System.Windows.Controls;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Tableau de bord administrateur : indicateurs en temps réel, heures de pointe, semaine / week-end.</summary>
public partial class DashboardView : UserControl, IRafraichissable
{
    private DateTime _derniersGraphiques = DateTime.MinValue;

    public DashboardView()
    {
        InitializeComponent();
    }

    public void Rafraichir()
    {
        // Les indicateurs changent toutes les 3 s ; les graphiques (plus coûteux) toutes les 30 s
        var k = StatistiquesService.Indicateurs();
        KpiTaux.Text = $"{k.TauxOccupation:0} %";
        BarreTaux.Value = k.TauxOccupation;
        KpiLibres.Text = $"{k.Libres} / {k.Total}";
        KpiDetailPlaces.Text = $"{k.Occupees} occupées · {k.HorsService} hors service";
        KpiRecettes.Text = $"{k.RecettesJour:N0} DH";
        KpiRecettes30.Text = $"{k.Recettes30Jours:N0} DH sur 30 jours, dont {k.RecettesAbonnements30Jours:N0} DH d'abonnés " +
                             $"et {k.FraisTicketsPerdus30Jours:N0} DH " +
                             $"de tickets perdus ({k.TicketsPerdus30Jours})";
        KpiAbonnements.Text = k.AbonnementsActifs.ToString();
        KpiAbonnementsDetail.Text = $"{k.RecettesAbonnements30Jours:N0} DH encaissés en 30 jours" +
                                    (k.AbonnementsBientotExpires > 0 ? $" · {k.AbonnementsBientotExpires} expirent dans 7 jours" : "");
        KpiDureeMoyenne.Text = TimeSpan.FromHours(k.DureeMoyenneHeures).Lisible();
        KpiDuree.Text = $"par visite · {k.TicketsPerdus30Jours} tickets perdus en 30 jours";
        ListeNiveaux.ItemsSource = k.ParNiveau;

        if (DateTime.Now - _derniersGraphiques > TimeSpan.FromSeconds(30))
            ChargerGraphiques();
    }

    private void ChargerGraphiques()
    {
        _derniersGraphiques = DateTime.Now;

        var occupation = StatistiquesService.OccupationParHeure();
        GraphOccupation.Points = occupation;

        ListePointe.ItemsSource = StatistiquesService.HeuresDePointe(occupation)
            .Select(p => new PointStat($"{p.Label} – {int.Parse(p.Label.TrimEnd('h')) + 1}h", p.Valeur))
            .ToList();

        var creuse = occupation.Where(p => int.Parse(p.Label.TrimEnd('h')) is >= 10 and <= 21)
                               .OrderBy(p => p.Valeur).FirstOrDefault();
        TxtConseil.Text = creuse is null ? "" :
            $"Heure la plus calme pendant l'ouverture : {creuse.Label} ({creuse.Valeur:0} %). " +
            "Idée : un tarif réduit à ce moment pour mieux répartir les visiteurs.";

        // Semaine contre week-end
        var (semaine, weekEnd) = StatistiquesService.ComparaisonSemaineWeekEnd();
        GraphSemaine.Points = semaine;
        GraphSemaine.Points2 = weekEnd;
        double moySemaine = semaine.Average(p => p.Valeur), moyWeekEnd = weekEnd.Average(p => p.Valeur);
        var picWeekEnd = weekEnd.OrderByDescending(p => p.Valeur).First();
        TxtComparaison.Text = moyWeekEnd >= moySemaine
            ? $"Le week-end est plus chargé : {moyWeekEnd:0} % en moyenne contre {moySemaine:0} % en semaine (pic le week-end à {picWeekEnd.Label})."
            : $"La semaine est plus chargée : {moySemaine:0} % en moyenne contre {moyWeekEnd:0} % le week-end.";

        var jours = StatistiquesService.OccupationParJourSemaine();
        GraphJours.Points = jours;
        var jourMax = jours.OrderByDescending(j => j.Valeur).First();
        TxtJourMax.Text = $"Jour le plus fréquenté : {jourMax.Label} ({jourMax.Valeur:0} % entre 9 h et 22 h). " +
                          "Prévoir plus d'agents ce jour-là.";

        GraphRecettes.Points = StatistiquesService.RecettesParJour();
        ListePaiements.ItemsSource = StatistiquesService.RepartitionPaiements();
    }

    private void BtnActualiser_Click(object sender, RoutedEventArgs e)
    {
        _derniersGraphiques = DateTime.MinValue;
        Rafraichir();
    }
}
