namespace SmartParking.Models;

/// <summary>Type d'une place de parking (chaque type a sa propre tarification).</summary>
public enum TypePlace
{
    Standard,
    Electrique,
    Handicape,
    Moto
}

/// <summary>
/// État d'une place à l'instant présent (recalculé par le moteur temps réel).
/// Il n'y a pas de réservation : la première voiture arrivée prend la place.
/// </summary>
public enum StatutPlace
{
    Libre,
    Occupee,
    HorsService
}

/// <summary>
/// Cycle de vie d'un stationnement : EnCours → Paye → Termine.
/// Pas de statut « impayé » : la barrière de sortie ne s'ouvre jamais si le ticket n'est pas payé.
/// </summary>
public enum StatutStationnement
{
    EnCours,   // le véhicule est garé, le ticket n'est pas encore payé
    Paye,      // payé à la caisse : 30 minutes pour passer la barrière de sortie
    Termine    // le véhicule est sorti
}

public enum MoyenPaiement
{
    CarteBancaire,
    Especes,
    PaiementMobile,
    Abonnement    // stationnement inclus dans l'abonnement (montant 0)
}
