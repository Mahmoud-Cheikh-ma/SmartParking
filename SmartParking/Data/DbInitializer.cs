using System.IO;
using Microsoft.EntityFrameworkCore;
using SmartParking.Models;
using SmartParking.Services;
using SmartParking.Tarification;

namespace SmartParking.Data;

/// <summary>
/// Crée la base au premier lancement et la remplit avec le parking de démonstration du centre commercial :
/// 3 niveaux de 8 × 4 places (le niveau 1 est réservé aux abonnés), le compte administrateur,
/// 36 abonnés et 30 jours d'historique pour le tableau de bord.
/// </summary>
public static class DbInitializer
{
    /// <summary>
    /// Version de la structure de la base. Si le fichier existant a une autre version
    /// (ancienne version du projet), il est supprimé et recréé automatiquement.
    /// </summary>
    public const int VersionSchema = 7;

    public const string EmailAdmin = "admin@parking.ma";
    public const string MotDePasseAdmin = "admin123";

    /// <summary>Abonné de démonstration : abonnement expiré pendant qu'il est garé.</summary>
    private const int IndexAbonneExpireGare = 20;

    private static readonly string[] Prenoms =
    {
        "Salma", "Karim", "Omar", "Fatima", "Youssef", "Khadija", "Hamza", "Imane", "Mehdi", "Sara",
        "Anas", "Laila", "Rachid", "Hiba", "Adil", "Zineb", "Nadia", "Yassine", "Amine", "Ghita"
    };
    private static readonly string[] Noms =
    {
        "Bennani", "Tazi", "Alaoui", "Berrada", "Chraibi", "Fassi", "Benjelloun", "Tahiri", "Ouazzani", "Lahlou",
        "Kettani", "Sefrioui", "Bennis", "Lazrak", "Amrani", "Naciri", "Idrissi", "Mansouri", "Filali", "Skalli"
    };

