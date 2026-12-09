using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using SmartParking.Controls;
using SmartParking.Models;
using SmartParking.Services;
using SmartParking.Tarification;

namespace SmartParking.Views;

/// <summary>
/// Carte interactive d'un niveau du parking du centre commercial : les places sont dessinées sur un Canvas
/// (positions X, Y), avec la plaque de chaque véhicule garé. Pas de réservation : premier arrivé, premier servi.
/// En haut : le panneau lumineux des places libres et « tapez votre plaque, retrouvez votre voiture ».
/// </summary>
public partial class CarteView : UserControl, IRafraichissable
{
    private readonly List<Niveau> _niveaux;
    private int? _niveauId;
    private List<Place> _places = new();
    private Dictionary<int, Stationnement> _garees = new();
    private int? _placeSelectionnee;

    private static Brush Theme(string cle) => (Brush)Application.Current.Resources[cle];
    private static readonly SolidColorBrush Blanc = Pinceau("#E6E8EB");
    private static readonly SolidColorBrush Gris = Pinceau("#9097A0");
    private static readonly SolidColorBrush Peinture = Pinceau("#C8CBD0");   // lignes peintes au sol

    private static SolidColorBrush Pinceau(string hex)
    {
        var p = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        p.Freeze();
        return p;
    }

    public CarteView()
    {
        InitializeComponent();
        _niveaux = ParkingService.Niveaux();
        _niveauId = _niveaux.FirstOrDefault()?.Id;
        Led.NiveauChoisi += ChoisirNiveau;
    }

    private Niveau? NiveauCourant => _niveaux.FirstOrDefault(n => n.Id == _niveauId);
    private bool NiveauAbonnes => NiveauCourant?.ReserveAbonnes ?? false;

    /// <summary>Fond de la page : marbre noir pour le niveau des abonnés, béton pour les niveaux publics.</summary>
    public Brush FondNiveau => Theme(NiveauAbonnes ? "FondVip" : "FondNiveau");

    private void ChoisirNiveau(int niveauId)
    {
        if (_niveauId == niveauId) return;
        _niveauId = niveauId;
        _placeSelectionnee = null;
        Rafraichir();
        (Window.GetWindow(this) as MainWindow)?.DefinirFond(FondNiveau);
    }

    public void Rafraichir()
    {
        if (NiveauCourant is not { } niveau) return;
        _places = ParkingService.Places(niveau.Id);
        _garees = PlaqueService.GareesParPlace(niveau.Id);

        Led.Afficher(ParkingService.EtatNiveaux(), niveau.Id);
        Dessiner();
        AfficherDetails();

        ListeEvenements.ItemsSource = PlaqueService.Evenements(14);
    }

    /// <summary>Ouvre le niveau de la place et la sélectionne (bordure blanche + détails à droite).</summary>
    public void Localiser(int placeId)
    {
        var place = ParkingService.Place(placeId);
        if (place is null) return;
        if (_niveauId != place.NiveauId)
        {
            _niveauId = place.NiveauId;
            (Window.GetWindow(this) as MainWindow)?.DefinirFond(FondNiveau);
        }
        _placeSelectionnee = placeId;
        Rafraichir();
    }

    // ---------------------------------------------------------------- Dessin du plan

