namespace SmartParking.Controls;

/// <summary>
/// Encodage d'un code-barres Code 128 (norme ISO/IEC 15417), sans bibliothèque externe.
/// Chaque symbole fait 11 modules : « 1 » = barre noire, « 0 » = espace blanc.
/// Les chiffres en nombre pair utilisent le jeu C (deux chiffres par symbole), le reste le jeu B.
/// </summary>
public static class Code128
{
    // Motifs des valeurs 0 à 105 (103 = début A, 104 = début B, 105 = début C)
    private static readonly string[] Motifs =
    {
        "11011001100", "11001101100", "11001100110", "10010011000", "10010001100", "10001001100", "10011001000", "10011000100",
        "10001100100", "11001001000", "11001000100", "11000100100", "10110011100", "10011011100", "10011001110", "10111001100",
        "10011101100", "10011100110", "11001110010", "11001011100", "11001001110", "11011100100", "11001110100", "11101101110",
        "11101001100", "11100101100", "11100100110", "11101100100", "11100110100", "11100110010", "11011011000", "11011000110",
        "11000110110", "10100011000", "10001011000", "10001000110", "10110001000", "10001101000", "10001100010", "11010001000",
        "11000101000", "11000100010", "10110111000", "10110001110", "10001101110", "10111011000", "10111000110", "10001110110",
        "11101110110", "11010001110", "11000101110", "11011101000", "11011100010", "11011101110", "11101011000", "11101000110",
        "11100010110", "11101101000", "11101100010", "11100011010", "11101111010", "11001000010", "11110001010", "10100110000",
        "10100001100", "10010110000", "10010000110", "10000101100", "10000100110", "10110010000", "10110000100", "10011010000",
        "10011000010", "10000110100", "10000110010", "11000010010", "11001010000", "11110111010", "11000010100", "10001111010",
        "10100111100", "10010111100", "10010011110", "10111100100", "10011110100", "10011110010", "11110100100", "11110010100",
        "11110010010", "11011011110", "11011110110", "11110110110", "10101111000", "10100011110", "10001011110", "10111101000",
        "10111100010", "11110101000", "11110100010", "10111011110", "10111101110", "11101011110", "11110101110", "11010000100",
        "11010010000", "11010011100",
    };

    private const string Fin = "1100011101011"; // symbole STOP + barre de terminaison
    private const int DebutB = 104, DebutC = 105;

    /// <summary>Suite des modules (« 1 » barre, « 0 » espace) du code-barres, sans les marges blanches.</summary>
    public static string Modules(string texte)
    {
        if (string.IsNullOrEmpty(texte)) throw new ArgumentException("Texte vide.", nameof(texte));

        var valeurs = new List<int>();
        bool jeuC = texte.Length % 2 == 0 && texte.All(char.IsAsciiDigit);
        if (jeuC)
        {
            valeurs.Add(DebutC);
            for (int i = 0; i < texte.Length; i += 2)
                valeurs.Add((texte[i] - '0') * 10 + (texte[i + 1] - '0'));
        }
        else
        {
            valeurs.Add(DebutB);
            foreach (char c in texte)
            {
                if (c < 32 || c > 126) throw new ArgumentException($"Caractère non pris en charge : {c}", nameof(texte));
                valeurs.Add(c - 32);
            }
        }

        // Clé de contrôle : (début + somme des valeurs × leur position) modulo 103
        int somme = valeurs[0];
        for (int i = 1; i < valeurs.Count; i++) somme += valeurs[i] * i;
        valeurs.Add(somme % 103);

        return string.Concat(valeurs.Select(v => Motifs[v])) + Fin;
    }
}
