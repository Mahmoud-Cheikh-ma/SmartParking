using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SmartParking.Models;

namespace SmartParking.Converters;

/// <summary>Affiche une énumération en français dans le XAML (ex. EnCours → « En cours »).</summary>
public class LibelleConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Libelles.LibelleDe(value);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Donne la couleur (définie dans Themes/Palette.xaml) d'un statut de place ou de stationnement.</summary>
public class StatutVersCouleurConverter : IValueConverter
{
    /// <summary>Pinceau de la palette de l'application (ex. « CouleurLibre »).</summary>
    public static Brush Theme(string cle) =>
        Application.Current?.TryFindResource(cle) as Brush ?? Brushes.Gray;

    public static SolidColorBrush Pinceau(string hex)
    {
        var pinceau = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        pinceau.Freeze();
        return pinceau;
    }

    public static Brush Pour(StatutPlace statut) => statut switch
    {
        StatutPlace.Libre => Theme("CouleurLibre"),
        StatutPlace.Occupee => Theme("CouleurOccupee"),
        _ => Theme("CouleurHorsService")
    };

    public static Brush Pour(StatutStationnement statut) => statut switch
    {
        StatutStationnement.EnCours => Theme("CouleurEnCours"),
        StatutStationnement.Paye => Theme("CouleurLibre"),
        _ => Theme("CouleurHorsService")
    };

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        StatutPlace s => Pour(s),
        StatutStationnement r => Pour(r),
        _ => Theme("CouleurHorsService")
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
