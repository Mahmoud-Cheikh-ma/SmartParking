using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>Reçu imprimable : d'un stationnement (code-barres du ticket) ou d'un paiement d'abonné.</summary>
public partial class RecuWindow : Window
{
    private readonly string _reference;

    /// <summary>Reçu d'un stationnement payé à la caisse.</summary>
    public RecuWindow(Paiement paiement)
        : this(PaiementService.Recu(paiement), paiement.Reference, paiement.Stationnement?.NumeroTicket ?? "") { }

    /// <summary>Reçu d'un abonné : carte, mois d'abonnement ou carte perdue.</summary>
    public RecuWindow(PaiementAbonnement paiement)
        : this(AbonneService.Recu(paiement), paiement.Reference, paiement.Id.ToString("D8")) { }

    private RecuWindow(string texte, string reference, string codeBarres)
    {
        InitializeComponent();
        _reference = reference;
        TxtRecu.Text = texte;
        Code.Valeur = codeBarres;
        TxtCode.Text = codeBarres;
    }

    private void BtnImprimer_Click(object sender, RoutedEventArgs e)
    {
        var impression = new PrintDialog();
        if (impression.ShowDialog() == true)
            impression.PrintVisual(Papier, $"Reçu {_reference}");
    }

    private void BtnEnregistrer_Click(object sender, RoutedEventArgs e)
    {
        var dialogue = new SaveFileDialog
        {
            FileName = $"Recu_{_reference}.txt",
            Filter = "Fichier texte (*.txt)|*.txt",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dialogue.ShowDialog(this) == true)
        {
            File.WriteAllText(dialogue.FileName, TxtRecu.Text);
            MessageBox.Show("Reçu enregistré.", "Reçu", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
