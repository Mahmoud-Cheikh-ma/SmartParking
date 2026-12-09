using SmartParking.Models;

namespace SmartParking.Tarification;

/// <summary>
/// Contrat commun à toutes les règles de prix (interface).
/// Chaque type de place a sa propre classe → polymorphisme : on appelle CalculerPrix()
/// sans savoir quelle règle exacte s'applique.
/// </summary>
public interface ITarification
{
    TypePlace Type { get; }
    string Description { get; }
    decimal CalculerPrix(TimeSpan duree, decimal prixHoraire);
}

/// <summary>Règle de base : facturation par demi-heure entamée, minimum 30 minutes.</summary>
public abstract class TarificationBase : ITarification
{
    public abstract TypePlace Type { get; }
    public abstract string Description { get; }

    protected static int DemiHeures(TimeSpan duree) =>
        Math.Max(1, (int)Math.Ceiling(duree.TotalMinutes / 30.0));

    public virtual decimal CalculerPrix(TimeSpan duree, decimal prixHoraire) =>
        Math.Round(DemiHeures(duree) * prixHoraire / 2m, 2);
}

public class TarifStandard : TarificationBase
{
    public override TypePlace Type => TypePlace.Standard;
    public override string Description => "Par demi-heure entamée (min. 30 min)";
}

public class TarifElectrique : TarificationBase
{
    public const decimal FraisRecharge = 5m;
    public override TypePlace Type => TypePlace.Electrique;
    public override string Description => $"Par demi-heure + {FraisRecharge} DH de recharge";

    public override decimal CalculerPrix(TimeSpan duree, decimal prixHoraire) =>
        base.CalculerPrix(duree, prixHoraire) + FraisRecharge;
}

public class TarifHandicape : TarificationBase
{
    public const int HeuresGratuites = 2;
    public override TypePlace Type => TypePlace.Handicape;
    public override string Description => $"{HeuresGratuites} premières heures gratuites";

    public override decimal CalculerPrix(TimeSpan duree, decimal prixHoraire)
    {
        var payant = duree - TimeSpan.FromHours(HeuresGratuites);
        return payant <= TimeSpan.Zero ? 0m : base.CalculerPrix(payant, prixHoraire);
    }
}

public class TarifMoto : TarificationBase
{
    public const decimal PlafondJournalier = 20m;
    public override TypePlace Type => TypePlace.Moto;
    public override string Description => $"Par demi-heure, plafonné à {PlafondJournalier} DH / jour";

    public override decimal CalculerPrix(TimeSpan duree, decimal prixHoraire)
    {
        int jours = Math.Max(1, (int)Math.Ceiling(duree.TotalDays));
        return Math.Min(base.CalculerPrix(duree, prixHoraire), PlafondJournalier * jours);
    }
}

/// <summary>Fabrique statique : renvoie la bonne règle pour un type de place.</summary>
public static class Tarifs
{
    private static readonly Dictionary<TypePlace, ITarification> Regles = new()
    {
        [TypePlace.Standard] = new TarifStandard(),
        [TypePlace.Electrique] = new TarifElectrique(),
        [TypePlace.Handicape] = new TarifHandicape(),
        [TypePlace.Moto] = new TarifMoto()
    };

    public static ITarification Pour(TypePlace type) => Regles[type];

    /// <summary>Prix par défaut (DH / heure) utilisés au premier lancement.</summary>
    public static readonly IReadOnlyDictionary<TypePlace, decimal> PrixParDefaut = new Dictionary<TypePlace, decimal>
    {
        [TypePlace.Standard] = 10m,
        [TypePlace.Electrique] = 12m,
        [TypePlace.Handicape] = 5m,
        [TypePlace.Moto] = 4m
    };
}
