using System.Windows;
using System.Windows.Controls;
using SmartParking.Models;
using SmartParking.Services;

namespace SmartParking.Views;

/// <summary>
/// Ticket imprimé à l'entrée : numéro, plaque, heure, place et code-barres (Code 128).
/// À la caisse, le code-barres est scanné ; sans ticket, la voiture est retrouvée par sa plaque (avec des frais).
/// Les abonnés n'ont pas de ticket : la barrière lit leur plaque.
/// </summary>
public partial class TicketWindow : Window
{
    private readonly Stationnement _stationnement;

    public TicketWindow(Stationnement s)
    {
        InitializeComponent();
        _stationnement = s;
        var reglages = ParkingService.Reglages();

        TxtType.Text = s.Abonne is { } carte ? $"ACCÈS ABONNÉ · CARTE {carte.NumeroCarte}" : "TICKET D'ENTRÉE";
        TxtNumero.Text = Libelles.TicketLisible(s.NumeroTicket);
        TxtPlaque.Text = s.Immatriculation;
        TxtEntree.Text = s.Entree.ToString("dd/MM/yyyy  HH:mm");
        TxtPlace.Text = $"{s.Place?.Numero} · {s.Place?.Niveau?.Nom}";
        TxtTarif.Text = s.EstAbonne
            ? $"Inclus dans l'abonnement ({s.Abonne!.NomComplet})"
            : s.Place is { } p ? $"{ParkingService.PrixHoraire(p.Type):0.00} DH / heure ({p.Type.Libelle()})" : "";
        Code.Valeur = s.NumeroTicket;
        TxtCode.Text = s.NumeroTicket;
        TxtPied.Text = s.Abonne is { } a
            ? $"Abonné : votre carte ouvre la barrière jusqu'au {a.AbonnementFin:dd/MM/yyyy à HH:mm}."
            : $"Payez à la caisse avant de reprendre votre véhicule : vous aurez ensuite 30 min pour sortir.\n" +
              $"Ticket perdu : {reglages.FraisTicketPerdu:0.00} DH de frais.";
    }

    private void BtnImprimer_Click(object sender, RoutedEventArgs e)
    {
        var impression = new PrintDialog();
        if (impression.ShowDialog() == true)
            impression.PrintVisual(Papier, $"Ticket {_stationnement.NumeroTicket}");
    }
}
