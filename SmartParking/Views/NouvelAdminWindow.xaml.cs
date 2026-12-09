using System.Windows;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Création d'un administrateur, autorisée par le nom et le mot de passe d'un administrateur existant.</summary>
public partial class NouvelAdminWindow : Window
{
    public string EmailCree { get; private set; } = "";

    public NouvelAdminWindow()
    {
        InitializeComponent();
        TxtAdmin.Focus();
    }

    private void BtnCreer_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var admin = AuthService.CreerAdministrateur(TxtAdmin.Text, TxtMotDePasseAdmin.Password,
                                                        TxtPrenom.Text, TxtNom.Text, TxtEmail.Text,
                                                        TxtMotDePasse.Password, TxtConfirmation.Password);
            EmailCree = admin.Email;
            MessageBox.Show($"Bienvenue, {admin.Prenom} ! Le compte administrateur est créé.", "Nouvel administrateur",
                            MessageBoxButton.OK, MessageBoxImage.Information);
            DialogResult = true;
        }
        catch (ParkingException ex)
        {
            TxtErreur.Text = ex.Message;
            TxtErreur.Visibility = Visibility.Visible;
        }
    }
}
