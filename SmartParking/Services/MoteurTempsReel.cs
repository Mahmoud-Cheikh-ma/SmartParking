using System.Diagnostics;
using System.Windows.Threading;
using SmartParking.Data;

namespace SmartParking.Services;

/// <summary>
/// « Temps réel » : toutes les 3 secondes, on simule les capteurs, on met à jour les statuts,
/// puis on prévient les écrans (événement EtatChange) pour qu'ils se redessinent.
/// </summary>
public static class MoteurTempsReel
{
    private static readonly DispatcherTimer Minuteur = new() { Interval = TimeSpan.FromSeconds(3) };
    private static bool _abonne;

    /// <summary>Active ou coupe la simulation des capteurs (les entrées manuelles restent possibles).</summary>
    public static bool SimulationActive { get; set; } = true;

    public static event EventHandler? EtatChange;

    public static void Demarrer()
    {
        if (!_abonne)
        {
            Minuteur.Tick += (_, _) => Tick();
            _abonne = true;
        }
        Minuteur.Start();
        Tick();
    }

    public static void Arreter() => Minuteur.Stop();

    public static void Tick()
    {
        try
        {
            using var db = new ParkingContext();
            if (SimulationActive) SimulateurCapteurs.Tick(db);
            StationnementService.MettreAJourStatuts(db);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Erreur moteur temps réel : {ex.Message}");
        }
        EtatChange?.Invoke(null, EventArgs.Empty);
    }
}
