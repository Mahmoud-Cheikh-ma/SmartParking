namespace SmartParking.Models;

/// <summary>
/// Méthodes d'extension (classe statique) qui donnent un texte lisible en français
/// pour chaque valeur d'énumération. Exemple : StatutStationnement.EnCours.Libelle() → "Garé".
/// </summary>
public static class Libelles
{
    public static string Libelle(this TypePlace type) => type switch
    {
        TypePlace.Standard => "Standard",
        TypePlace.Electrique => "Électrique",
        TypePlace.Handicape => "PMR (handicapé)",
        TypePlace.Moto => "Moto",
        _ => type.ToString()
    };

    public static string Libelle(this StatutPlace statut) => statut switch
    {
        StatutPlace.Libre => "Libre",
        StatutPlace.Occupee => "Occupée",
        StatutPlace.HorsService => "Hors service",
        _ => statut.ToString()
    };

    public static string Libelle(this StatutStationnement statut) => statut switch
    {
        StatutStationnement.EnCours => "Garé",
        StatutStationnement.Paye => "Payé",
        StatutStationnement.Termine => "Sorti",
        _ => statut.ToString()
    };

    public static string Libelle(this MoyenPaiement moyen) => moyen switch
    {
        MoyenPaiement.CarteBancaire => "Carte bancaire",
        MoyenPaiement.Especes => "Espèces",
        MoyenPaiement.PaiementMobile => "Paiement mobile",
        MoyenPaiement.Abonnement => "Abonnement",
        _ => moyen.ToString()
    };

    /// <summary>Version générique utilisée par le convertisseur XAML.</summary>
    public static string LibelleDe(object? valeur) => valeur switch
    {
        TypePlace t => t.Libelle(),
        StatutPlace s => s.Libelle(),
        StatutStationnement r => r.Libelle(),
        MoyenPaiement m => m.Libelle(),
        null => "",
        _ => valeur.ToString() ?? ""
    };

    /// <summary>Met une plaque au format standard : majuscules, tirets, sans espaces (« 12345 a 6 » → « 12345-A-6 »).</summary>
    public static string NormaliserPlaque(string? plaque)
    {
        if (string.IsNullOrWhiteSpace(plaque)) return "";
        var morceaux = plaque.Trim().ToUpperInvariant()
                             .Split(new[] { ' ', '-', '|', '/', '_' }, StringSplitOptions.RemoveEmptyEntries);
        return string.Join("-", morceaux);
    }

    /// <summary>Plaque plausible : 3 à 15 caractères (lettres, chiffres, tirets), au moins un chiffre.</summary>
    public static bool PlaqueValide(string plaque) =>
        plaque.Length is >= 3 and <= 15 && plaque.Any(char.IsDigit)
        && plaque.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '-');

    /// <summary>Numéro de ticket lisible : « 00004821 » → « 0000 4821 ».</summary>
    public static string TicketLisible(string numero) =>
        numero.Length == 8 ? $"{numero[..4]} {numero[4..]}" : numero;

    /// <summary>Durée lisible : 1 h 30, 45 min…</summary>
    public static string Lisible(this TimeSpan duree)
    {
        if (duree.TotalMinutes < 60) return $"{Math.Max(0, (int)Math.Round(duree.TotalMinutes))} min";
        int heures = (int)duree.TotalHours;
        return duree.Minutes == 0 ? $"{heures} h" : $"{heures} h {duree.Minutes:00}";
    }
}
