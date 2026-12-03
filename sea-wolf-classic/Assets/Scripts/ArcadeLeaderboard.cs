using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Classement persistant d'un jeu de la borne, sur le modèle de celui de Sea Wolf Hunt (HuntLeaderboard) : chaque score
/// final (initiales + points) est enregistré dans un fichier JSON du dossier de données persistantes
/// (Application.persistentDataPath), conservé entre les sessions et les mises à jour. Les scores sont triés du meilleur
/// au moins bon ; à égalité, le plus ancien reste devant. Le meilleur score est recopié dans la clé PlayerPrefs lue par
/// la carte du jeu dans le hub (GameEntry.highScoreKey) ; un ancien record sans classement y est repris sous « --- ».
/// </summary>
public class ArcadeLeaderboard
{
    [Serializable]
    public struct Entry
    {
        public string initials;
        public int score;
    }

    [Serializable]
    private class Data
    {
        public List<Entry> entries = new List<Entry>();
    }

    public const int InitialsLength = 3;
    public const int DisplayedCount = 10;
    private const int MaxStored = 100;

    private readonly string fileName;
    private readonly string hubHighScoreKey;
    private readonly string lastInitialsKey;
    private List<Entry> entries;

    /// <param name="fileName">Nom du fichier JSON du classement</param>
    /// <param name="hubHighScoreKey">Clé PlayerPrefs du record, lue par la carte du jeu dans le hub</param>
    /// <param name="lastInitialsKey">Clé PlayerPrefs des dernières initiales saisies</param>
    public ArcadeLeaderboard(string fileName, string hubHighScoreKey, string lastInitialsKey)
    {
        this.fileName = fileName;
        this.hubHighScoreKey = hubHighScoreKey;
        this.lastInitialsKey = lastInitialsKey;
    }

    private string FilePath => Path.Combine(Application.persistentDataPath, fileName);

    /// <summary>Tous les scores enregistrés, du meilleur au moins bon.</summary>
    public IReadOnlyList<Entry> Entries
    {
        get
        {
            Load();
            return entries;
        }
    }

    public int BestScore => Entries.Count > 0 ? Entries[0].score : 0;

    /// <summary>Dernières initiales saisies (« AAA » au premier lancement), proposées pour la partie suivante.</summary>
    public string LastInitials
    {
        get => Sanitize(PlayerPrefs.GetString(lastInitialsKey, "AAA"));
        private set => PlayerPrefs.SetString(lastInitialsKey, value);
    }

    /// <summary>Oublie le classement chargé : il sera relu du fichier (nouvelle session de jeu dans l'éditeur).</summary>
    public void Invalidate() => entries = null;

    /// <summary>Enregistre un score et renvoie son rang (0 = meilleur).</summary>
    public int Add(string initials, int score)
    {
        Load();
        initials = Sanitize(initials);
        int rank = entries.FindIndex(e => e.score < score);
        if (rank < 0) rank = entries.Count;

        entries.Insert(rank, new Entry { initials = initials, score = score });
        if (entries.Count > MaxStored) entries.RemoveRange(MaxStored, entries.Count - MaxStored);

        LastInitials = initials;
        PlayerPrefs.SetInt(hubHighScoreKey, BestScore);
        PlayerPrefs.Save();
        Save();
        return rank;
    }

    /// <summary>Met en majuscules, ne garde que A-Z et complète à trois lettres avec « A ».</summary>
    public static string Sanitize(string initials)
    {
        char[] result = new char[InitialsLength];
        int count = 0;
        foreach (char c in initials ?? string.Empty)
        {
            char upper = char.ToUpperInvariant(c);
            if (upper >= 'A' && upper <= 'Z' && count < InitialsLength) result[count++] = upper;
        }
        while (count < InitialsLength) result[count++] = 'A';
        return new string(result);
    }

    private void Load()
    {
        if (entries != null) return;

        entries = new List<Entry>();
        try
        {
            if (File.Exists(FilePath))
            {
                Data data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                if (data?.entries != null) entries.AddRange(data.entries);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"ArcadeLeaderboard : lecture impossible de {FilePath} ({e.Message}).");
        }

        // Alignement avec la clé du hub, y compris pour un ancien record sans classement
        int hub = PlayerPrefs.GetInt(hubHighScoreKey, 0);
        if (hub > BestScore) entries.Insert(0, new Entry { initials = "---", score = hub });
    }

    private void Save()
    {
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(new Data { entries = entries }));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"ArcadeLeaderboard : écriture impossible de {FilePath} ({e.Message}).");
        }
    }
}
