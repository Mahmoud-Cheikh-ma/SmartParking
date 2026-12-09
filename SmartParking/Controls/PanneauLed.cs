using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using SmartParking.Services;

namespace SmartParking.Controls;

/// <summary>
/// Panneau lumineux comme à l'entrée d'un vrai parking : le nombre de places libres de chaque niveau
/// en vert, et « COMPLET » en rouge quand le niveau est plein. Un clic sur un niveau l'affiche sur la carte.
/// </summary>
public class PanneauLed : Border
{
    private readonly StackPanel _cases = new() { Orientation = Orientation.Horizontal };

    /// <summary>Déclenché quand on clique sur un niveau (son identifiant).</summary>
    public event Action<int>? NiveauChoisi;

    public bool Cliquable { get; set; } = true;

    private static Brush Theme(string cle) => Application.Current?.TryFindResource(cle) as Brush ?? Brushes.Gray;

    public PanneauLed()
    {
        Background = new SolidColorBrush(Color.FromRgb(0x06, 0x06, 0x07));
        BorderBrush = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2F));
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(3);
        HorizontalAlignment = HorizontalAlignment.Left;
        Child = _cases;
    }

    public void Afficher(IEnumerable<EtatNiveau> niveaux, int? selection)
    {
        _cases.Children.Clear();
        foreach (var n in niveaux)
            _cases.Children.Add(Case(n, n.NiveauId == selection));
    }

    private Border Case(EtatNiveau n, bool selectionnee)
    {
        var titre = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titre.Children.Add(new TextBlock
        {
            Text = $"NIVEAU {n.Ordre}", FontSize = 11, FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xB4, 0xB4, 0xB4))
        });
        titre.Children.Add(new TextBlock
        {
            Text = n.ReserveAbonnes ? "ABONNÉS" : "PUBLIC", FontSize = 10,
            Foreground = n.ReserveAbonnes ? Theme("Accent") : new SolidColorBrush(Color.FromRgb(0x6E, 0x6E, 0x6E))
        });

        var contenu = new StackPanel { Orientation = Orientation.Horizontal };
        contenu.Children.Add(titre);
        contenu.Children.Add(TexteLed(n.Complet ? "COMPLET" : n.Libres.ToString("00"), n.Complet ? 15 : 24, n.Complet,
                                      new Thickness(14, 0, 0, 0)));

        var cellule = new Border
        {
            Child = contenu,
            Padding = new Thickness(12, 5, 12, 5),
            Margin = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            BorderBrush = selectionnee ? Theme("Accent") : Brushes.Transparent,
            Background = selectionnee ? new SolidColorBrush(Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF)) : Brushes.Transparent,
            ToolTip = $"{n.Nom} : {n.Libres} place(s) libre(s) sur {n.Total}"
        };
        if (Cliquable)
        {
            cellule.Cursor = Cursors.Hand;
            cellule.MouseLeftButtonUp += (_, _) => NiveauChoisi?.Invoke(n.NiveauId);
        }
        return cellule;
    }

    /// <summary>Texte façon afficheur à LED : caractères lumineux et fine grille de points par-dessus.</summary>
    public static FrameworkElement TexteLed(string texte, double taille, bool rouge, Thickness marge = default)
    {
        var couleur = Theme(rouge ? "LedRouge" : "Led");
        var lumiere = (couleur as SolidColorBrush)?.Color ?? Colors.LimeGreen;
        var grille = new Grid { Margin = marge, VerticalAlignment = VerticalAlignment.Center };
        grille.Children.Add(new TextBlock
        {
            Text = texte, FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold,
            FontSize = taille, Foreground = couleur, VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect { Color = lumiere, BlurRadius = 7, ShadowDepth = 0, Opacity = 0.55 }
        });
        grille.Children.Add(new Border { Background = Maille, IsHitTestVisible = false });
        return grille;
    }

    /// <summary>Grille de points noirs (3 × 3 pixels) posée sur le texte pour imiter les LED.</summary>
    private static readonly Brush Maille = CreerMaille();

    private static Brush CreerMaille()
    {
        var lignes = new GeometryGroup();
        lignes.Children.Add(new RectangleGeometry(new Rect(2, 0, 1, 3)));
        lignes.Children.Add(new RectangleGeometry(new Rect(0, 2, 3, 1)));
        var dessin = new GeometryDrawing(new SolidColorBrush(Color.FromArgb(0xA0, 0, 0, 0)), null, lignes);
        var pinceau = new DrawingBrush(dessin)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, 3, 3), ViewportUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, 3, 3), ViewboxUnits = BrushMappingMode.Absolute
        };
        pinceau.Freeze();
        return pinceau;
    }
}
