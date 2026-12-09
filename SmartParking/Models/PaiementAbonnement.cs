namespace SmartParking.Models;

/// <summary>
/// Argent encaissé pour un abonné (et non pour un stationnement) : la carte à l'inscription,
/// les mois d'abonnement (1, 3 ou 12), ou une nouvelle carte après une carte perdue.
/// Ces montants comptent dans les recettes du tableau de bord.
/// </summary>
public class PaiementAbonnement
{
    public int Id { get; set; }

    public int AbonneId { get; set; }
    public Abonne? Abonne { get; set; }

    public DateTime Date { get; set; }

    /// <summary>Ce qui est payé, en clair : « Carte + 1 mois », « 3 mois », « Carte perdue »…</summary>
    public string Motif { get; set; } = "";

    /// <summary>Nombre de mois payés (0 pour une carte perdue).</summary>
    public int Mois { get; set; }

    public decimal Montant { get; set; }
    public MoyenPaiement Moyen { get; set; }
    public string Reference { get; set; } = "";

    /// <summary>Carte remise ou utilisée à ce moment-là, et fin de l'abonnement après ce paiement.</summary>
    public string NumeroCarte { get; set; } = "";
    public DateTime ValableJusquau { get; set; }
}
