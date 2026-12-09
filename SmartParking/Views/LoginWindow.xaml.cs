using System.Windows;
using SmartParking.Data;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Connexion : seul l'administrateur utilise l'application.</summary>
public partial class LoginWindow : Window
{
    private static bool _baseInitialisee;

    public LoginWindow()
    {
        InitializeComponent();
        TxtDemo.Text = $"Démo : {DbInitializer.EmailAdmin} / {DbInitializer.MotDePasseAdmin}";
        TxtEmail.Text = DbInitializer.EmailAdmin;
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_baseInitialisee) { TxtMotDePasse.Focus(); return; }

        // Au premier lancement, la base de démonstration est créée (quelques secondes)
        BtnConnexion.IsEnabled = false;
        BtnConnexion.Content = "Préparation du parking…";
        try
        {
            await Task.Run(DbInitializer.Initialiser);
            _baseInitialisee = true;
        }
        catch (Exception ex)
        {
            AfficherErreur($"Impossible de créer la base de données : {ex.Message}");
        }
        BtnConnexion.Content = "Se connecter";
        BtnConnexion.IsEnabled = _baseInitialisee;
        TxtMotDePasse.Focus();
    }

    private void BtnConnexion_Click(object sender, RoutedEventArgs e)
    {
        var admin = AuthService.Connecter(TxtEmail.Text, TxtMotDePasse.Password);
        if (admin is null)
        {
            AfficherErreur("E-mail ou mot de passe incorrect.");
            return;
        }

        Session.AdminConnecte = admin;
        new MainWindow().Show();
        Close();
    }

    private void BtnNouvelAdmin_Click(object sender, RoutedEventArgs e)
    {
        var fenetre = new NouvelAdminWindow { Owner = this };
        if (fenetre.ShowDialog() == true)
        {
            TxtEmail.Text = fenetre.EmailCree;
            TxtMotDePasse.Clear();
            TxtMotDePasse.Focus();
            TxtErreur.Visibility = Visibility.Collapsed;
        }
    }

    private void AfficherErreur(string message)
    {
        TxtErreur.Text = message;
        TxtErreur.Visibility = Visibility.Visible;
    }
}
