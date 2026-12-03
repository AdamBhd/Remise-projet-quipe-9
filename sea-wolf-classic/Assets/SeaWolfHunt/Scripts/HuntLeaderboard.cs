using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Classement persistant de Sea Wolf Hunt : chaque score final (initiales + points) est enregistré dans un fichier JSON
/// du dossier de données persistantes (Application.persistentDataPath), conservé entre les sessions et les mises à jour.
/// Les scores sont triés du meilleur au moins bon ; à égalité, le plus ancien reste devant.
/// Le meilleur score est aussi recopié dans la clé PlayerPrefs lue par la carte du jeu dans le hub de la borne.
/// </summary>
public static class HuntLeaderboard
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

    private const string FileName = "sea_wolf_hunt_scores.json";
    private const int MaxStored = 100;
    private const string HubHighScoreKey = "SeaWolf.Hunt.HighScore"; // clé lue par GameEntry (highScoreKey)
    private const string LastInitialsKey = "SeaWolf.Hunt.LastInitials";

    private static List<Entry> entries;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => entries = null;

    private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

    /// <summary>Tous les scores enregistrés, du meilleur au moins bon.</summary>
    public static IReadOnlyList<Entry> Entries
    {
        get
        {
            Load();
            return entries;
        }
    }

    public static int BestScore => Entries.Count > 0 ? Entries[0].score : 0;

    /// <summary>Dernières initiales saisies (« AAA » au premier lancement), proposées pour la partie suivante.</summary>
    public static string LastInitials
    {
        get => Sanitize(PlayerPrefs.GetString(LastInitialsKey, "AAA"));
        private set => PlayerPrefs.SetString(LastInitialsKey, value);
    }

    /// <summary>Enregistre un score et renvoie son rang (0 = meilleur).</summary>
    public static int Add(string initials, int score)
    {
        Load();
        initials = Sanitize(initials);
        int rank = entries.FindIndex(e => e.score < score);
        if (rank < 0)
        {
            rank = entries.Count;
        }

        entries.Insert(rank, new Entry { initials = initials, score = score });
        if (entries.Count > MaxStored)
        {
            entries.RemoveRange(MaxStored, entries.Count - MaxStored);
        }

        LastInitials = initials;
        PlayerPrefs.SetInt(HubHighScoreKey, BestScore);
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
            if (upper >= 'A' && upper <= 'Z' && count < InitialsLength)
            {
                result[count++] = upper;
            }
        }

        while (count < InitialsLength)
        {
            result[count++] = 'A';
        }

        return new string(result);
    }

    private static void Load()
    {
        if (entries != null)
        {
            return;
        }

        entries = new List<Entry>();
        try
        {
            if (File.Exists(FilePath))
            {
                Data data = JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                if (data?.entries != null)
                {
                    entries.AddRange(data.entries);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"HuntLeaderboard : lecture impossible de {FilePath} ({e.Message}).");
        }

        // Alignement avec la clé du hub, y compris pour un ancien record sans classement
        int hub = PlayerPrefs.GetInt(HubHighScoreKey, 0);
        if (hub > BestScore)
        {
            entries.Insert(0, new Entry { initials = "---", score = hub });
        }
    }

    private static void Save()
    {
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(new Data { entries = entries }));
            if (File.Exists(FilePath))
            {
                File.Delete(FilePath);
            }

            File.Move(tmp, FilePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"HuntLeaderboard : écriture impossible de {FilePath} ({e.Message}).");
        }
    }
}
