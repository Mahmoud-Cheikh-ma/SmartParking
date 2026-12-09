using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using SmartParking.Services;

namespace SmartParking;

public partial class App : Application
{
    public App()
    {
        // Affichage à la française : 10,00 DH, dates jj/mm/aaaa
        var francais = new CultureInfo("fr-FR");
        CultureInfo.DefaultThreadCurrentCulture = francais;
        CultureInfo.DefaultThreadCurrentUICulture = francais;
        Thread.CurrentThread.CurrentCulture = francais;
        Thread.CurrentThread.CurrentUICulture = francais;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(francais.IetfLanguageTag)));

        // Filet de sécurité : toute erreur non prévue est affichée au lieu de fermer l'application
        DispatcherUnhandledException += (_, e) =>
        {
            var message = e.Exception is ParkingException
                ? e.Exception.Message
                : $"Une erreur inattendue s'est produite :\n{e.Exception.Message}";
            MessageBox.Show(message, "Smart Parking", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }
}
