using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SmartParking.Data;
using SmartParking.Models;

namespace SmartParking.Services;

/// <summary>Erreur « métier » dont le message peut être affiché tel quel à l'utilisateur.</summary>
public class ParkingException : Exception
{
    public ParkingException(string message) : base(message) { }
}

/// <summary>Administrateur connecté (champ statique partagé par toute l'application).</summary>
public static class Session
{
    public static Admin? AdminConnecte { get; set; }
}

/// <summary>Connexion de l'administrateur et création d'un nouvel administrateur.</summary>
public static class AuthService
{
    /// <summary>Empreinte SHA-256 du mot de passe : on ne stocke jamais le mot de passe en clair.</summary>
    public static string Hacher(string motDePasse) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(motDePasse)));

    /// <summary>Renvoie l'administrateur si l'e-mail et le mot de passe sont corrects, sinon null.</summary>
    public static Admin? Connecter(string email, string motDePasse)
    {
        var mail = email.Trim().ToLowerInvariant();
        var hash = Hacher(motDePasse);
        using var db = new ParkingContext();
        return db.Admins.AsNoTracking().FirstOrDefault(a => a.Email == mail && a.MotDePasseHash == hash);
    }

    /// <summary>
    /// Crée un nouvel administrateur. Il faut l'autorisation d'un administrateur existant :
    /// son nom (ou son e-mail) et son mot de passe.
    /// </summary>
    public static Admin CreerAdministrateur(string identifiantAdmin, string motDePasseAdmin,
                                           string prenom, string nom, string email, string motDePasse, string confirmation)
    {
        using var db = new ParkingContext();
        var id = identifiantAdmin.Trim().ToLowerInvariant();
        var hashAdmin = Hacher(motDePasseAdmin);
        var autorisation = db.Admins.AsEnumerable().FirstOrDefault(a =>
            a.MotDePasseHash == hashAdmin &&
            (a.Email == id || a.Nom.ToLowerInvariant() == id || a.NomComplet.ToLowerInvariant() == id
             || $"{a.Nom} {a.Prenom}".ToLowerInvariant() == id));
        if (autorisation is null)
            throw new ParkingException("Autorisation refusée : nom d'administrateur ou mot de passe incorrect.");

        email = email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(prenom) || string.IsNullOrWhiteSpace(nom))
            throw new ParkingException("Le nom et le prénom du nouvel administrateur sont obligatoires.");
        if (!email.Contains('@') || !email.Contains('.'))
            throw new ParkingException("Adresse e-mail invalide.");
        if (motDePasse.Length < 6)
            throw new ParkingException("Le mot de passe doit contenir au moins 6 caractères.");
        if (motDePasse != confirmation)
            throw new ParkingException("Les deux mots de passe ne sont pas identiques.");
        if (db.Admins.Any(a => a.Email == email))
            throw new ParkingException("Un administrateur existe déjà avec cette adresse e-mail.");

        var admin = new Admin { Prenom = prenom.Trim(), Nom = nom.Trim(), Email = email, MotDePasseHash = Hacher(motDePasse) };
        db.Admins.Add(admin);
        db.SaveChanges();
        return admin;
    }
}