    public static void Initialiser()
    {
        using (var ancienne = new ParkingContext())
        {
            if (File.Exists(ParkingContext.CheminBase) && LireVersion(ancienne) != VersionSchema)
                ancienne.Database.EnsureDeleted();
        }

        using var db = new ParkingContext();
        if (db.Database.EnsureCreated())
            EcrireVersion(db);
        if (db.Niveaux.Any()) return; // déjà rempli

        var rnd = new Random(42); // graine fixe → mêmes données à chaque réinitialisation
        var heure = DateTime.Now;
        var maintenant = new DateTime(heure.Year, heure.Month, heure.Day, heure.Hour, heure.Minute, 0);   // à la minute près

        // 1. Tarifs et réglages (frais de ticket perdu, prix de l'abonnement)
        foreach (var (type, prix) in Tarifs.PrixParDefaut)
            db.Tarifs.Add(new TarifConfig { Type = type, PrixHoraire = prix });
        db.Parametres.Add(new Parametres());

        // 2. Le compte administrateur
        db.Admins.Add(new Admin
        {
            Prenom = "Admin", Nom = "Parking", Email = EmailAdmin,
            MotDePasseHash = AuthService.Hacher(MotDePasseAdmin)
        });

        // 3. Trente-six abonnés : 1, 3 ou 12 mois à partir du paiement. Pour la démonstration :
        //    deux sont expirés, un expire dans deux jours, et celui de l'abonné n° 20 a expiré il y a
        //    1 h 40 alors que sa voiture est encore garée au niveau 1.
        var abonnes = new List<Abonne>();
        for (int i = 0; i < 36; i++)
        {
            int mois = i is 5 or 8 or 12 or IndexAbonneExpireGare ? 1 : i % 9 == 4 ? 12 : i % 5 == 1 ? 3 : 1;
            var debut = i switch
            {
                5 or 12 => maintenant.AddDays(-rnd.Next(40, 55)),          // expiré
                8 => maintenant.AddDays(2).AddMonths(-1),                   // expire dans 2 jours
                IndexAbonneExpireGare => maintenant.AddMinutes(-100).AddMonths(-1),
                _ => maintenant.AddDays(-rnd.Next(1, 27 * mois)).AddMinutes(-rnd.Next(0, 600))
            };
            abonnes.Add(new Abonne
            {
                Prenom = Prenoms[i % Prenoms.Length], Nom = Noms[(i * 7 + i / Prenoms.Length * 3) % Noms.Length],
                Immatriculation = i == 0 ? "24680-D-6" : SimulateurCapteurs.ImmatriculationAleatoire(rnd),
                AbonnementDebut = debut,
                AbonnementFin = debut.AddMonths(mois),
                CartePmr = i is 3 or 16 or 27,
                VersionCarte = i == 7 ? 2 : 1   // l'abonné n° 7 a déjà perdu une carte
            });
        }
        db.Abonnes.AddRange(abonnes);

        // 4. Trois niveaux de 8 × 4 places
        for (int n = 1; n <= 3; n++)
        {
            bool reserve = n == 1;
            var niveau = new Niveau
            {
                Nom = reserve ? "Niveau 1 · Abonnés" : $"Niveau {n}",
                Ordre = n,
                ReserveAbonnes = reserve
            };
            for (int r = 0; r < 4; r++)
                for (int i = 0; i < PlanParking.PlacesParRangee; i++)
                    niveau.Places.Add(new Place
                    {
                        Numero = PlanParking.Numero(n, r, i),
                        Type = PlanParking.TypePour(reserve, r, i),
                        X = PlanParking.X0 + i * PlanParking.PasX,
                        Y = PlanParking.YRangee(r),
                        Largeur = PlanParking.LargeurPlace,
                        Hauteur = PlanParking.HauteurPlace
                    });
            db.Niveaux.Add(niveau);
        }
        db.SaveChanges();

        // 5. Paiements des abonnés : la carte à l'inscription (ou le renouvellement), et une carte perdue
        for (int i = 0; i < abonnes.Count; i++)
        {
            var a = abonnes[i];
            int mois = Math.Max(1, (int)Math.Round((a.AbonnementFin - a.AbonnementDebut).TotalDays / 30.4));
            decimal prixMois = Parametres.PrixAbonnementParDefaut * (mois == 12 ? 10 : mois);
            bool nouveau = i % 4 == 0;   // inscrit pendant cette période : il a aussi payé la carte
            db.PaiementsAbonnement.Add(new PaiementAbonnement
            {
                AbonneId = a.Id, Date = a.AbonnementDebut,
                Motif = (nouveau ? "Carte + " : "") + AbonneService.LibelleDuree(mois), Mois = mois,
                Montant = prixMois + (nouveau ? Parametres.PrixCarteParDefaut : 0m),
                Moyen = (MoyenPaiement)rnd.Next(3), NumeroCarte = $"AB-{a.Id:D4}", ValableJusquau = a.AbonnementFin,
                Reference = $"ABO-{a.AbonnementDebut:yyyyMMdd-HHmmss}-{a.Id:D4}"
            });
            if (a.VersionCarte == 2)
                db.PaiementsAbonnement.Add(new PaiementAbonnement
                {
                    AbonneId = a.Id, Date = maintenant.AddDays(-3), Motif = $"Carte perdue (ancienne AB-{a.Id:D4} bloquée)",
                    Montant = Parametres.PrixCarteParDefaut, Moyen = MoyenPaiement.Especes,
                    NumeroCarte = a.NumeroCarte, ValableJusquau = a.AbonnementFin,
                    Reference = $"ABO-{maintenant.AddDays(-3):yyyyMMdd-HHmmss}-{a.Id:D4}"
                });
        }
        db.SaveChanges();

        // 6. Historique des 30 derniers jours (pour les statistiques)
        db.ChangeTracker.AutoDetectChangesEnabled = false; // insertion en masse plus rapide
        GenererHistorique(db, rnd, abonnes, maintenant);
        db.SaveChanges();
        db.ChangeTracker.AutoDetectChangesEnabled = true;

        StationnementService.MettreAJourStatuts(db);
    }

