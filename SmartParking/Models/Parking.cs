namespace SmartParking.Models;

/// <summary>
/// Classe abstraite (héritage) : une personne connue du parking.
/// On ne crée jamais une « Personne » directement : on crée un Admin ou un Abonne.
/// EF Core range les deux classes filles dans la même table (héritage TPH).
/// </summary>
public abstract class Personne
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public string Prenom { get; set; } = "";

    // Propriété calculée (lecture seule → non stockée en base)
    public string NomComplet => $"{Prenom} {Nom}";

    /// <summary>Chaque classe fille doit donner son rôle (propriété abstraite → polymorphisme).</summary>
    public abstract string Role { get; }

    public override string ToString() => $"{NomComplet} ({Role})";
}

/// <summary>L'administrateur : la seule personne qui se connecte à l'application.</summary>
public class Admin : Personne
{
    public string Email { get; set; } = "";

    /// <summary>On ne stocke jamais le mot de passe : seulement son empreinte SHA-256.</summary>
    public string MotDePasseHash { get; set; } = "";

    public override string Role => "Administrateur";
}

/// <summary>
/// Abonné : client qui achète une carte (10 DH, une seule fois) puis paie 1, 3 ou 12 mois d'abonnement.
/// Sa carte ouvre la barrière tant que l'abonnement est valable ; il peut se garer à tous les niveaux,
/// et le niveau 1 lui est réservé. Classe scellée (pas d'héritage possible).
/// </summary>
public sealed class Abonne : Personne
{
    public string Immatriculation { get; set; } = "";

    /// <summary>Période payée, à partir du paiement (ex. un mois : du 09/11 à 10:30 au 09/12 à 10:30).</summary>
    public DateTime AbonnementDebut { get; set; }
    public DateTime AbonnementFin { get; set; }

    /// <summary>Numéro de la carte actuelle : 1 à l'inscription, +1 à chaque carte perdue (l'ancienne est bloquée).</summary>
    public int VersionCarte { get; set; } = 1;

    /// <summary>Numéro imprimé sur la carte : AB-0021, puis AB-0021-2 après une carte perdue.</summary>
    public string NumeroCarte => VersionCarte <= 1 ? $"AB-{Id:D4}" : $"AB-{Id:D4}-{VersionCarte}";

    /// <summary>Paiements de l'abonné : carte, mois d'abonnement, carte perdue.</summary>
    public List<PaiementAbonnement> Paiements { get; set; } = new();

    /// <summary>Carte de stationnement pour personne à mobilité réduite (accès aux places PMR).</summary>
    public bool CartePmr { get; set; }

    public List<Stationnement> Stationnements { get; set; } = new();

    public override string Role => "Abonné";

    /// <summary>Abonnement valable en ce moment. Sinon la carte est refusée : la barrière ne s'ouvre pas.</summary>
    public bool EstActif => DateTime.Now < AbonnementFin;

    public int JoursRestants => (AbonnementFin.Date - DateTime.Today).Days;
    public bool ExpireBientot => EstActif && JoursRestants <= 7;

    public string EtatAbonnement =>
        !EstActif ? $"Expiré le {AbonnementFin:dd/MM/yyyy} à {AbonnementFin:HH:mm}"
        : JoursRestants == 0 ? $"Expire aujourd'hui à {AbonnementFin:HH:mm}"
        : ExpireBientot ? $"Expire dans {JoursRestants} j"
        : $"Jusqu'au {AbonnementFin:dd/MM/yyyy}";
}
