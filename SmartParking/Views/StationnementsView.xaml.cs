using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Historique des stationnements récents (visiteurs et abonnés), avec filtres et recherche.</summary>
public partial class StationnementsView : UserControl, IRafraichissable
{
    private List<Stationnement> _tous = new();
    private string _signature = "";

    public StationnementsView()
    {
        InitializeComponent();
        MettreAJourBoutons();
    }

    public void Rafraichir()
    {
        _tous = StationnementService.Lister();

        // On ne redessine le tableau que si quelque chose a changé (sinon la sélection saute)
        var signature = string.Join(",", _tous.Select(s => $"{s.Id}:{s.Statut}"));
        if (signature == _signature) return;
        _signature = signature;
        AppliquerFiltre();
    }

    private void AppliquerFiltre()
    {
        if (!IsInitialized || Grille is null) return;
        int? idSelectionne = (Grille.SelectedItem as Stationnement)?.Id;
        string recherche = TxtRecherche.Text.Trim().ToLowerInvariant();

        IEnumerable<Stationnement> liste =
            FiltreEnCours.IsChecked == true ? _tous.Where(s => s.EstDansLeParking)
            : FiltrePayes.IsChecked == true ? _tous.Where(s => s.Statut == StatutStationnement.Termine)
            : FiltrePerdus.IsChecked == true ? _tous.Where(s => s.Paiement is { TicketPerdu: true })
            : _tous;
        if (recherche != "")
            liste = liste.Where(s => (s.Place?.Numero ?? "").ToLowerInvariant().Contains(recherche)
                                     || s.Immatriculation.ToLowerInvariant().Contains(recherche)
                                     || s.NumeroTicket.Contains(recherche)
                                     || s.Client.ToLowerInvariant().Contains(recherche));

        var resultat = liste.ToList();
        Grille.ItemsSource = resultat;
        Grille.SelectedItem = resultat.FirstOrDefault(s => s.Id == idSelectionne);
        TxtVide.Visibility = resultat.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MettreAJourBoutons();
    }

    private void Filtre_Changed(object sender, RoutedEventArgs e) => AppliquerFiltre();

    private void Grille_SelectionChanged(object sender, SelectionChangedEventArgs e) => MettreAJourBoutons();

    private Stationnement? Selection => Grille.SelectedItem as Stationnement;

    private void MettreAJourBoutons()
    {
        var s = Selection;
        BtnSortir.IsEnabled = s?.EstDansLeParking == true;
        BtnCarte.IsEnabled = s?.EstDansLeParking == true;
        BtnTicket.IsEnabled = s is not null;
        BtnRecu.IsEnabled = s?.Paiement is not null;

        TxtAide.Text = s switch
        {
            null => "Sélectionnez une ligne. Double-clic : voiture garée → sa place sur le plan ; sinon → le ticket.",
            { Statut: StatutStationnement.Paye, Paiement: { } p } =>
                $"Payé à {p.Date:HH:mm} : la barrière s'ouvre jusqu'à {p.LimiteSortie:HH:mm}. Double-clic : voir sur le plan.",
            { Statut: StatutStationnement.EnCours } =>
                $"Garé depuis {(DateTime.Now - s.Entree).Lisible()} sur la place {s.Place?.Numero}. Double-clic : voir sur le plan.",
            { Paiement: { TicketPerdu: true } p } =>
                $"Ticket perdu : {p.MontantStationnement:0.00} DH de stationnement + {p.FraisTicketPerdu:0.00} DH de frais.",
            _ => ""
        };
    }

    // ------------------------------------------------------------------ Actions

    /// <summary>Double-clic : une voiture encore garée est montrée sur le plan (sa place sélectionnée), sinon le ticket.</summary>
    private void Grille_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Selection is { EstDansLeParking: true })
            BtnCarte_Click(sender, e);
        else
            BtnTicket_Click(sender, e);
    }

    private void BtnCarte_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } s)
            (Window.GetWindow(this) as MainWindow)?.AfficherSurCarte(s.PlaceId);
    }

    private void BtnTicket_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } s && StationnementService.Charger(s.Id) is { } complet)
            new TicketWindow(complet) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    /// <summary>Ouvre la caisse avec ce véhicule sélectionné (temps passé, montant, ticket perdu, reçu).</summary>
    private void BtnSortir_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } s)
            (Window.GetWindow(this) as MainWindow)?.AfficherALaCaisse(s.Id);
    }

    private void BtnRecu_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } s) return;
        var paiement = PaiementService.PaiementDe(s.Id);
        if (paiement is not null)
            new RecuWindow(paiement) { Owner = Window.GetWindow(this) }.ShowDialog();
    }
}