    /// <summary>Enregistre la version de la structure dans le fichier SQLite (PRAGMA user_version).</summary>
    private static void EcrireVersion(ParkingContext db)
    {
        var connexion = db.Database.GetDbConnection();
        connexion.Open();
        try
        {
            using var commande = connexion.CreateCommand();
            commande.CommandText = $"PRAGMA user_version = {VersionSchema};";
            commande.ExecuteNonQuery();
        }
        finally
        {
            connexion.Close();
        }
    }

    /// <summary>Lit la version de la structure enregistrée dans le fichier SQLite (PRAGMA user_version).</summary>
    private static long LireVersion(ParkingContext db)
    {
        var connexion = db.Database.GetDbConnection();
        connexion.Open();
        try
        {
            using var commande = connexion.CreateCommand();
            commande.CommandText = "PRAGMA user_version;";
            return Convert.ToInt64(commande.ExecuteScalar());
        }
        finally
        {
            connexion.Close();
        }
    }

    /// <summary>Affluence des visiteurs : arrivées par heure, plus de monde le week-end.</summary>
    private static double ArriveesVisiteurs(int heure, DayOfWeek jour)
    {
        double baseH = heure switch
        {
            9 => 5, 10 => 9, 11 => 12, 12 => 14, 13 => 12, 14 => 10, 15 => 10, 16 => 12,
            17 => 15, 18 => 17, 19 => 16, 20 => 12, 21 => 7, 22 => 2,
            _ => 0.3
        };
        return jour is DayOfWeek.Saturday or DayOfWeek.Sunday ? baseH * 1.4 : baseH;
    }

