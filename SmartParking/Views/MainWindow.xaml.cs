using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Les écrans qui veulent être redessinés à chaque mise à jour temps réel implémentent cette interface.</summary>
public interface IRafraichissable
{
    void Rafraichir();
}

/// <summary>Fenêtre principale : menu à gauche, écran courant à droite.</summary>
public partial class MainWindow : Window
{
    // Chaque écran est créé une seule fois puis réutilisé
    private readonly Dictionary<RadioButton, Func<UserControl>> _fabriques;
    private readonly Dictionary<RadioButton, UserControl> _ecrans = new();
    private bool _deconnexion;

    public MainWindow()
    {
        InitializeComponent();

        var admin = Session.AdminConnecte!;
        TxtBienvenue.Text = $"Bonjour, {admin.Prenom}";

        _fabriques = new()
        {
            [MenuCarte] = () => new CarteView(),
            [MenuStationnements] = () => new StationnementsView(),
            [MenuCaisse] = () => new CaisseView(),
            [MenuDashboard] = () => new DashboardView(),
            [MenuGestion] = () => new GestionView()
        };
        ChkSimulation.IsChecked = MoteurTempsReel.SimulationActive;

        // Message de bienvenue (s'efface après quelques secondes)
        TxtAccueil.Text = $"Bienvenue, {admin.Prenom}";
        TxtAccueilDetail.Text = "Tout le parking en temps réel : abonnés au niveau 1, visiteurs aux niveaux 2 et 3.";
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        MoteurTempsReel.EtatChange += SurEtatChange;
        MoteurTempsReel.Demarrer();
        MenuCarte.IsChecked = true;

        // Le message de bienvenue s'efface après 4 secondes
        var fondu = new DoubleAnimation(1, 0, TimeSpan.FromSeconds(1)) { BeginTime = TimeSpan.FromSeconds(4) };
        fondu.Completed += (_, _) => Accueil.Visibility = Visibility.Collapsed;
        Accueil.BeginAnimation(OpacityProperty, fondu);
    }

    private void Menu_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton menu || _fabriques is null) return;

        if (!_ecrans.TryGetValue(menu, out var ecran))
        {
            ecran = _fabriques[menu]();
            _ecrans[menu] = ecran;
        }
        Contenu.Content = ecran;
        (ecran as IRafraichissable)?.Rafraichir();

        // Fond : celui du niveau affiché pour la carte, le fond sombre ailleurs
        ZonePrincipale.Background = ecran is CarteView carte ? carte.FondNiveau : (Brush)FindResource("FondPage");

        TxtTitrePage.Text = menu.Name switch
        {
            nameof(MenuCarte) => "Carte du parking",
            nameof(MenuStationnements) => "Stationnements",
            nameof(MenuCaisse) => "Caisse",
            nameof(MenuDashboard) => "Tableau de bord",
            _ => "Gestion"
        };
    }

    /// <summary>Appelé par la carte quand on change de niveau (marbre pour le niveau des abonnés, béton sinon).</summary>
    public void DefinirFond(Brush fond)
    {
        if (Contenu.Content is CarteView) ZonePrincipale.Background = fond;
    }

    /// <summary>Affiche la carte sur le niveau de la place demandée, avec cette place sélectionnée.</summary>
    public void AfficherSurCarte(int placeId)
    {
        MenuCarte.IsChecked = true;
        if (_ecrans.TryGetValue(MenuCarte, out var ecran) && ecran is CarteView carte)
            carte.Localiser(placeId);
    }

    /// <summary>Ouvre la caisse avec ce véhicule sélectionné (temps passé, montant, ticket perdu, reçu).</summary>
    public void AfficherALaCaisse(int stationnementId)
    {
        MenuCaisse.IsChecked = true;
        if (_ecrans.TryGetValue(MenuCaisse, out var ecran) && ecran is CaisseView caisse)
            caisse.Selectionner(stationnementId);
    }

    /// <summary>Appelé par le moteur temps réel toutes les 3 secondes.</summary>
    private void SurEtatChange(object? sender, EventArgs e)
    {
        var comptes = ParkingService.Compter();
        int total = comptes.Values.Sum();
        TxtLibres.Text = $"{comptes[StatutPlace.Libre]} libres / {total}";
        TxtOccupees.Text = $"{comptes[StatutPlace.Occupee]} occupées";
        TxtHeure.Text = DateTime.Now.ToString("HH:mm");

        (Contenu.Content as IRafraichissable)?.Rafraichir();
    }

    private void ChkSimulation_Changed(object sender, RoutedEventArgs e) =>
        MoteurTempsReel.SimulationActive = ChkSimulation.IsChecked == true;

    private void BtnDeconnexion_Click(object sender, RoutedEventArgs e) => Deconnecter();

    public void Deconnecter()
    {
        _deconnexion = true;
        Session.AdminConnecte = null;
        new LoginWindow().Show();
        Close();
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        MoteurTempsReel.EtatChange -= SurEtatChange;
        MoteurTempsReel.Arreter();
        if (!_deconnexion) Application.Current.Shutdown();
    }
}
