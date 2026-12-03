using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Liste ordonnée des jeux de la borne (un emplacement par jeu).
/// Ajouter un jeu : créer un GameEntry (Create > Arcade > Game Entry), renseigner sa scène,
/// ajouter la scène aux Build Settings puis placer l'entrée dans cette liste.
/// </summary>
[CreateAssetMenu(fileName = "GameCatalog", menuName = "Arcade/Game Catalog")]
public class GameCatalog : ScriptableObject
{
    [Tooltip("Scène de la borne (hub en réalité mixte)")]
    public string hubSceneName = "Hub_Arcade";

    [Tooltip("Vue du périscope ouverte en entrant dans la borne : affiche le menu puis les jeux dans la lunette")]
    public string periscopeViewSceneName = "PeriscopeView";

    [Tooltip("Menu de sélection des jeux affiché dans le périscope")]
    public string menuSceneName = "Periscope_Menu";

    [Tooltip("Jeux dans l'ordre d'affichage du menu")]
    public List<GameEntry> games = new List<GameEntry>();

    public int Count => games.Count;

    public bool HasValidContextIds()
    {
        var ids = new HashSet<string>();
        var scenes = new HashSet<string>();
        foreach (var game in games) {
            if (game == null || !game.IsPlayable) continue;
            if (string.IsNullOrEmpty(game.gameId) || !SeaWolf.Voice.PlayerContextSnapshot.IsGameOrNull(game.gameId) ||
                !ids.Add(game.gameId) || !scenes.Add(game.sceneName)) return false;
        }
        return ids.Count > 0;
    }

    public GameEntry Get(int index)
    {
        return index >= 0 && index < games.Count ? games[index] : null;
    }

    public bool IsPlayable(int index)
    {
        GameEntry game = Get(index);
        return game != null && game.IsPlayable;
    }

    public int IndexOfScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return -1;
        return games.FindIndex(game => game != null && game.sceneName == sceneName);
    }
}
