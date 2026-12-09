namespace SmartParking.Models;

/// <summary>
/// Plan d'un niveau du parking du centre commercial (dimensions en pixels sur la carte).
/// Chaque niveau : 4 rangées (A, B, C, D) de 8 places = 32 places.
///
///   ┌────────────── CENTRE COMMERCIAL ──────────────┐
///   │ ACCÈS │ A01 A02 … A08                          │ ENTRÉE
///   │ MALL  │ ← ← ← allée 1 ← ← ←                    │ (compteur
///   │ (lift)│ B01 B02 … B08                          │  de places)
///   │       │ C01 C02 … C08                          │
///   │       │ → → → allée 2 → → →                    │ SORTIE
///   │       │ D01 D02 … D08                          │
///   └───────────────────────────────────────────────┘
///   La colonne 01 (A01, B01, C01, D01) est la plus proche de l'accès au mall : places PMR.
/// </summary>
public static class PlanParking
{
    public const double Largeur = 940, Hauteur = 640;
    public const double X0 = 150, PasX = 84, LargeurPlace = 72, HauteurPlace = 100;
    public const int PlacesParRangee = 8;
    public static readonly string[] Rangees = { "A", "B", "C", "D" };

    // Centre vertical des deux allées de circulation
    public const double YAllee1 = 200, YAllee2 = 480;

    // Bloc « accès au centre commercial » (ascenseur + escalier), à gauche
    public const double AccesX = 14, AccesY = 170, AccesLargeur = 90, AccesHauteur = 340;

    public static double YRangee(int rangee) => rangee switch { 0 => 60, 1 => 240, 2 => 340, _ => 520 };

    /// <summary>Numéro affiché : « 2-C03 » = niveau 2, rangée C, place 3.</summary>
    public static string Numero(int niveau, int rangee, int index) => $"{niveau}-{Rangees[rangee]}{index + 1:00}";

    /// <summary>
    /// Type de chaque place. La première place de chaque rangée (A01, B01, C01, D01) est la plus proche
    /// de l'accès au mall : elle est toujours réservée aux personnes à mobilité réduite.
    /// </summary>
    public static TypePlace TypePour(bool niveauAbonnes, int rangee, int index) => (rangee, index) switch
    {
        (_, 0) => TypePlace.Handicape,
        (2, >= 6) => TypePlace.Electrique,
        (3, >= 6) => niveauAbonnes ? TypePlace.Electrique : TypePlace.Moto,
        _ => TypePlace.Standard
    };
}
