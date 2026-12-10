using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>
/// Caisse de l'administrateur. À gauche : les véhicules dans le parking (recherche par plaque, place ou ticket).
/// À droite : le véhicule choisi, son temps passé et le montant, la case « Ticket perdu » (+ 50 DH), puis
/// l'encaissement et le reçu. Après le paiement, le conducteur a 30 minutes pour passer la barrière de sortie.
/// </summary>
public partial class CaisseView : UserControl, IRafraichissable
{
    private List<Stationnement> _tous = new();
    private int? _selectionId;
    private string _signature = "";

    private static Brush Theme(string cle) => (Brush)Application.Current.Resources[cle];

    public CaisseView()
    {
        InitializeComponent();
    }

    /// <summary>Appelée toutes les 3 secondes par le moteur temps réel.</summary>
    public void Rafraichir()
    {
        ChkTicketPerdu.Content = $"Ticket perdu (+ {ParkingService.Reglages().FraisTicketPerdu:0.00} DH de frais)";
        _tous = StationnementService.DansLeParking();

        // La liste n'est redessinée que si une voiture est entrée, a payé ou est sortie (ou chaque minute)
        var signature = $"{DateTime.Now:HHmm}|" + string.Join(",", _tous.Select(s => $"{s.Id}:{s.Statut}"));
        if (signature != _signature)
        {
            _signature = signature;
            AfficherListe();
        }
        AfficherDetail();   // le montant augmente avec le temps
    }

    /// <summary>Ouvre la caisse sur un véhicule (depuis la carte ou l'historique).</summary>
    public void Selectionner(int stationnementId)
    {
        TxtRecherche.Clear();
        FiltreTous.IsChecked = true;
        _selectionId = stationnementId;
        ChkTicketPerdu.IsChecked = false;
        TxtMessage.Visibility = Visibility.Collapsed;
        _signature = "";
        Rafraichir();
    }

    // ------------------------------------------------------------ Liste

    private void AfficherListe()
    {
        if (Grille is null) return;
        string recherche = TxtRecherche.Text.Trim().ToUpperInvariant().Replace(" ", "").Replace("-", "");

        IEnumerable<Stationnement> liste =
            FiltreAPayer.IsChecked == true ? _tous.Where(s => s.Statut == StatutStationnement.EnCours && !s.EstAbonne)
            : FiltrePayes.IsChecked == true ? _tous.Where(s => s.Statut == StatutStationnement.Paye)
            : _tous;
        if (recherche != "")
            liste = liste.Where(s => s.Immatriculation.Replace("-", "").Contains(recherche)
                                     || (s.Place?.Numero ?? "").Replace("-", "").Contains(recherche)
                                     || s.NumeroTicket.Contains(recherche)
                                     || (s.Abonne?.NumeroCarte.Replace("-", "").Contains(recherche) ?? false));
        var resultat = liste.ToList();

        Grille.SelectionChanged -= Grille_SelectionChanged;   // pas de réaffichage pendant le rechargement
        Grille.ItemsSource = resultat;
        Grille.SelectedItem = resultat.FirstOrDefault(s => s.Id == _selectionId);
        if (Grille.SelectedItem is not null) Grille.ScrollIntoView(Grille.SelectedItem);
        Grille.SelectionChanged += Grille_SelectionChanged;

        int aPayer = _tous.Count(s => s.Statut == StatutStationnement.EnCours && !s.EstAbonne);
        int payes = _tous.Count(s => s.Statut == StatutStationnement.Paye);
        TxtCompte.Text = $"{_tous.Count} véhicules · {aPayer} à payer · {payes} payés";
    }

    private void Filtre_Changed(object sender, RoutedEventArgs e) => AfficherListe();
    private void TxtRecherche_TextChanged(object sender, TextChangedEventArgs e) => AfficherListe();

