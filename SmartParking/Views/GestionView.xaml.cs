using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SmartParking.Data;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Gestion : tarifs, prix (ticket perdu, carte, abonnement), abonnés et leurs paiements, réinitialisation.</summary>
public partial class GestionView : UserControl, IRafraichissable
{
    private bool _charge;

    public GestionView()
    {
        InitializeComponent();
        CmbDuree.ItemsSource = AbonneService.Durees.Select(m => new KeyValuePair<int, string>(m, AbonneService.LibelleDuree(m))).ToList();
        CmbDuree.DisplayMemberPath = "Value";
        CmbDuree.SelectedIndex = 0;
        CmbMoyen.ItemsSource = new[] { MoyenPaiement.CarteBancaire, MoyenPaiement.Especes, MoyenPaiement.PaiementMobile };
        CmbMoyen.SelectedIndex = 0;
    }

    /// <summary>On charge une seule fois (sinon les modifications en cours seraient effacées toutes les 3 secondes).</summary>
    public void Rafraichir()
    {
        if (_charge) return;
        _charge = true;
        Charger();
    }

    private void Charger()
    {
        GrilleTarifs.ItemsSource = ParkingService.TarifsActuels();
        var reglages = ParkingService.Reglages();
        TxtFrais.Text = reglages.FraisTicketPerdu.ToString("0.00");
        TxtPrixCarte.Text = reglages.PrixCarte.ToString("0.00");
        TxtPrixAbonnement.Text = reglages.PrixAbonnementMensuel.ToString("0.00");
        ChargerAbonnes();
    }

    private void ChargerAbonnes(int? selection = null)
    {
        var abonnes = AbonneService.Lister();
        GrilleAbonnes.ItemsSource = abonnes;
        GrilleAbonnes.SelectedItem = abonnes.FirstOrDefault(a => a.Id == selection);
        TxtResume.Text = $"{abonnes.Count(a => a.EstActif)} actifs · {abonnes.Count(a => !a.EstActif)} expirés";
        AfficherSelection();
    }

    // ------------------------------------------------------------ Encaissements des abonnés

    private Abonne? AbonneChoisi => GrilleAbonnes.SelectedItem as Abonne;
    private int DureeChoisie => CmbDuree.SelectedItem is KeyValuePair<int, string> d ? d.Key : 1;
    private MoyenPaiement MoyenChoisi => CmbMoyen.SelectedItem is MoyenPaiement m ? m : MoyenPaiement.CarteBancaire;

    private void GrilleAbonnes_SelectionChanged(object sender, SelectionChangedEventArgs e) => AfficherSelection();
    private void Encaissement_Changed(object sender, SelectionChangedEventArgs e) => AfficherSelection();

    /// <summary>Textes des boutons selon l'abonné choisi, la durée et les prix.</summary>
    private void AfficherSelection()
    {
        if (!IsInitialized || TxtTitreNouvel is null) return;
        var (carte, _) = AbonneService.Prix();
        int mois = DureeChoisie;
        decimal prixDuree = AbonneService.PrixPour(mois);
        TxtTitreNouvel.Text = $"Nouvel abonné : carte {carte:0} DH + {AbonneService.LibelleDuree(mois)} {prixDuree:0} DH " +
                              $"= {carte + prixDuree:0} DH";

        var a = AbonneChoisi;
        TxtSelection.Text = a is null
            ? "Sélectionnez un abonné dans la liste pour le renouveler ou remplacer sa carte."
            : $"{a.NomComplet} · carte {a.NumeroCarte} · {a.EtatAbonnement}";
        BtnRenouveler.IsEnabled = BtnCartePerdue.IsEnabled = a is not null;
        BtnRenouveler.Content = $"Renouveler : {AbonneService.LibelleDuree(mois)} ({prixDuree:0} DH)";
        BtnCartePerdue.Content = $"Carte perdue ({carte:0} DH)";
    }

