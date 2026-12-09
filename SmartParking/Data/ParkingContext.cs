using System.IO;
using Microsoft.EntityFrameworkCore;
using SmartParking.Models;

namespace SmartParking.Data;

/// <summary>
/// Accès à la base SQLite via Entity Framework Core.
/// Le fichier smartparking.db est créé dans %LocalAppData%\SmartParking.
/// On crée un nouveau contexte pour chaque opération : using var db = new ParkingContext();
/// </summary>
public class ParkingContext : DbContext
{
    public static string DossierDonnees =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SmartParking");

    /// <summary>Permet de changer le chemin (ex. pour les tests). Par défaut : %LocalAppData%\SmartParking\smartparking.db</summary>
    public static string CheminBase { get; set; } = Path.Combine(DossierDonnees, "smartparking.db");

    // Chaque DbSet correspond à une table
    public DbSet<Personne> Personnes => Set<Personne>();
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<Abonne> Abonnes => Set<Abonne>();
    public DbSet<Niveau> Niveaux => Set<Niveau>();
    public DbSet<Place> Places => Set<Place>();
    public DbSet<Stationnement> Stationnements => Set<Stationnement>();
    public DbSet<Paiement> Paiements => Set<Paiement>();
    public DbSet<PaiementAbonnement> PaiementsAbonnement => Set<PaiementAbonnement>();
    public DbSet<TarifConfig> Tarifs => Set<TarifConfig>();
    public DbSet<Parametres> Parametres => Set<Parametres>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(CheminBase)!);
        options.UseSqlite($"Data Source={CheminBase}");
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configuration)
    {
        // SQLite ne sait pas faire SUM / ORDER BY sur decimal → stocké en double
        configuration.Properties<decimal>().HaveConversion<double>();
        // Énumérations stockées en texte : plus lisible dans la base
        configuration.Properties<TypePlace>().HaveConversion<string>();
        configuration.Properties<StatutPlace>().HaveConversion<string>();
        configuration.Properties<StatutStationnement>().HaveConversion<string>();
        configuration.Properties<MoyenPaiement>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Héritage : Admin et Abonne dans la même table « Personnes », colonne « TypePersonne »
        b.Entity<Personne>()
            .HasDiscriminator<string>("TypePersonne")
            .HasValue<Admin>("Admin")
            .HasValue<Abonne>("Abonne");
        b.Entity<Admin>().HasIndex(a => a.Email).IsUnique();
        b.Entity<Abonne>().HasIndex(a => a.Immatriculation).IsUnique();

        b.Entity<Place>().HasIndex(p => p.Numero).IsUnique();
        b.Entity<TarifConfig>().HasKey(t => t.Type);

        b.Entity<Stationnement>()
            .HasOne(s => s.Abonne).WithMany(a => a.Stationnements)
            .HasForeignKey(s => s.AbonneId).IsRequired(false);

        b.Entity<Stationnement>()
            .HasOne(s => s.Paiement).WithOne(p => p.Stationnement)
            .HasForeignKey<Paiement>(p => p.StationnementId);

        b.Entity<PaiementAbonnement>()
            .HasOne(p => p.Abonne).WithMany(a => a.Paiements)
            .HasForeignKey(p => p.AbonneId);

        b.Entity<Stationnement>().HasIndex(s => new { s.PlaceId, s.Statut });
        b.Entity<Stationnement>().HasIndex(s => s.Immatriculation);
    }
}
