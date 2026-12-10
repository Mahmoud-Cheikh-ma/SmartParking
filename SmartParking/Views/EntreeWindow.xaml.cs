using System.Windows;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>
/// Entrée d'un véhicule sur une place libre (premier arrivé, premier servi).
/// L'administrateur tape la plaque lue par la caméra ; si c'est la plaque d'un abonné, il est reconnu.
/// </summary>
public partial class EntreeWindow : Window
{
    private readonly Place _place;

    public Stationnement? StationnementCree { get; private set; }

    public EntreeWindow(Place place)
    {
        InitializeComponent();
        _place = place;
        var niveau = ParkingService.Place(place.Id)?.Niveau;
        TxtPlace.Text = $"Place {place.Numero} · {place.Type.Libelle()} · {niveau?.Nom}";
        Led.Afficher(ParkingService.EtatNiveaux(), place.NiveauId);

        ChkPmr.Visibility = place.Type == TypePlace.Handicape ? Visibility.Visible : Visibility.Collapsed;
        TxtPlaque.Focus();

        decimal frais = ParkingService.Reglages().FraisTicketPerdu;
        TxtInfo.Text = niveau is { ReserveAbonnes: true }
            ? "Niveau réservé : la barrière ne s'ouvre que pour la plaque d'un abonné."
            : $"Un ticket avec code-barres est imprimé. Gardez-le : un ticket perdu coûte {frais:0.00} DH de frais.";
    }

    private void BtnValider_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            StationnementCree = StationnementService.Entrer(TxtPlaque.Text, _place.Id, ChkPmr.IsChecked == true);
            DialogResult = true;
        }
        catch (ParkingException ex)
        {
            TxtErreur.Text = ex.Message;
            TxtErreur.Visibility = Visibility.Visible;
        }
    }
}