    private void BtnRenouveler_Click(object sender, RoutedEventArgs e)
    {
        if (AbonneChoisi is not { } abonne) return;
        var recu = AbonneService.Renouveler(abonne.Id, DureeChoisie, MoyenChoisi);
        ChargerAbonnes(abonne.Id);
        Message(TxtMessageAbonnes, $"{abonne.NomComplet} : {recu.Montant:0} DH encaissés ({recu.Motif}), " +
                                   $"abonnement valable jusqu'au {recu.ValableJusquau:dd/MM/yyyy à HH:mm}.", true);
        new RecuWindow(recu) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void BtnCartePerdue_Click(object sender, RoutedEventArgs e)
    {
        if (AbonneChoisi is not { } abonne) return;
        if (MessageBox.Show($"Remplacer la carte {abonne.NumeroCarte} de {abonne.NomComplet} ({AbonneService.Prix().PrixCarte:0} DH) ?\n" +
                            "L'ancienne carte sera bloquée : elle n'ouvrira plus la barrière.",
                            "Carte perdue", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        var recu = AbonneService.CartePerdue(abonne.Id, MoyenChoisi);
        ChargerAbonnes(abonne.Id);
        Message(TxtMessageAbonnes, $"Nouvelle carte {recu.NumeroCarte} remise à {abonne.NomComplet} " +
                                   $"({recu.Montant:0} DH). L'ancienne carte {abonne.NumeroCarte} est bloquée.", true);
        new RecuWindow(recu) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void Message(TextBlock cible, string texte, bool succes)
    {
        cible.Text = texte;
        cible.Foreground = (Brush)FindResource(succes ? "Succes" : "Danger");
    }

    /// <summary>Lit un montant tapé avec une virgule ou un point (« 12,5 » ou « 12.5 »).</summary>
    private static decimal LireMontant(string texte, string nom) =>
        decimal.TryParse(texte.Trim().Replace('.', ','), NumberStyles.Number, new CultureInfo("fr-FR"), out var montant)
            ? montant
            : throw new ParkingException($"{nom} : montant invalide.");

    private void BtnTarifs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            GrilleTarifs.CommitEdit(DataGridEditingUnit.Row, true);
            ParkingService.EnregistrerTarifs((List<TarifConfig>)GrilleTarifs.ItemsSource);
            Message(TxtMessageTarifs, "Tarifs enregistrés.", true);
        }
        catch (ParkingException ex)
        {
            Message(TxtMessageTarifs, ex.Message, false);
        }
    }

    private void BtnReglages_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            ParkingService.EnregistrerReglages(LireMontant(TxtFrais.Text, "Ticket perdu"),
                                               LireMontant(TxtPrixAbonnement.Text, "Abonnement"),
                                               LireMontant(TxtPrixCarte.Text, "Carte d'abonné"));
            AfficherSelection();
            Message(TxtMessageReglages, "Réglages enregistrés.", true);
        }
        catch (ParkingException ex)
        {
            Message(TxtMessageReglages, ex.Message, false);
        }
    }

    private void BtnPmr_Click(object sender, RoutedEventArgs e)
    {
        AbonneService.EnregistrerCartesPmr((List<Abonne>)GrilleAbonnes.ItemsSource);
        Message(TxtMessageAbonnes, "Cartes PMR enregistrées.", true);
    }

    /// <summary>Inscription : la carte + la durée choisie, encaissées ; la carte est remise avec un reçu.</summary>
    private void BtnAjouter_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var recu = AbonneService.Ajouter(TxtNouveauPrenom.Text, TxtNouveauNom.Text, TxtNouvellePlaque.Text,
                                             ChkNouveauPmr.IsChecked == true, DureeChoisie, MoyenChoisi);
            TxtNouveauPrenom.Clear();
            TxtNouveauNom.Clear();
            TxtNouvellePlaque.Clear();
            ChkNouveauPmr.IsChecked = false;
            ChargerAbonnes(recu.AbonneId);
            Message(TxtMessageAbonnes, $"Carte {recu.NumeroCarte} remise à {recu.Abonne?.NomComplet}. " +
                                       $"Encaissé : {recu.Montant:0} DH ({recu.Motif}). " +
                                       $"Valable jusqu'au {recu.ValableJusquau:dd/MM/yyyy à HH:mm}.", true);
            new RecuWindow(recu) { Owner = Window.GetWindow(this) }.ShowDialog();
        }
        catch (ParkingException ex)
        {
            Message(TxtMessageAbonnes, ex.Message, false);
        }
    }

    private async void BtnReinitialiser_Click(object sender, RoutedEventArgs e)
    {
        var reponse = MessageBox.Show(
            "Toutes les données (stationnements, paiements, abonnés ajoutés) seront supprimées. Continuer ?",
            "Réinitialiser la base", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (reponse != MessageBoxResult.Yes) return;

        BtnReinitialiser.IsEnabled = false;
        BtnReinitialiser.Content = "Réinitialisation…";
        MoteurTempsReel.Arreter();
        await Task.Run(() =>
        {
            using (var db = new ParkingContext())
                db.Database.EnsureDeleted();
            DbInitializer.Initialiser();
        });
        MessageBox.Show("Base réinitialisée. Reconnectez-vous.", "Smart Parking",
                        MessageBoxButton.OK, MessageBoxImage.Information);
        (Window.GetWindow(this) as MainWindow)?.Deconnecter();
    }
}
