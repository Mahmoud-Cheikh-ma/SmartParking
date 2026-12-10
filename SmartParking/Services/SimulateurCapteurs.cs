using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

/// <summary>
/// Simule les capteurs et les caméras de lecture de plaques du parking du centre commercial.
/// Niveau 1 : les abonnés (abonnement valable), dont la carte ouvre la barrière.
/// Niveaux 2 et 3 : les visiteurs (plaques au hasard), et parfois un abonné (il a accès à tous les niveaux).
/// Un visiteur paie à la caisse puis passe la barrière quelques minutes plus tard ; quelques-uns perdent leur ticket.
/// Dans un vrai parking, ces informations viendraient des capteurs au sol et des caméras.
/// </summary>
public static class SimulateurCapteurs
{
    private static readonly Random Hasard = new();
    private static readonly MoyenPaiement[] Moyens =
        { MoyenPaiement.CarteBancaire, MoyenPaiement.Especes, MoyenPaiement.PaiementMobile };

    private static bool EstWeekEnd(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>Temps entre le paiement et le passage de la barrière : de 2 à 20 minutes, parfois 40 (retard).</summary>
    private static int MinutesPourSortir(int stationnementId) =>
        stationnementId % 12 == 0 ? 40 : 2 + stationnementId % 19;

    /// <summary>Taux d'occupation visé pour les niveaux 2 et 3, selon les heures d'ouverture du mall.</summary>
    public static double CiblePublic(DateTime d)
    {
        double cible = d.Hour switch
        {
            < 9 => 0.03,
            < 11 => 0.35,
            < 14 => 0.60,
            < 17 => 0.55,
            < 21 => 0.85,
            < 22 => 0.50,
            _ => 0.12
        };
        return EstWeekEnd(d) ? Math.Min(0.95, cible * 1.15) : cible;
    }

    /// <summary>Taux d'occupation visé pour le niveau 1 (abonnés).</summary>
    public static double CibleAbonnes(DateTime d) => d.Hour switch
    {
        < 8 => 0.05,
        < 18 => EstWeekEnd(d) ? 0.40 : 0.75,
        < 22 => 0.45,
        _ => 0.08
    };

    public static string ImmatriculationAleatoire(Random rnd)
    {
        const string lettres = "ABDEHW"; // lettres utilisées sur les plaques marocaines
        return $"{rnd.Next(10000, 99999)}-{lettres[rnd.Next(lettres.Length)]}-{rnd.Next(1, 90)}";
    }

    /// <summary>Un « tick » de simulation (appelé toutes les 3 secondes).</summary>
    public static void Tick(ParkingContext db)
    {
        var maintenant = DateTime.Now;
        var niveaux = db.Niveaux.ToDictionary(n => n.Id);
        var places = db.Places.ToList();
        var placeParId = places.ToDictionary(p => p.Id);
        bool AuNiveau1(Stationnement s) => niveaux[placeParId[s.PlaceId].NiveauId].ReserveAbonnes;

        var garees = db.Stationnements.Include(s => s.Abonne).Include(s => s.Paiement)
                       .Where(s => s.Statut != StatutStationnement.Termine)
                       .ToList();
        var abonnes = db.Abonnes.ToList();

        // 1. Sorties : le visiteur qui a payé rejoint sa voiture et passe la barrière quelques minutes plus tard.
        //    Environ 1 sur 12 traîne 40 minutes : il dépasse les 30 minutes et paie un supplément à la caisse.
        foreach (var s in garees.Where(s => s.Statut == StatutStationnement.Paye && !s.EntreeManuelle).ToList())
        {
            var heurePaiement = s.Paiement!.LimiteSortie.AddMinutes(-Parametres.DelaiSortieMinutes);
            if (maintenant < heurePaiement.AddMinutes(MinutesPourSortir(s.Id))) continue;
            if (maintenant > s.Paiement.LimiteSortie)
                PaiementService.Encaisser(db, s, s.Paiement.Moyen, maintenant, ticketPerdu: false);   // supplément
            PaiementService.Sortir(db, s, maintenant);
            garees.Remove(s);
        }

        // 2. Départs. Ne partent jamais tout seuls : les entrées faites à la main par l'administrateur,
        //    et les abonnés dont l'abonnement a expiré pendant le stationnement (leur carte n'ouvre plus
        //    la barrière : l'administrateur s'en occupe à la caisse).
        var simules = garees.Where(s => s.Statut == StatutStationnement.EnCours && !s.EntreeManuelle
                                        && s.Entree <= maintenant.AddMinutes(-10)
                                        && s.Abonne is not { EstActif: false }).ToList();
        var departs = simules.Where(s => (maintenant - s.Entree).TotalHours > (AuNiveau1(s) ? 9 : 3.5)).ToList();
        if (simules.Count > 0 && Hasard.NextDouble() < 0.3)
            departs.Add(simules[Hasard.Next(simules.Count)]);

        foreach (bool niveau1 in new[] { false, true })
        {
            var groupe = simules.Where(s => AuNiveau1(s) == niveau1).ToList();
            int total = places.Count(p => niveaux[p.NiveauId].ReserveAbonnes == niveau1 && !p.HorsService);
            double taux = total == 0 ? 0 : (double)garees.Count(s => AuNiveau1(s) == niveau1) / total;
            double cible = niveau1 ? CibleAbonnes(maintenant) : CiblePublic(maintenant);
            if (taux > cible + 0.08 && groupe.Count > 0)
                departs.Add(groupe[Hasard.Next(groupe.Count)]);   // l'affluence baisse : quelqu'un s'en va
        }

        // L'abonné sort avec sa carte. Le visiteur paie à la caisse (4 % ont perdu leur ticket) : il sortira
        // dans quelques minutes, au tick où il atteint la barrière (étape 1).
        foreach (var s in departs.Distinct())
        {
            if (s.Abonne is not null)
            {
                PaiementService.Sortir(db, s, maintenant);
                garees.Remove(s);
            }
            else
                PaiementService.Encaisser(db, s, Moyens[Hasard.Next(Moyens.Length)], maintenant,
                                          ticketPerdu: Hasard.NextDouble() < 0.04);
        }

        // 2. Arrivées : d'abord les niveaux 2 et 3, puis le niveau 1
        foreach (bool niveau1 in new[] { false, true })
        {
            var zone = places.Where(p => niveaux[p.NiveauId].ReserveAbonnes == niveau1 && !p.HorsService).ToList();
            if (zone.Count == 0) continue;
            var idsZone = zone.Select(p => p.Id).ToHashSet();
            double taux = (double)garees.Count(s => idsZone.Contains(s.PlaceId)) / zone.Count;
            double cible = niveau1 ? CibleAbonnes(maintenant) : CiblePublic(maintenant);

            int arrivees = taux < cible - 0.25 ? 3 : taux < cible && Hasard.NextDouble() < 0.45 ? 1 : 0;
            for (int i = 0; i < arrivees; i++)
            {
                var dejaLa = garees.Select(s => s.Immatriculation).ToHashSet();
                var abonnesDisponibles = abonnes.Where(a => a.EstActif && !dejaLa.Contains(a.Immatriculation)).ToList();

                // Qui arrive ? Au niveau 1 : un abonné. Aux niveaux 2 et 3 : surtout des visiteurs (plaque
                // au hasard), parfois un abonné (il a accès à tous les niveaux). Une carte expirée n'ouvre
                // pas la barrière : seuls les abonnements valables entrent.
                Abonne? abonne = null;
                if (niveau1 || Hasard.NextDouble() < 0.12)
                {
                    if (abonnesDisponibles.Count == 0) { if (niveau1) break; }
                    else abonne = abonnesDisponibles[Hasard.Next(abonnesDisponibles.Count)];
                }

                string plaque = abonne?.Immatriculation ?? ImmatriculationAleatoire(Hasard);
                if (dejaLa.Contains(plaque) || abonnes.Any(a => a.Immatriculation == plaque && a != abonne))
                    continue;   // plaque déjà là (ou tirée au hasard sur celle d'un abonné) : personne n'entre
                bool pmr = abonne?.CartePmr ?? Hasard.NextDouble() < 0.04;
                bool moto = abonne is null && !pmr && Hasard.NextDouble() < 0.06;

                // Première place libre du bon type (pas de réservation : premier arrivé, premier servi)
                var occupees = garees.Select(s => s.PlaceId).ToHashSet();
                var libres = zone.Where(p => !occupees.Contains(p.Id))
                                 .Where(p => pmr ? p.Type is TypePlace.Handicape or TypePlace.Standard
                                           : moto ? p.Type == TypePlace.Moto
                                           : p.Type is TypePlace.Standard or TypePlace.Electrique)
                                 .OrderByDescending(p => pmr && p.Type == TypePlace.Handicape)
                                 .ToList();
                if (libres.Count == 0) continue;

                var place = pmr && libres[0].Type == TypePlace.Handicape ? libres[0] : libres[Hasard.Next(libres.Count)];
                var arrivee = new Stationnement
                {
                    PlaceId = place.Id,
                    AbonneId = abonne?.Id,
                    Abonne = abonne,
                    Immatriculation = plaque,
                    Entree = maintenant,
                    Statut = StatutStationnement.EnCours
                };
                db.Stationnements.Add(arrivee);
                garees.Add(arrivee);
            }
        }

        db.SaveChanges();
    }
}