    private static void GenererHistorique(ParkingContext db, Random rnd, List<Abonne> abonnes, DateTime maintenant)
    {
        var places = db.Places.ToList();
        var niveaux = db.Niveaux.ToDictionary(n => n.Id);
        var tarifs = db.Tarifs.ToDictionary(t => t.Type, t => t.PrixHoraire);
        var occupeeJusqua = places.ToDictionary(p => p.Id, _ => DateTime.MinValue);
        var placesAbonnes = places.Where(p => niveaux[p.NiveauId].ReserveAbonnes).ToList();
        var placesPublic = places.Where(p => !niveaux[p.NiveauId].ReserveAbonnes).ToList();
        var moyens = new[] { MoyenPaiement.CarteBancaire, MoyenPaiement.Especes, MoyenPaiement.PaiementMobile };
        int compteur = 0;

        Place? Choisir(List<Place> liste, DateTime arrivee, Func<Place, bool> filtre)
        {
            var libres = liste.Where(p => occupeeJusqua[p.Id] <= arrivee && filtre(p)).ToList();
            return libres.Count == 0 ? null : libres[rnd.Next(libres.Count)];
        }

        // Chaque séjour terminé a été payé : le visiteur paie à la caisse, puis passe la barrière
        // quelques minutes plus tard (moins de 30 min) ; l'abonné sort avec sa carte.
        void Ajouter(Place place, Abonne? abonne, string plaque, DateTime arrivee, DateTime sortie)
        {
            occupeeJusqua[place.Id] = sortie;
            var paye = abonne is null ? sortie.AddMinutes(-rnd.Next(2, 21)) : sortie;
            decimal montant = abonne is null ? Tarifs.Pour(place.Type).CalculerPrix(paye - arrivee, tarifs[place.Type]) : 0m;
            // Environ 3 % des visiteurs ont perdu leur ticket : 50 DH de frais en plus
            decimal frais = abonne is null && rnd.NextDouble() < 0.03 ? Parametres.FraisTicketPerduParDefaut : 0m;
            db.Stationnements.Add(new Stationnement
            {
                PlaceId = place.Id, AbonneId = abonne?.Id, Immatriculation = plaque,
                Entree = arrivee, Sortie = sortie, Statut = StatutStationnement.Termine,
                Paiement = new Paiement
                {
                    Montant = montant + frais, FraisTicketPerdu = frais, Date = paye,
                    LimiteSortie = paye.AddMinutes(Parametres.DelaiSortieMinutes),
                    Moyen = abonne is null ? moyens[rnd.Next(moyens.Length)] : MoyenPaiement.Abonnement,
                    Reference = $"PAY-{paye:yyyyMMdd}-H{++compteur:D5}"
                }
            });
        }

        for (var jour = DateTime.Today.AddDays(-30); jour <= DateTime.Today; jour = jour.AddDays(1))
        {
            bool weekend = jour.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

            // Abonnés dont la carte était valable ce jour-là : surtout au niveau 1, parfois aux niveaux 2 et 3
            var valables = abonnes.Where(a => a.AbonnementDebut < jour.AddDays(1) && a.AbonnementFin > jour).ToList();
            foreach (var a in valables.OrderBy(_ => rnd.Next()).Take(weekend ? rnd.Next(6, 10) : rnd.Next(11, 16)))
            {
                var arrivee = jour.AddHours(rnd.Next(weekend ? 10 : 8, 19)).AddMinutes(rnd.Next(60));
                var sortie = arrivee + TimeSpan.FromMinutes(rnd.Next(60, 420));
                if (sortie >= maintenant.AddHours(-4)) continue;   // les heures récentes viennent du simulateur
                if (arrivee < a.AbonnementDebut || sortie > a.AbonnementFin) continue;   // carte non valable
                var zone = rnd.NextDouble() < 0.8 ? placesAbonnes : placesPublic;
                var place = Choisir(zone, arrivee, p => p.Type != TypePlace.Moto && (a.CartePmr || p.Type != TypePlace.Handicape));
                if (place is not null) Ajouter(place, a, a.Immatriculation, arrivee, sortie);
            }

            // Visiteurs (niveaux 2 et 3) : premier arrivé, premier servi
            for (int h = 0; h < 24; h++)
            {
                int nbArrivees = (int)Math.Round(ArriveesVisiteurs(h, jour.DayOfWeek) * (0.75 + rnd.NextDouble() * 0.5));
                for (int k = 0; k < nbArrivees; k++)
                {
                    var arrivee = jour.AddHours(h).AddMinutes(rnd.Next(60));
                    var sortie = arrivee + TimeSpan.FromMinutes(rnd.Next(20, 200));
                    if (sortie >= maintenant.AddHours(-4)) continue;

                    bool pmr = rnd.NextDouble() < 0.04;
                    bool moto = !pmr && rnd.NextDouble() < 0.05;
                    var place = Choisir(placesPublic, arrivee, p =>
                        pmr ? p.Type == TypePlace.Handicape
                        : moto ? p.Type == TypePlace.Moto
                        : p.Type is TypePlace.Standard or TypePlace.Electrique);
                    if (place is null) continue;

                    Ajouter(place, null, SimulateurCapteurs.ImmatriculationAleatoire(rnd), arrivee, sortie);
                }
            }
        }

        // Démonstration : l'abonné n° 20 est entré il y a 3 h 10 ; son abonnement a expiré il y a 1 h 40.
        // À la sortie il paie seulement ces 1 h 40, ou il renouvelle son abonnement (voir PaiementService).
        var demo = abonnes[IndexAbonneExpireGare];
        var entree = maintenant.AddMinutes(-190);
        if (Choisir(placesAbonnes, entree, p => p.Type == TypePlace.Standard) is { } placeDemo)
        {
            occupeeJusqua[placeDemo.Id] = DateTime.MaxValue;
            db.Stationnements.Add(new Stationnement
            {
                PlaceId = placeDemo.Id, AbonneId = demo.Id, Immatriculation = demo.Immatriculation,
                Entree = entree, Statut = StatutStationnement.EnCours
            });
        }
    }
}
