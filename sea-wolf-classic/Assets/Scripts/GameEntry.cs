using System;
using UnityEngine;

[CreateAssetMenu(fileName = "NewGameEntry", menuName = "Arcade/Game Entry")]
public class GameEntry : ScriptableObject
{
    /// <summary>Une ligne du schéma des contrôles : la commande et ce qu'elle fait.</summary>
    [Serializable]
    public struct ControlHint
    {
        [Tooltip("Commande, en majuscules (ex. GÂCHETTE, Y / MENU, TÊTE)")]
        public string input;

        [Tooltip("Effet dans le jeu (ex. Lancer une torpille)")]
        public string action;
    }

    public string gameTitle;
    [Tooltip("Stable protocol ID shared with PixelPilot; never derive it from a translated title.")]
    public string gameId;

    [Tooltip("Scène du jeu (doit être dans les Build Settings). Vide = emplacement réservé, affiché « bientôt ».")]
    public string sceneName;

    [Tooltip("Brève description des règles, affichée sur la fiche du jeu")]
    [TextArea] public string description;

    public Sprite gameThumbnail;

    [Tooltip("Schéma des contrôles affiché sur la fiche du jeu")]
    public ControlHint[] controls = Array.Empty<ControlHint>();

    [Tooltip("Clé PlayerPrefs où le jeu enregistre son record local (ex. SeaWolf.HighScore, voir GameScore). " +
             "Vide = pas de record affiché.")]
    public string highScoreKey;

    [Tooltip("Filtre coloré posé sur l'écran LCD dans la vue du périscope (blanc = aucun filtre)")]
    public Color screenFilter = Color.white;

    [Tooltip("Taille de l'écran LCD du périscope pour ce jeu, par rapport à la taille commune (1 = taille commune). " +
             "Ex. (1,35 ; 1,1) : écran plus large, dont on découvre les bords en tournant un peu la tête. La caméra du " +
             "jeu doit rendre une image de mêmes proportions.")]
    public Vector2 screenScale = Vector2.one;

    [Tooltip("Jeu en VR immersive (ex. Sea Wolf Hunt) : chargé seul, avec son propre XR Origin, au lieu d'être affiché " +
             "sur l'écran du périscope. Le retour au menu rouvre le périscope.")]
    public bool immersive;

    /// <summary>Un emplacement sans scène est un jeu à venir : il est affiché mais ne peut pas être lancé.</summary>
    public bool IsPlayable => !string.IsNullOrEmpty(sceneName);

    public bool HasHighScore => !string.IsNullOrEmpty(highScoreKey);

    /// <summary>Record local enregistré par le jeu sur cette borne (0 si aucune partie).</summary>
    public int HighScore => HasHighScore ? PlayerPrefs.GetInt(highScoreKey, 0) : 0;
}
