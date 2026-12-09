using System.Globalization;
using System.Windows;
using System.Windows.Media;
using SmartParking.Services;

namespace SmartParking.Controls;

/// <summary>
/// Base commune des graphiques : dessin 2D à la main avec DrawingContext (OnRender).
/// Pas de bibliothèque externe : on dessine les axes, les étiquettes et les valeurs nous-mêmes.
/// </summary>
public abstract class GraphiqueBase : FrameworkElement
{
    public static readonly DependencyProperty PointsProperty = DependencyProperty.Register(
        nameof(Points), typeof(IList<PointStat>), typeof(GraphiqueBase),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CouleurProperty = DependencyProperty.Register(
        nameof(Couleur), typeof(Brush), typeof(GraphiqueBase),
        new FrameworkPropertyMetadata(Brushes.RoyalBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SuffixeProperty = DependencyProperty.Register(
        nameof(Suffixe), typeof(string), typeof(GraphiqueBase),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public IList<PointStat>? Points
    {
        get => (IList<PointStat>?)GetValue(PointsProperty);
        set => SetValue(PointsProperty, value);
    }

    public Brush Couleur
    {
        get => (Brush)GetValue(CouleurProperty);
        set => SetValue(CouleurProperty, value);
    }

    public string Suffixe
    {
        get => (string)GetValue(SuffixeProperty);
        set => SetValue(SuffixeProperty, value);
    }

    protected const double MargeGauche = 48, MargeBas = 26, MargeHaut = 18, MargeDroite = 10;
    protected static readonly Pen CrayonGrille = CreerCrayon(Color.FromRgb(0x2C, 0x30, 0x37), 1);   // lignes discrètes sur fond sombre
    protected static readonly Brush TexteGris = new SolidColorBrush(Color.FromRgb(0x90, 0x97, 0xA0));
    protected static readonly Brush FondPoint = new SolidColorBrush(Color.FromRgb(0x1B, 0x1E, 0x23));

    protected static Pen CreerCrayon(Color couleur, double epaisseur)
    {
        var crayon = new Pen(new SolidColorBrush(couleur), epaisseur);
        crayon.Freeze();
        return crayon;
    }

    protected FormattedText Texte(string texte, double taille, Brush couleur, bool gras = false) =>
        new(texte, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal,
                         gras ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal),
            taille, couleur, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    /// <summary>Valeur maximale de l'axe arrondie « joliment » (10, 20, 50, 100, 200…).</summary>
    protected static double MaxAxe(double max)
    {
        if (max <= 0) return 1;
        double puissance = Math.Pow(10, Math.Floor(Math.Log10(max)));
        foreach (var m in new[] { 1, 2, 2.5, 5, 10 })
            if (m * puissance >= max) return m * puissance;
        return 10 * puissance;
    }

    /// <summary>Dessine les lignes horizontales de la grille et les valeurs de l'axe Y.</summary>
    protected void DessinerGrille(DrawingContext dc, Rect zone, double maxAxe)
    {
        for (int i = 0; i <= 4; i++)
        {
            double valeur = maxAxe * i / 4;
            double y = zone.Bottom - zone.Height * i / 4;
            dc.DrawLine(CrayonGrille, new Point(zone.Left, y), new Point(zone.Right, y));
            var etiquette = Texte($"{valeur:0}{Suffixe}", 11, TexteGris);
            dc.DrawText(etiquette, new Point(zone.Left - etiquette.Width - 6, y - etiquette.Height / 2));
        }
    }

    protected Rect ZoneDessin() => new(
        MargeGauche, MargeHaut,
        Math.Max(0, ActualWidth - MargeGauche - MargeDroite),
        Math.Max(0, ActualHeight - MargeHaut - MargeBas));
}

/// <summary>Histogramme : une barre par point, les plus hautes dans une autre couleur.</summary>
public class GraphiqueBarres : GraphiqueBase
{
    public static readonly DependencyProperty CouleurPointeProperty = DependencyProperty.Register(
        nameof(CouleurPointe), typeof(Brush), typeof(GraphiqueBarres),
        new FrameworkPropertyMetadata(Brushes.OrangeRed, FrameworkPropertyMetadataOptions.AffectsRender));

    public Brush CouleurPointe
    {
        get => (Brush)GetValue(CouleurPointeProperty);
        set => SetValue(CouleurPointeProperty, value);
    }

    public static readonly DependencyProperty NombrePointesProperty = DependencyProperty.Register(
        nameof(NombrePointes), typeof(int), typeof(GraphiqueBarres),
        new FrameworkPropertyMetadata(3, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Nombre de barres les plus hautes à mettre en évidence (3 par défaut).</summary>
    public int NombrePointes
    {
        get => (int)GetValue(NombrePointesProperty);
        set => SetValue(NombrePointesProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var points = Points;
        var zone = ZoneDessin();
        if (points is null || points.Count == 0 || zone.Width <= 0 || zone.Height <= 0) return;

        double maxAxe = MaxAxe(points.Max(p => p.Valeur));
        DessinerGrille(dc, zone, maxAxe);

        var seuilPointe = points.Select(p => p.Valeur).OrderByDescending(v => v)
                                .Skip(Math.Max(0, NombrePointes - 1)).FirstOrDefault();
        double largeurCase = zone.Width / points.Count;
        double largeurBarre = largeurCase * 0.7;

        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            double hauteur = zone.Height * p.Valeur / maxAxe;
            double x = zone.Left + i * largeurCase + (largeurCase - largeurBarre) / 2;
            var pinceau = p.Valeur >= seuilPointe && p.Valeur > 0 ? CouleurPointe : Couleur;
            dc.DrawRoundedRectangle(pinceau, null, new Rect(x, zone.Bottom - hauteur, largeurBarre, hauteur), 3, 3);

            // Une étiquette sur deux si la place manque
            if (points.Count <= 14 || i % 2 == 0)
            {
                var etiquette = Texte(p.Label, 11, TexteGris);
                dc.DrawText(etiquette, new Point(x + largeurBarre / 2 - etiquette.Width / 2, zone.Bottom + 5));
            }
        }
    }
}

/// <summary>Courbe avec points et aire colorée en dessous ; une deuxième courbe optionnelle (comparaison).</summary>
public class GraphiqueCourbe : GraphiqueBase
{
    public static readonly DependencyProperty Points2Property = DependencyProperty.Register(
        nameof(Points2), typeof(IList<PointStat>), typeof(GraphiqueCourbe),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Couleur2Property = DependencyProperty.Register(
        nameof(Couleur2), typeof(Brush), typeof(GraphiqueCourbe),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Legende1Property = DependencyProperty.Register(
        nameof(Legende1), typeof(string), typeof(GraphiqueCourbe),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty Legende2Property = DependencyProperty.Register(
        nameof(Legende2), typeof(string), typeof(GraphiqueCourbe),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>Deuxième série (même nombre de points que la première), ex. le week-end.</summary>
    public IList<PointStat>? Points2
    {
        get => (IList<PointStat>?)GetValue(Points2Property);
        set => SetValue(Points2Property, value);
    }

    public Brush Couleur2
    {
        get => (Brush)GetValue(Couleur2Property);
        set => SetValue(Couleur2Property, value);
    }

    public string Legende1
    {
        get => (string)GetValue(Legende1Property);
        set => SetValue(Legende1Property, value);
    }

    public string Legende2
    {
        get => (string)GetValue(Legende2Property);
        set => SetValue(Legende2Property, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var points = Points;
        var zone = ZoneDessin();
        if (points is null || points.Count < 2 || zone.Width <= 0 || zone.Height <= 0) return;
        var points2 = Points2 is { Count: > 1 } p2 && p2.Count == points.Count ? p2 : null;

        double max = points.Max(p => p.Valeur);
        if (points2 is not null) max = Math.Max(max, points2.Max(p => p.Valeur));
        double maxAxe = MaxAxe(max);
        DessinerGrille(dc, zone, maxAxe);

        double pas = zone.Width / (points.Count - 1);
        List<Point> Positions(IList<PointStat> serie) => serie.Select((p, i) =>
            new Point(zone.Left + i * pas, zone.Bottom - zone.Height * p.Valeur / maxAxe)).ToList();

        DessinerSerie(dc, zone, Positions(points), Couleur, true);
        if (points2 is not null) DessinerSerie(dc, zone, Positions(points2), Couleur2, false);

        // Étiquettes de l'axe X
        for (int i = 0; i < points.Count; i++)
        {
            if (points.Count > 16 && i % 2 != 0) continue;
            var etiquette = Texte(points[i].Label, 11, TexteGris);
            dc.DrawText(etiquette, new Point(zone.Left + i * pas - etiquette.Width / 2, zone.Bottom + 5));
        }

        // Légende
        if (!string.IsNullOrEmpty(Legende1))
        {
            double x = zone.Right - 10;
            foreach (var (texte, couleur) in new[] { (Legende2, Couleur2), (Legende1, Couleur) })
            {
                if (string.IsNullOrEmpty(texte) || (texte == Legende2 && points2 is null)) continue;
                var t = Texte(texte, 11.5, TexteGris, true);
                x -= t.Width;
                dc.DrawText(t, new Point(x, 0));
                x -= 16;
                dc.DrawRoundedRectangle(couleur, null, new Rect(x, 3, 11, 11), 3, 3);
                x -= 14;
            }
        }
    }

    private static void DessinerSerie(DrawingContext dc, Rect zone, List<Point> positions, Brush couleur, bool aire)
    {
        if (aire)
        {
            var geometrie = new StreamGeometry();
            using (var ctx = geometrie.Open())
            {
                ctx.BeginFigure(new Point(positions[0].X, zone.Bottom), true, true);
                ctx.PolyLineTo(positions, true, true);
                ctx.LineTo(new Point(positions[^1].X, zone.Bottom), true, true);
            }
            var remplissage = couleur.Clone();
            remplissage.Opacity = 0.14;
            dc.DrawGeometry(remplissage, null, geometrie);
        }

        var crayon = new Pen(couleur, 2.5);
        for (int i = 1; i < positions.Count; i++)
            dc.DrawLine(crayon, positions[i - 1], positions[i]);
        foreach (var p in positions)
            dc.DrawEllipse(FondPoint, crayon, p, 3.5, 3.5);
    }
}