    private void Dessiner()
    {
        Plan.Children.Clear();
        double W = PlanParking.Largeur;
        bool vip = NiveauAbonnes;
        var lignes = vip ? Theme("Accent") : Peinture;

        // Façade du centre commercial
        Placer(new Border
        {
            Width = W, Height = 40, CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(Color.FromArgb(0xD9, 0x0B, 0x0C, 0x0E)),
            BorderBrush = lignes, BorderThickness = new Thickness(0, 0, 0, 2),
            Child = new TextBlock
            {
                Text = "CENTRE COMMERCIAL", Foreground = Blanc, FontSize = 15, FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            }
        }, 0, 0);

        // Allées de circulation (asphalte plus sombre) et liaison vers l'accès au mall
        var voie = new SolidColorBrush(Color.FromArgb(0x4D, 0x00, 0x00, 0x00));
        Placer(new Rectangle { Width = W - 104, Height = 80, Fill = voie }, 104, 160);
        Placer(new Rectangle { Width = W - 104, Height = 80, Fill = voie }, 104, 440);
        Placer(new Rectangle { Width = 42, Height = 200, Fill = voie }, 104, 240);
        foreach (var y in new[] { PlanParking.YAllee1, PlanParking.YAllee2 })
            Plan.Children.Add(new Line
            {
                X1 = 160, X2 = 820, Y1 = y, Y2 = y, Stroke = lignes, StrokeThickness = 2, Opacity = 0.8,
                StrokeDashArray = new DoubleCollection { 6, 5 }
            });
        for (int i = 0; i < 4; i++)
        {
            Texte("◀", 230 + i * 160, PlanParking.YAllee1 - 30, 15, Gris);
            Texte("▶", 230 + i * 160, PlanParking.YAllee2 + 8, 15, Gris);
        }
        Plan.Children.Add(new Line { X1 = 150, X2 = 822, Y1 = 340, Y2 = 340, Stroke = Peinture, StrokeThickness = 1, Opacity = 0.5 });

        // Accès au centre commercial (ascenseur et escalier), à gauche
        var acces = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        acces.Children.Add(new TextBlock
        {
            Text = "", FontFamily = (FontFamily)FindResource("Icones"), FontSize = 26, Foreground = Blanc,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8)
        });
        foreach (var t in new[] { "ACCÈS", "MALL" })
            acces.Children.Add(new TextBlock
            {
                Text = t, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Blanc,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        acces.Children.Add(new TextBlock
        {
            Text = "♿", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 22, Foreground = Blanc,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0)
        });
        Placer(new Border
        {
            Width = PlanParking.AccesLargeur, Height = PlanParking.AccesHauteur, CornerRadius = new CornerRadius(8),
            Background = new SolidColorBrush(Color.FromArgb(0xE6, 0x0B, 0x0C, 0x0E)), BorderBrush = lignes,
            BorderThickness = new Thickness(1.5), Child = acces
        }, PlanParking.AccesX, PlanParking.AccesY);

        // Entrée avec son compteur lumineux (places libres du niveau, rouge si complet) et sortie
        int libres = _places.Count(p => p.Statut == StatutPlace.Libre);
        var compteur = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0x05, 0x05, 0x06)), CornerRadius = new CornerRadius(5),
            BorderBrush = Pinceau("#3A3D42"), BorderThickness = new Thickness(1), Padding = new Thickness(4, 3, 4, 4),
            Width = 92,
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock { Text = libres == 0 ? "NIVEAU" : "LIBRES", FontSize = 10, Foreground = Gris,
                                    HorizontalAlignment = HorizontalAlignment.Center },
                    PanneauLed.TexteLed(libres == 0 ? "COMPLET" : libres.ToString("00"), libres == 0 ? 16 : 34, libres == 0)
                }
            },
            ToolTip = libres == 0 ? "Niveau complet" : $"{libres} place(s) libre(s) sur ce niveau"
        };
        ((FrameworkElement)((StackPanel)compteur.Child).Children[1]).HorizontalAlignment = HorizontalAlignment.Center;
        Placer(compteur, 842, 72);
        Rampe("ENTRÉE", "◀", 160);
        Rampe("SORTIE", "▶", 440);

        // Places
        foreach (var place in _places)
            Plan.Children.Add(CreerPlace(place, vip));
    }

    private void Rampe(string titre, string fleche, double y)
    {
        var barriere = new Rectangle
        {
            Width = 60, Height = 6, RadiusX = 2, RadiusY = 2,
            Fill = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0), EndPoint = new Point(0.2, 0), SpreadMethod = GradientSpreadMethod.Repeat,
                GradientStops = { new GradientStop(Colors.White, 0), new GradientStop(Colors.White, 0.5),
                                  new GradientStop(Color.FromRgb(0xB8, 0x43, 0x4E), 0.5),
                                  new GradientStop(Color.FromRgb(0xB8, 0x43, 0x4E), 1) }
            }
        };
        Placer(new Border
        {
            Width = 92, Height = 80, CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(Color.FromArgb(0x59, 0x00, 0x00, 0x00)),
            BorderBrush = Pinceau("#5A5F67"), BorderThickness = new Thickness(1),
            Child = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children =
                {
                    new TextBlock { Text = $"{fleche} {titre}", Foreground = Blanc, FontWeight = FontWeights.SemiBold,
                                    FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8) },
                    barriere
                }
            },
            ToolTip = "Caméra de lecture des plaques et barrière"
        }, 842, y);
    }

    private Border CreerPlace(Place place, bool vip)
    {
        bool selectionnee = place.Id == _placeSelectionnee;
        _garees.TryGetValue(place.Id, out var garee);
        bool occupee = place.Statut == StatutPlace.Occupee;
        bool horsService = place.Statut == StatutPlace.HorsService;
        bool pmr = place.Type == TypePlace.Handicape;
        var icones = (FontFamily)FindResource("Icones");

        string court = place.Numero.Contains('-') ? place.Numero[(place.Numero.IndexOf('-') + 1)..] : place.Numero;
        var contenu = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        // Nom de la place ; quand elle est occupée, le symbole de son type reste visible à côté du nom
        // (♿ pour une place PMR, éclair pour une borne de recharge électrique)
        var titre = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        titre.Children.Add(new TextBlock { Text = court, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 14 });
        if (occupee && pmr)
            titre.Children.Add(new TextBlock { Text = "♿", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 14,
                                               Foreground = Brushes.White, Margin = new Thickness(5, 0, 0, 0) });
        if (occupee && place.Type == TypePlace.Electrique)
            titre.Children.Add(new TextBlock { Text = "\uE945", FontFamily = icones, FontSize = 13, Foreground = Brushes.White,
                                               VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(5, 1, 0, 0) });
        contenu.Children.Add(titre);

        // Une seule icône par place : voiture garée, hors service, ou type de la place libre
        TextBlock? icone = (occupee, horsService, place.Type) switch
        {
            (true, _, TypePlace.Moto) => new TextBlock { Text = "MOTO", FontSize = 11, FontWeight = FontWeights.SemiBold },
            (true, _, _) => new TextBlock { Text = "", FontFamily = icones, FontSize = 20 },
            (_, true, _) => new TextBlock { Text = "", FontFamily = icones, FontSize = 18 },
            (_, _, TypePlace.Handicape) => new TextBlock { Text = "♿", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 24 },
            (_, _, TypePlace.Electrique) => new TextBlock { Text = "", FontFamily = icones, FontSize = 18 },
            (_, _, TypePlace.Moto) => new TextBlock { Text = "MOTO", FontSize = 11, FontWeight = FontWeights.SemiBold },
            _ => null
        };
        if (icone is not null)
        {
            icone.Foreground = Brushes.White;
            icone.HorizontalAlignment = HorizontalAlignment.Center;
            icone.Margin = new Thickness(0, 6, 0, 0);
            contenu.Children.Add(icone);
        }

        if (occupee && garee is not null)
        {
            // Plaque verte : ticket payé, le conducteur rejoint sa voiture (30 min pour sortir).
            // Plaque rosée : abonné dont l'abonnement a expiré pendant le stationnement (carte refusée à la sortie).
            bool expire = garee.Abonne is { EstActif: false } && garee.Statut == StatutStationnement.EnCours;
            contenu.Children.Add(new Border
            {
                Background = garee.Statut == StatutStationnement.Paye ? Pinceau("#CDEFD9")
                           : expire ? Pinceau("#FFD9DC") : Brushes.White,
                CornerRadius = new CornerRadius(2), Padding = new Thickness(3, 0, 3, 0), Margin = new Thickness(0, 6, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                Child = new TextBlock { Text = garee.Immatriculation, FontFamily = new FontFamily("Consolas"),
                                        FontSize = 10.5, Foreground = Brushes.Black }
            });
        }

        var tuile = new Border
        {
            Width = place.Largeur,
            Height = place.Hauteur,
            CornerRadius = new CornerRadius(6),
            Background = place.Statut switch
            {
                StatutPlace.Libre => Theme("CouleurLibre"),
                StatutPlace.Occupee => Theme("CouleurOccupee"),
                _ => Theme("CouleurHorsService")
            },
            // Même bordure discrète à tous les niveaux ; la place sélectionnée a une bordure blanche épaisse et un halo
            BorderBrush = selectionnee ? Brushes.White : Pinceau("#40FFFFFF"),
            BorderThickness = new Thickness(selectionnee ? 3.5 : 1),
            Effect = selectionnee ? new System.Windows.Media.Effects.DropShadowEffect
                                    { Color = Colors.White, BlurRadius = 18, ShadowDepth = 0, Opacity = 0.9 } : null,
            Cursor = Cursors.Hand,
            Child = contenu,
            ToolTip = $"{place.Numero} · {place.Type.Libelle()} · {place.Statut.Libelle()}"
                      + (garee is null ? "" : $"\nPlaque {garee.Immatriculation} · depuis {garee.Entree:HH:mm}")
        };
        tuile.MouseLeftButtonUp += (_, _) =>
        {
            _placeSelectionnee = place.Id;
            Dessiner();
            AfficherDetails();
        };
        Canvas.SetLeft(tuile, place.X);
        Canvas.SetTop(tuile, place.Y);
        return tuile;
    }

    private void Placer(UIElement element, double x, double y)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        Plan.Children.Add(element);
    }

    private void Texte(string texte, double x, double y, double taille, Brush couleur) =>
        Placer(new TextBlock { Text = texte, Foreground = couleur, FontSize = taille }, x, y);

    // ---------------------------------------------------------------- Panneau de détails

    private void AfficherDetails()
    {
        var place = _places.FirstOrDefault(p => p.Id == _placeSelectionnee);
        PanneauDetails.Visibility = place is null ? Visibility.Collapsed : Visibility.Visible;
        if (place is null) return;

        bool vip = NiveauAbonnes;
        TxtNumero.Text = $"Place {place.Numero}";
        TxtStatut.Text = place.Statut.Libelle();
        BadgeStatut.Background = Converters.StatutVersCouleurConverter.Pour(place.Statut);
        TxtType.Text = $"{place.Type.Libelle()} · {NiveauCourant?.Nom}";
        TxtTarif.Text = vip ? "Inclus dans l'abonnement" : $"{ParkingService.PrixHoraire(place.Type):0.00} DH / heure";
        TxtRegle.Text = vip ? "La carte d'abonné ouvre la barrière (abonnement valable)." : Tarifs.Pour(place.Type).Description;
        TxtAcces.Text = (vip, place.Type) switch
        {
            (true, TypePlace.Handicape) => "Abonnés avec carte PMR, au plus près de l'accès au mall.",
            (true, _) => "Réservé aux abonnés (abonnement valable).",
            (false, TypePlace.Handicape) => "Personnes à mobilité réduite (carte PMR), au plus près de l'accès au mall.",
            _ => ""
        };
        TxtAcces.Visibility = TxtAcces.Text == "" ? Visibility.Collapsed : Visibility.Visible;

        // Véhicule garé : plaque, ticket (ou carte d'abonné), heure d'entrée, formule, montant
        bool garee = _garees.TryGetValue(place.Id, out var s);
        PanneauVehicule.Visibility = garee ? Visibility.Visible : Visibility.Collapsed;
        if (garee)
        {
            TxtPlaqueDetail.Text = s!.Immatriculation;
            TxtTicket.Text = s.Abonne is { } carte ? $"carte {carte.NumeroCarte}" : $"ticket {Libelles.TicketLisible(s.NumeroTicket)}";
            TxtDepuis.Text = $"Entrée à {s.Entree:HH:mm} · depuis {(DateTime.Now - s.Entree).Lisible()}";
            TxtFormuleVehicule.Text = s.Abonne switch
            {
                null => "Visiteur",
                { EstActif: true } a => $"★ Abonné : {a.NomComplet}",
                var a => $"Abonné : {a.NomComplet}"
            };
            TxtFormuleVehicule.Foreground = s.EstAbonne ? Theme("Accent") : Theme("Texte");

            // Montant : à payer maintenant, ou déjà payé (30 min pour passer la barrière)
            var facture = PaiementService.Calculer(s.Id);
            TxtMontant.Visibility = facture.InclusAbonnement ? Visibility.Collapsed : Visibility.Visible;
            TxtMontant.Foreground = Theme("Texte");
            TxtMontant.Text = s.Statut != StatutStationnement.Paye ? $"À payer maintenant : {facture.Total:0.00} DH"
                : facture.Supplement ? $"Délai de 30 min dépassé : supplément de {facture.Total:0.00} DH"
                : $"Payé à {s.Paiement!.Date:HH:mm} · barrière ouverte jusqu'à {s.Paiement.LimiteSortie:HH:mm}";
            if (s.Statut == StatutStationnement.Paye)
                TxtMontant.Foreground = Theme(facture.Supplement ? "Danger" : "Succes");

            // Abonnement expiré pendant le stationnement : la carte n'ouvre plus la barrière de sortie
            bool expire = facture.AbonnementExpire;
            TxtAlerte.Visibility = expire ? Visibility.Visible : Visibility.Collapsed;
            if (expire)
                TxtAlerte.Text = $"Abonnement expiré le {s.Abonne!.AbonnementFin:dd/MM à HH:mm} : la carte n'ouvre plus la barrière. " +
                                 "À la caisse : il paie le temps depuis l'expiration, ou il renouvelle.";

            // Rien à encaisser : abonné inclus, ou ticket déjà payé et encore dans les 30 min
            BtnPayer.Visibility = facture.Total > 0 || expire || s.Statut == StatutStationnement.EnCours && !facture.InclusAbonnement
                ? Visibility.Visible : Visibility.Collapsed;
        }
        else BtnPayer.Visibility = Visibility.Collapsed;

        // Boutons selon la place
        BtnGarer.Visibility = place.Statut == StatutPlace.Libre ? Visibility.Visible : Visibility.Collapsed;
        ActionsSecondaires.Visibility = garee ? Visibility.Visible : Visibility.Collapsed;
        BtnHorsService.Content = place.HorsService ? "Remettre en service" : "Mettre hors service";
    }

    private Place? PlaceSelectionnee => _places.FirstOrDefault(p => p.Id == _placeSelectionnee);
    private Stationnement? StationnementSelectionne =>
        _placeSelectionnee is int id && _garees.TryGetValue(id, out var s) ? s : null;

    // ---------------------------------------------------------------- Actions

    private void TxtPlaque_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Rechercher();
    }

    private void BtnRechercher_Click(object sender, RoutedEventArgs e) => Rechercher();

    /// <summary>« Tapez votre plaque, retrouvez votre voiture ».</summary>
    private void Rechercher()
    {
        if (string.IsNullOrWhiteSpace(TxtPlaque.Text)) return;
        var resultat = PlaqueService.Rechercher(TxtPlaque.Text);
        BandeauResultat.Visibility = Visibility.Visible;
        bool trouve = resultat.Stationnement is not null;
        BandeauResultat.Background = Theme(trouve ? "SuccesLeger" : "DangerLeger");
        BandeauResultat.BorderBrush = Theme(trouve ? "Succes" : "Danger");
        IconeResultat.Text = trouve ? "" : "";
        IconeResultat.Foreground = Theme(trouve ? "Succes" : "Danger");

        if (resultat.Stationnement is { } s)
        {
            Localiser(s.PlaceId);
            TxtResultat.Text = $"{resultat.Plaque} : {s.Place?.Niveau?.Nom}, place {s.Place?.Numero}, " +
                               $"depuis {s.Entree:HH:mm}. La place est sélectionnée sur le plan.";
        }
        else
        {
            TxtResultat.Text = resultat.Suggestions.Count > 0
                ? $"Plusieurs voitures correspondent : {string.Join(", ", resultat.Suggestions)}. Précisez la plaque."
                : $"Aucune voiture garée avec la plaque {resultat.Plaque}.";
        }
    }

    private void BtnFermerResultat_Click(object sender, RoutedEventArgs e)
    {
        BandeauResultat.Visibility = Visibility.Collapsed;
    }

    private void BtnFermerDetails_Click(object sender, RoutedEventArgs e)
    {
        _placeSelectionnee = null;
        Dessiner();
        AfficherDetails();
    }

    /// <summary>
    /// Clic sur une plaque de la caméra : si la voiture est encore dans le parking, le plan s'ouvre
    /// sur son niveau et sa place est sélectionnée. (PreviewMouseLeftButtonDown : reçu avant la liste,
    /// même si la liste est rechargée par le moteur temps réel au même moment.)
    /// </summary>
    private void Evenement_Click(object sender, MouseButtonEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not EvenementPlaque evenement) return;
        if (PlaqueService.Rechercher(evenement.Plaque).Stationnement is { } garee && garee.Immatriculation == evenement.Plaque)
        {
            Localiser(garee.PlaceId);
            e.Handled = true;
        }
    }

    /// <summary>Un véhicule se gare sur la place libre choisie : la borne imprime son ticket.</summary>
    private void BtnGarer_Click(object sender, RoutedEventArgs e)
    {
        if (PlaceSelectionnee is not { } place) return;
        var fenetre = new EntreeWindow(place) { Owner = Window.GetWindow(this) };
        if (fenetre.ShowDialog() == true && fenetre.StationnementCree is { } s)
        {
            Rafraichir();
            new TicketWindow(s) { Owner = Window.GetWindow(this) }.ShowDialog();
        }
    }

    private void BtnTicket_Click(object sender, RoutedEventArgs e)
    {
        if (StationnementSelectionne is { } s && StationnementService.Charger(s.Id) is { } complet)
            new TicketWindow(complet) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    /// <summary>Ouvre la caisse avec ce véhicule sélectionné (temps passé, montant, ticket perdu, reçu).</summary>
    private void BtnPayer_Click(object sender, RoutedEventArgs e)
    {
        if (StationnementSelectionne is { } s)
            (Window.GetWindow(this) as MainWindow)?.AfficherALaCaisse(s.Id);
    }

    /// <summary>Le véhicule se présente à la barrière de sortie : elle s'ouvre ou reste fermée (message).</summary>
    private void BtnSortie_Click(object sender, RoutedEventArgs e)
    {
        if (StationnementSelectionne is not { } s) return;
        try
        {
            PaiementService.PasserBarriere(s.Id);
            _placeSelectionnee = null;
            Rafraichir();
            MessageBox.Show($"Barrière ouverte : le véhicule {s.Immatriculation} est sorti.", "Barrière de sortie",
                            MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (ParkingException ex)
        {
            MessageBox.Show(ex.Message, "Barrière de sortie fermée", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void BtnHorsService_Click(object sender, RoutedEventArgs e)
    {
        if (PlaceSelectionnee is not { } place) return;
        try
        {
            ParkingService.ChangerHorsService(place.Id, !place.HorsService);
            Rafraichir();
        }
        catch (ParkingException ex)
        {
            MessageBox.Show(ex.Message, "Gestion", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
