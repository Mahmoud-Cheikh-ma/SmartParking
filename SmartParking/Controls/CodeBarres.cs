using System.Windows;
using System.Windows.Media;

namespace SmartParking.Controls;

/// <summary>
/// Dessine un code-barres Code 128 (barres noires sur fond blanc) pour le texte donné.
/// Utilisé sur le ticket d'entrée et sur le reçu de paiement.
/// </summary>
public class CodeBarres : FrameworkElement
{
    public static readonly DependencyProperty ValeurProperty = DependencyProperty.Register(
        nameof(Valeur), typeof(string), typeof(CodeBarres),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public string Valeur
    {
        get => (string)GetValue(ValeurProperty);
        set => SetValue(ValeurProperty, value);
    }

    private const int MargeModules = 10; // zone blanche obligatoire de chaque côté

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, ActualWidth, ActualHeight));
        if (string.IsNullOrEmpty(Valeur) || ActualWidth <= 0) return;

        var modules = Code128.Modules(Valeur);
        // Largeur d'un module arrondie au pixel près : des barres nettes, lisibles par un lecteur
        double module = Math.Max(1, Math.Floor(ActualWidth / (modules.Length + 2 * MargeModules)));
        double x = Math.Round((ActualWidth - modules.Length * module) / 2);
        for (int i = 0; i < modules.Length;)
        {
            int debut = i;
            while (i < modules.Length && modules[i] == modules[debut]) i++;   // suite de modules identiques
            if (modules[debut] == '1')
                dc.DrawRectangle(Brushes.Black, null, new Rect(x + debut * module, 0, (i - debut) * module, ActualHeight));
        }
    }

    public CodeBarres()
    {
        SnapsToDevicePixels = true;
        RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);   // pas d'anticrénelage : barres franches
    }
}
