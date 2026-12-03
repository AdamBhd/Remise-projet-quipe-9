using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Traduction des textes de la borne (français / anglais). La langue courante vient d'ArcadeSettings
/// (persistée dans les PlayerPrefs, français par défaut).
/// - Loc.T(fr, en) : choix direct pour les textes construits en code.
/// - Loc.Tr(texte) : traduit un texte connu de la table, quelle que soit sa langue d'origine ; inconnu = inchangé.
/// - LocSceneTranslator : à chaque chargement de scène et à chaque changement de langue, traduit les textes TMP
///   de la scène dont le contenu figure dans la table (textes statiques des scènes et des prefabs, fiches des jeux).
/// Pour ajouter un texte : une ligne dans Entries (français, anglais).
/// </summary>
public static class Loc
{
    public static bool English => ArcadeSettings.CurrentLanguage == ArcadeSettings.Language.English;

    public static string T(string french, string english) => English ? english : french;

    /// <summary>Traduit un texte de la table vers la langue courante (les nombres et textes inconnus restent tels quels).</summary>
    public static string Tr(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        EnsureTable();
        return table.TryGetValue(Normalize(text), out var pair) ? (English ? pair.en : pair.fr) : text;
    }

    private static Dictionary<string, (string fr, string en)> table;

    // Les espaces insécables et les suites d'espaces ne doivent pas empêcher la correspondance
    private static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        bool space = false;
        foreach (char c in text.Trim())
        {
            if (char.IsWhiteSpace(c) || c == ' ')
            {
                if (!space) builder.Append(' ');
                space = true;
            }
            else
            {
                builder.Append(c);
                space = false;
            }
        }
        return builder.ToString();
    }

    private static void EnsureTable()
    {
        if (table != null) return;
        table = new Dictionary<string, (string, string)>();
        for (int i = 0; i + 1 < Entries.Length; i += 2)
        {
            string fr = Entries[i], en = Entries[i + 1];
            if (Normalize(fr) == Normalize(en)) continue;
            table[Normalize(fr)] = (fr, en);
            table[Normalize(en)] = (fr, en);
        }
    }

    // Paires (français, anglais).
    private static readonly string[] Entries =
    {
        // --- Sea Wolf Classic ---
        // La police ARCADECLASSIC n'a aucun caractère accentué : pas d'accents dans ces textes.
        "PRET", "READY",
        "RECHARGE", "RELOAD",
        "TEMPS", "TIME",
        "TEMPS BONUS", "EXTENDED TIME",
        "SCORE", "SCORE",
        "RECORD", "HIGH SCORE",
        "VOTRE SCORE", "YOUR SCORE",
        "FIN DE PARTIE", "GAME OVER",
        "APPUYEZ SUR UN BOUTON", "Press button",

        // --- Hub ---
        "Ou appuyez sur A", "Or press A",
        "APPROCHEZ-VOUS DU PÉRISCOPE", "STEP UP TO THE PERISCOPE",
        "Choisissez votre expérience", "Choose your experience",
        "RÉALITÉ MIXTE", "MIXED REALITY",
        "La borne apparaît dans votre pièce.\nVisez un endroit dégagé avec la manette droite et posez-la avec A, puis marchez jusqu'à elle.",
            "The cabinet appears in your room.\nAim at a clear spot with the right controller and place it with A, then walk up to it.",
        "RÉALITÉ VIRTUELLE", "VIRTUAL REALITY",
        "La borne vous attend dans une salle d'arcade.\nDéplacez-vous avec le joystick gauche.",
            "The cabinet is waiting for you in an arcade room.\nMove around with the left joystick.",
        "Joystick gauche / droite : choisir     A : valider", "Left / right joystick: choose     A: confirm",

        // --- Menu du périscope ---
        "SÉLECTION DU JEU", "GAME SELECT",
        "PARAMÈTRES", "SETTINGS",
        "Paramètres", "Settings",
        "RÉGLAGES DE LA BORNE", "CABINET SETTINGS",
        "VOLUME DE LA BORNE", "CABINET VOLUME",
        "LANGUE", "LANGUAGE",
        "RETOUR AU MENU", "BACK TO MENU",
        "▲ ▼  CHOISIR   ·   ◄ ►  RÉGLER   ·   GÂCHETTE / A  VALIDER   ·   B  RETOUR",
            "▲ ▼  SELECT   ·   ◄ ►  ADJUST   ·   TRIGGER / A  CONFIRM   ·   B  BACK",
        "◄ ►  CHOISIR   ·   GÂCHETTE / A  VALIDER   ·   B  RETOUR",
            "◄ ►  SELECT   ·   TRIGGER / A  CONFIRM   ·   B  BACK",
        "RÈGLES", "RULES",
        "Règles", "Rules",
        "CONTRÔLES", "CONTROLS",
        "RECORD LOCAL", "LOCAL RECORD",
        "BIENTÔT DISPONIBLE", "COMING SOON",
        "GÂCHETTE OU A : JOUER", "TRIGGER OR A: PLAY",
        "GÂCHETTE OU A : OUVRIR", "TRIGGER OR A: OPEN",
        "GÂCHETTE OU A : MODIFIER", "TRIGGER OR A: EDIT",

        // --- Fiches des jeux (catalogue) ---
        "Coulez un maximum de navires dans le temps imparti en évitant les mines. Votre chargeur de quatre torpilles se recharge automatiquement. Chaque type de bateau rapporte un nombre de points différent.",
            "Sink as many ships as you can in the time allowed while avoiding the mines. Your magazine of four torpedoes reloads automatically. Each type of ship is worth a different number of points.",
        "Chassez des poissons au harpon et repoussez les sous-marins ennemis. Votre sonar vous guide dans un univers à 360°. Les poissons rares rapportent plus de points.",
            "Hunt fish with your harpoon and fend off enemy submarines. Your sonar guides you through a 360° world. Rare fish are worth more points.",
        "Échappez au monstre marin le plus longtemps possible en filant à la surface. Plongez pour passer sous les bateaux et les tornades, torpillez les mines et sautez sur les rampes, en évitant les obstacles du fond et les anguilles électriques. Ramassez coquillages et bidons d'huile, mais la vitesse augmente progressivement.",
            "Escape the sea monster for as long as possible by racing along the surface. Dive to pass under boats and tornadoes, torpedo the mines and jump off the ramps, while avoiding the obstacles on the bottom and the electric eels. Collect shells and oil cans, but the speed keeps increasing.",
        "Coulez un maximum de navires, du jour à la nuit, dans un Sea Wolf en 3D. Détruisez les torpilles ennemies avant qu'elles vous atteignent. Les tirs réussis à la suite multiplient les points, et un bon score vous offre du temps supplémentaire.",
            "Sink as many ships as you can, from day to night, in a 3D Sea Wolf. Destroy the enemy torpedoes before they reach you. Consecutive hits multiply your points, and a high score earns you extra time.",
        "TÊTE", "HEAD",
        "Viser : tourner la tête", "Aim: turn your head",
        "GÂCHETTES", "TRIGGERS",
        "GÂCHETTE", "TRIGGER",
        "Lancer une torpille", "Fire a torpedo",
        "MANETTE DROITE", "RIGHT CONTROLLER",
        "Viser au harpon", "Aim the harpoon",
        "GÂCHETTE DROITE", "RIGHT TRIGGER",
        "Tirer au harpon", "Fire the harpoon",
        "MANETTE GAUCHE", "LEFT CONTROLLER",
        "Viser les torpilles", "Aim the torpedoes",
        "GÂCHETTE GAUCHE", "LEFT TRIGGER",
        "Tirer une torpille", "Fire a torpedo",
        "Se déplacer à gauche / droite", "Move left / right",
        "Remonter / plonger", "Surface / dive",
        "Se déplacer", "Move",
        "Maintenir pour plonger", "Hold to dive",
        "Choisi le mode de jeu", "Choose the game mode",

        // --- Agent vocal (menu) ---
        "<color=#FFFFFF>GRIP DROIT</color> : PARLER", "<color=#FFFFFF>RIGHT GRIP</color>: TALK",
        "MICRO ACTIF", "MIC ON",
        "MICRO COUPÉ", "MIC MUTED",
        "AUTORISER LE MICRO", "ALLOW MICROPHONE",
        "MICRO INDISPONIBLE", "MIC UNAVAILABLE",
        "CONNECTÉ", "CONNECTED",
        "PRÉPARATION…", "STARTING…",
        "RECONNEXION…", "RECONNECTING…",
        "CONNEXION…", "CONNECTING…",
        "ADRESSE À CONFIGURER", "SET ADDRESS",
        "NON CONFIGURÉ", "NOT CONFIGURED",
        "DÉCONNECTÉ", "DISCONNECTED",
        "Adresse LAN : utiliser uniquement un hôte, sans URL, port ou chemin.", "LAN address: use a host only, with no URL, port or path.",
        "Mode LAN : localhost et les adresses d'écoute génériques ne désignent pas le laptop.", "LAN mode: localhost and wildcard addresses do not identify the laptop.",
        "Adresse LAN invalide : utiliser un hôte sans port.", "Invalid LAN address: use a host without a port.",
        "Mode LAN : utiliser l'adresse privée ou le nom local du laptop, pas localhost.", "LAN mode: use the laptop's private address or local name, not localhost.",
        "Le service vocal n'est pas encore prêt.", "The voice service is not ready yet.",
        "Saisir une IPv4 complète, par exemple 192.168.1.50.", "Enter a complete IPv4 address, for example 192.168.1.50.",

        // --- Sea Wolf Escape ---
        "Y / MENU : RETOUR AU MENU", "Y / MENU: BACK TO MENU",
        "<mspace=0.6em>APPUYEZ SUR UNE TOUCHE</mspace>", "<mspace=0.6em>PRESS ANY KEY</mspace>",
        "<mspace=0.6em>APPUYEZ SUR UNE TOUCHE POUR REJOUER</mspace>", "<mspace=0.6em>PRESS ANY KEY TO PLAY AGAIN</mspace>",
        "<mspace=0.6em>APPUYEZ SUR UNE TOUCHE POUR COMMENCER</mspace>", "<mspace=0.6em>PRESS ANY KEY TO START</mspace>",
        "APPUYEZ SUR UNE TOUCHE POUR REJOUER", "PRESS ANY KEY TO PLAY AGAIN",
        "<mspace=0.6em>COMMENT JOUER</mspace>", "<mspace=0.6em>HOW TO PLAY</mspace>",
        "<mspace=0.55em>{0} COQUILLAGES  ·  {1} OBSTACLES DÉTRUITS</mspace>", "<mspace=0.55em>{0} SHELLS  ·  {1} OBSTACLES DESTROYED</mspace>",
        "<mspace=0.55em>NOUVEAU RECORD !  {0}</mspace>", "<mspace=0.55em>NEW RECORD!  {0}</mspace>",
        "0 COQUILLAGES", "0 SHELLS",
        "◄ ►  SE DÉPLACER     MAINTENIR GÂCHETTE GAUCHE  PLONGER     GÂCHETTE DROITE  TORPILLE",
            "◄ ►  MOVE     HOLD LEFT TRIGGER  DIVE     RIGHT TRIGGER  TORPEDO",

        // --- Sea Wolf Reborn ---
        "Score final :", "Final Score:",
        "A : MODE INFINI", "A: ENDLESS MODE",
        "GACHETTE : REJOUER", "TRIGGER: PLAY AGAIN",
        "+30s TEMPS BONUS !", "+30s BONUS TIME!",
        "x4 MAX !", "x4 MAX!",

        // --- Sea Wolf Hunt ---
        "CHASSE EN EAUX PROFONDES", "DEEP-SEA HUNT",
        "APPUYEZ SUR UNE GÂCHETTE POUR PLONGER", "PRESS A TRIGGER TO DIVE",
        "ENTREZ VOS INITIALES", "ENTER YOUR INITIALS",
        "GÂCHETTE POUR VALIDER", "TRIGGER TO CONFIRM",
        "JOYSTICK : LETTRE ET POSITION", "JOYSTICK: LETTER AND POSITION",
        "JOUEZ DEBOUT, DANS UN ESPACE DÉGAGÉ", "PLAY STANDING UP, IN A CLEAR SPACE",
        "MISSION TERMINÉE", "MISSION COMPLETE",
        "GÂCHETTE POUR REJOUER", "TRIGGER TO PLAY AGAIN",
        "SCORE FINAL", "FINAL SCORE",
        "TEMPS", "TIME",
        "NOUVEAU RECORD !", "NEW RECORD!",
        "MEILLEUR SCORE", "BEST SCORE",
        "POISSONS", "FISH",
        "SOUS-MARINS", "SUBMARINES",
        "SEA WOLF HUNT\n<size=60%>Appuyez sur une gâchette pour commencer</size>", "SEA WOLF HUNT\n<size=60%>Press a trigger to start</size>",
        "<size=28><color=#FFFFFF>MAIN GAUCHE</color></size>\n<size=50>TORPILLE</size>\n<size=28>Sous-marin 100 · Missile 50</size>",
            "<size=28><color=#FFFFFF>LEFT HAND</color></size>\n<size=50>TORPEDO</size>\n<size=28>Submarine 100 · Missile 50</size>",
        "<size=28><color=#FFFFFF>MAIN DROITE</color></size>\n<size=50>HARPON</size>\n<size=26>Commun 100 · <color=#FF8A2A>Rare 500</color></size>\n<size=26><color=#FFD84A>Légendaire 2000</color></size>",
            "<size=28><color=#FFFFFF>RIGHT HAND</color></size>\n<size=50>HARPOON</size>\n<size=26>Common 100 · <color=#FF8A2A>Rare 500</color></size>\n<size=26><color=#FFD84A>Legendary 2000</color></size>",
    };

    internal static void ApplyToScene()
    {
        foreach (TMP_Text text in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string current = text.text;
            if (string.IsNullOrEmpty(current)) continue;
            string translated = Tr(current);
            if (translated != current) text.text = translated;
        }
    }
}

/// <summary>Applique la langue aux textes de chaque scène chargée, puis à chaque changement de langue.</summary>
internal sealed class LocSceneTranslator : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        var host = new GameObject("LocSceneTranslator") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(host);
        host.AddComponent<LocSceneTranslator>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        ArcadeSettings.Changed += OnChanged;
        Loc.ApplyToScene();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ArcadeSettings.Changed -= OnChanged;
    }

    private void OnChanged() => Loc.ApplyToScene();

    // Une seconde passe après le premier Update rattrape les textes écrits dans Start() par les scripts de la scène
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Loc.ApplyToScene();
        StartCoroutine(ApplyNextFrame());
    }

    private IEnumerator ApplyNextFrame()
    {
        yield return null;
        Loc.ApplyToScene();
    }
}