    /// <summary>Entrée dans la recherche (ou ticket scanné) : un seul véhicule trouvé → il est sélectionné.</summary>
    private void TxtRecherche_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Grille.Items.Count >= 1)
            Grille.SelectedItem = Grille.Items[0];   // → Grille_SelectionChanged
    }

    private void Grille_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Grille.SelectedItem is Stationnement s && s.Id != _selectionId)
            Choisir(s.Id);
    }

    private void Choisir(int id)
    {
        _selectionId = id;
        ChkTicketPerdu.IsChecked = false;
        TxtMessage.Visibility = Visibility.Collapsed;
        AfficherDetail();
    }

    // ------------------------------------------------------------ Paiement du véhicule choisi

    private Stationnement? Selection => _tous.FirstOrDefault(s => s.Id == _selectionId);

    private void TicketPerdu_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) AfficherDetail();
    }

    private void AfficherDetail()
    {
        var s = Selection;
        PanneauVide.Visibility = s is null ? Visibility.Visible : Visibility.Collapsed;
        PanneauDetail.Visibility = s is null ? Visibility.Collapsed : Visibility.Visible;
        if (s is null) return;

        bool visiteurAPayer = s.Abonne is null && s.Statut == StatutStationnement.EnCours;
        ChkTicketPerdu.Visibility = visiteurAPayer ? Visibility.Visible : Visibility.Collapsed;
        var facture = PaiementService.Calculer(s.Id, visiteurAPayer && ChkTicketPerdu.IsChecked == true);

        TxtPlaque.Text = s.Immatriculation;
        TxtLieu.Text = $"Place {s.Place?.Numero} · {s.Place?.Niveau?.Nom}";
        TxtClient.Text = s.Abonne is { } a ? $"Abonné : {a.NomComplet}" : "Visiteur";
        TxtClient.Foreground = s.EstAbonne ? Theme("Accent") : Theme("TexteDoux");
        TxtTicket.Text = s.Abonne is { } carte ? $"carte {carte.NumeroCarte}" : Libelles.TicketLisible(s.NumeroTicket);
        TxtEntree.Text = $"{s.Entree:dd/MM/yyyy à HH:mm}";
        TxtDuree.Text = facture.Duree.Lisible();
        TxtTarif.Text = facture.InclusAbonnement ? facture.Regle
            : $"{facture.PrixHoraire:0.00} DH/h · {Tarification.Tarifs.Pour(s.Place!.Type).Description}";

        // Ligne du montant : temps passé, temps après l'expiration, ou supplément
        TxtLibelleTemps.Text = facture.Supplement ? "Supplément (délai dépassé)"
            : facture.AbonnementExpire ? "Temps après l'expiration"
            : "Stationnement";
        TxtMontantTemps.Text = facture.InclusAbonnement ? "inclus"
            : s.Statut == StatutStationnement.Paye && !facture.Supplement ? "déjà payé"
            : $"{facture.Montant:0.00} DH" + (facture.DureePayee != facture.Duree && facture.DureePayee > TimeSpan.Zero
                                                ? $" ({facture.DureePayee.Lisible()})" : "");
        TxtTotal.Text = $"{facture.Total:0.00} DH";

        // Boîte d'information
        BtnRenouveler.Visibility = Visibility.Collapsed;
        string? info = null;
        bool alerte = false;
        if (s.Statut == StatutStationnement.Paye && s.Paiement is { } p)
        {
            info = facture.Supplement
                ? $"Payé à {p.Date:HH:mm}, mais le délai de {Parametres.DelaiSortieMinutes} min est dépassé (limite {p.LimiteSortie:HH:mm}). " +
                  "La barrière reste fermée tant que le supplément n'est pas payé."
                : $"Payé à {p.Date:HH:mm} ({p.Montant:0.00} DH). La barrière s'ouvre jusqu'à {p.LimiteSortie:HH:mm}.";
            alerte = facture.Supplement;
        }
        else if (facture.AbonnementExpire)
        {
            info = $"L'abonnement a expiré le {s.Abonne!.AbonnementFin:dd/MM/yyyy à HH:mm}, pendant le stationnement : " +
                   "sa carte n'ouvre plus la barrière. Il paie le temps passé depuis l'expiration, ou il renouvelle.";
            alerte = true;
            BtnRenouveler.Content = $"Renouveler l'abonnement (1 mois, {AbonneService.PrixPour(1):0} DH)";
            BtnRenouveler.Visibility = Visibility.Visible;
        }
        else if (facture.InclusAbonnement)
            info = $"Abonnement valable jusqu'au {s.Abonne!.AbonnementFin:dd/MM/yyyy} : la carte ouvre la barrière, rien à payer.";

        BoiteInfo.Visibility = info is null ? Visibility.Collapsed : Visibility.Visible;
        TxtInfo.Text = info ?? "";
        BoiteInfo.Background = Theme(alerte ? "DangerLeger" : "SuccesLeger");
        BoiteInfo.BorderBrush = Theme(alerte ? "Danger" : "Succes");

        // Bouton principal : encaisser, ou rien à encaisser
        bool rienAPayer = facture.InclusAbonnement || (s.Statut == StatutStationnement.Paye && !facture.Supplement);
        PanneauMoyen.Visibility = rienAPayer || facture.Total == 0 ? Visibility.Collapsed : Visibility.Visible;
        BtnEncaisser.Visibility = rienAPayer ? Visibility.Collapsed : Visibility.Visible;
        BtnEncaisser.Content = facture.Supplement ? $"Encaisser le supplément : {facture.Total:0.00} DH"
                             : facture.Total == 0 ? "Valider le ticket (0 DH)"
                             : $"Encaisser {facture.Total:0.00} DH";
    }

    private MoyenPaiement MoyenChoisi =>
        RbEspeces.IsChecked == true ? MoyenPaiement.Especes
        : RbMobile.IsChecked == true ? MoyenPaiement.PaiementMobile
        : MoyenPaiement.CarteBancaire;

    private void Message(string texte, bool succes)
    {
        TxtMessage.Text = texte;
        TxtMessage.Foreground = Theme(succes ? "Succes" : "Danger");
        TxtMessage.Visibility = Visibility.Visible;
    }

    /// <summary>Encaisse le montant affiché, puis montre le reçu.</summary>
    private void BtnEncaisser_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } s) return;
        try
        {
            var paiement = PaiementService.Payer(s.Id, MoyenChoisi, ChkTicketPerdu.IsChecked == true && s.Abonne is null);
            ChkTicketPerdu.IsChecked = false;
            _signature = "";
            Rafraichir();
            Message($"Paiement accepté ({paiement.Montant:0.00} DH). Le véhicule {s.Immatriculation} a " +
                    $"{Parametres.DelaiSortieMinutes} min pour passer la barrière (jusqu'à {paiement.LimiteSortie:HH:mm}).", true);
            new RecuWindow(PaiementService.PaiementDe(s.Id)!) { Owner = Window.GetWindow(this) }.ShowDialog();
        }
        catch (ParkingException ex)
        {
            Message(ex.Message, false);
        }
    }

    /// <summary>Le véhicule se présente à la barrière de sortie : elle s'ouvre ou reste fermée.</summary>
    private void BtnBarriere_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { } s) return;
        try
        {
            PaiementService.PasserBarriere(s.Id);
            _selectionId = null;
            _signature = "";
            Rafraichir();
            Message($"Barrière ouverte : le véhicule {s.Immatriculation} est sorti du parking.", true);
        }
        catch (ParkingException ex)
        {
            Message(ex.Message, false);
        }
    }

    /// <summary>Abonnement expiré pendant le stationnement : un mois de plus, et le stationnement redevient inclus.</summary>
    private void BtnRenouveler_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is not { Abonne: { } abonne }) return;
        decimal prix = AbonneService.PrixPour(1);
        if (MessageBox.Show($"Encaisser {prix:0.00} DH ({MoyenChoisi.Libelle()}) pour un mois d'abonnement de {abonne.NomComplet} ?\n" +
                            "Le stationnement en cours devient inclus dans l'abonnement.",
                            "Renouveler l'abonnement", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            return;
        var recu = AbonneService.Renouveler(abonne.Id, 1, MoyenChoisi);
        _signature = "";
        Rafraichir();
        Message($"Abonnement renouvelé jusqu'au {recu.ValableJusquau:dd/MM/yyyy à HH:mm}. Sa carte ouvre la barrière.", true);
        new RecuWindow(recu) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private void BtnCarte_Click(object sender, RoutedEventArgs e)
    {
        if (Selection is { } s)
            (Window.GetWindow(this) as MainWindow)?.AfficherSurCarte(s.PlaceId);
    }
}
