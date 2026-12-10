namespace SmartParking.Models;

/// <summary>Un niveau du parking du centre commercial (niveau 1 = réservé aux abonnés).</summary>
public class Niveau
{
    public int Id { get; set; }
    public string Nom { get; set; } = "";
    public int Ordre { get; set; }

    /// <summary>Niveau réservé aux abonnés (la barrière ne s'ouvre qu'avec une carte d'abonné valable).</summary>
    public bool ReserveAbonnes { get; set; }

    public List<Place> Places { get; set; } = new();

    public override string ToString() => Nom;
}

/// <summary>Une place de parking, avec sa position sur la carte (X, Y en pixels).</summary>
public class Place
{
    public int Id { get; set; }
    public string Numero { get; set; } = "";
    public TypePlace Type { get; set; }

    /// <summary>État actuel, recalculé toutes les 3 secondes par le moteur temps réel.</summary>
    public StatutPlace Statut { get; set; } = StatutPlace.Libre;

    /// <summary>Mise hors service manuelle par l'administrateur.</summary>
    public bool HorsService { get; set; }

    // Position et taille du rectangle dessiné sur la carte interactive
    public double X { get; set; }
    public double Y { get; set; }
    public double Largeur { get; set; } = 72;
    public double Hauteur { get; set; } = 100;

    public int NiveauId { get; set; }
    public Niveau? Niveau { get; set; }

    // Deux places sont égales si elles ont le même numéro (Equals + GetHashCode cohérents)
    public override bool Equals(object? obj) => obj is Place autre && autre.Numero == Numero;
    public override int GetHashCode() => Numero.GetHashCode();

    public override string ToString() => $"Place {Numero} ({Type.Libelle()})";
}

/// <summary>
/// Un stationnement : de l'entrée du véhicule (la caméra lit la plaque, la borne imprime le ticket)
/// jusqu'à sa sortie. Pas de réservation : la première voiture arrivée prend la place.
/// AbonneId est null pour un visiteur.
/// </summary>
public class Stationnement
{
    public int Id { get; set; }

    public int PlaceId { get; set; }
    public Place? Place { get; set; }

    public int? AbonneId { get; set; }
    public Abonne? Abonne { get; set; }

    public string Immatriculation { get; set; } = "";
    public DateTime Entree { get; set; }
    public DateTime? Sortie { get; set; }
    public StatutStationnement Statut { get; set; } = StatutStationnement.EnCours;

    /// <summary>Entrée enregistrée à la main par l'administrateur (sinon : détectée par la caméra).</summary>
    public bool EntreeManuelle { get; set; }

    public Paiement? Paiement { get; set; }

    // --- Propriétés calculées (non stockées) ---

    /// <summary>Le véhicule occupe encore sa place (garé, ou payé mais pas encore sorti).</summary>
    public bool EstDansLeParking => Statut != StatutStationnement.Termine;

    /// <summary>État court affiché dans les listes.</summary>
    public string Etat => Statut switch
    {
        StatutStationnement.Paye => $"Payé · sortie avant {Paiement?.LimiteSortie:HH:mm}",
        StatutStationnement.Termine => "Sorti",
        _ => Formule
    };

    /// <summary>Numéro imprimé sur le ticket et dans son code-barres : l'identifiant sur 8 chiffres.</summary>
    public string NumeroTicket => Id.ToString("D8");

    /// <summary>Abonné dont l'abonnement est valable : stationnement inclus, pas de ticket.</summary>
    public bool EstAbonne => Abonne?.EstActif ?? false;

    public TimeSpan Duree => (Sortie ?? DateTime.Now) - Entree;
    public string DureeTexte => Duree.Lisible();
    public string Client => Abonne?.NomComplet ?? "Visiteur";
    public string Formule => Abonne is null ? "Visiteur" : Abonne.EstActif ? "Abonné" : "Abonné (expiré)";

    /// <summary>Identifiant lu sur un ticket (« 0000 4821 », « 00004821 » ou « 4821 »).</summary>
    public static int? IdDepuisTicket(string? numero)
    {
        var chiffres = new string((numero ?? "").Where(char.IsDigit).ToArray());
        return chiffres.Length is > 0 and <= 9 && int.TryParse(chiffres, out int id) && id > 0 ? id : null;
    }

    public override string ToString() => $"Ticket {NumeroTicket} — {Place?.Numero} — {Entree:dd/MM HH:mm}";
}

public class Paiement
{
    public int Id { get; set; }
    public int StationnementId { get; set; }
    public Stationnement? Stationnement { get; set; }

    /// <summary>Total payé (temps passé + frais de ticket perdu + supplément éventuel).</summary>
    public decimal Montant { get; set; }

    /// <summary>
    /// Après le paiement, le conducteur a 30 minutes pour passer la barrière de sortie (jusqu'à LimiteSortie).
    /// En retard, il paie un supplément à la caisse, et un nouveau délai de 30 minutes commence.
    /// </summary>
    public DateTime LimiteSortie { get; set; }

    /// <summary>Supplément payé parce que le délai de 30 minutes pour sortir a été dépassé.</summary>
    public decimal Supplement { get; set; }

    /// <summary>Frais ajoutés quand le client a perdu son ticket (50 DH par défaut).</summary>
    public decimal FraisTicketPerdu { get; set; }

    public DateTime Date { get; set; } = DateTime.Now;
    public MoyenPaiement Moyen { get; set; }
    public string Reference { get; set; } = "";

    public bool TicketPerdu => FraisTicketPerdu > 0;
    public decimal MontantStationnement => Montant - FraisTicketPerdu - Supplement;
}

/// <summary>Prix horaire de chaque type de place (modifiable par l'administrateur).</summary>
public class TarifConfig
{
    public TypePlace Type { get; set; }
    public decimal PrixHoraire { get; set; }

    public string TypeTexte => Type.Libelle();
    public string Regle => SmartParking.Tarification.Tarifs.Pour(Type).Description;
}

/// <summary>Réglages du parking (une seule ligne en base), modifiables par l'administrateur.</summary>
public class Parametres
{
    public const decimal FraisTicketPerduParDefaut = 50m;
    public const decimal PrixAbonnementParDefaut = 400m;
    public const decimal PrixCarteParDefaut = 10m;

    /// <summary>Temps accordé pour passer la barrière de sortie après le paiement.</summary>
    public const int DelaiSortieMinutes = 30;

    public int Id { get; set; } = 1;
    public decimal FraisTicketPerdu { get; set; } = FraisTicketPerduParDefaut;
    public decimal PrixAbonnementMensuel { get; set; } = PrixAbonnementParDefaut;

    /// <summary>Prix de la carte d'abonné, payé une seule fois à l'inscription (10 DH par défaut).</summary>
    public decimal PrixCarte { get; set; } = PrixCarteParDefaut;
}
