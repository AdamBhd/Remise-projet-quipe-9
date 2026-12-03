using UnityEditor;
using UnityEditor.XR.Management;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

/// <summary>
/// Tests au clavier dans l'éditeur : un Play Mode lancé directement depuis une scène de jeu du catalogue
/// (ex. Seawolf_Classic) ne démarre pas le casque XR. Le jeu s'affiche alors en plein écran dans la Game view
/// (voir FlatScreenFallback). Le hub et le menu du périscope démarrent toujours le casque.
/// Option activée par défaut, à décocher dans le menu Arcade pour tester un jeu directement au casque.
/// </summary>
[InitializeOnLoad]
public static class ArcadeKeyboardTestMode
{
    private const string MenuPath = "Arcade/Jeux : tester au clavier sans casque";
    private const string EnabledPrefKey = "Arcade.KeyboardTestMode";
    private const string RestoreXRKey = "Arcade.KeyboardTestMode.RestoreXR";

    static ArcadeKeyboardTestMode()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static bool Enabled
    {
        get => EditorPrefs.GetBool(EnabledPrefKey, true);
        set => EditorPrefs.SetBool(EnabledPrefKey, value);
    }

    [MenuItem(MenuPath)]
    private static void Toggle() => Enabled = !Enabled;

    [MenuItem(MenuPath, true)]
    private static bool ToggleValidate()
    {
        Menu.SetChecked(MenuPath, Enabled);
        return !EditorApplication.isPlayingOrWillChangePlaymode;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        XRGeneralSettings xrSettings = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (xrSettings == null) return;

        if (change == PlayModeStateChange.ExitingEditMode)
        {
            string sceneName = SceneManager.GetActiveScene().name;
            if (!Enabled || !xrSettings.InitManagerOnStart || !IsGameScene(sceneName)) return;

            // « Initialize XR on Startup » est coupé pour cette session de jeu uniquement, puis rétabli en sortie
            xrSettings.InitManagerOnStart = false;
            SessionState.SetBool(RestoreXRKey, true);
        }
        else if (change == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(RestoreXRKey, false))
        {
            xrSettings.InitManagerOnStart = true;
            SessionState.EraseBool(RestoreXRKey);
            // Garantit que la valeur enregistrée sur disque reste « activé »
            EditorUtility.SetDirty(xrSettings);
            AssetDatabase.SaveAssetIfDirty(xrSettings);
        }
    }

    // Scènes de jeu pas (encore) dans le catalogue, jouées à la souris/clavier sans rig XR
    private static readonly string[] ExtraGameScenes = { "Seawolf_Remastered" };

    private static bool IsGameScene(string sceneName)
    {
        if (System.Array.IndexOf(ExtraGameScenes, sceneName) >= 0) return true;
        foreach (string guid in AssetDatabase.FindAssets("t:GameCatalog"))
        {
            var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(AssetDatabase.GUIDToAssetPath(guid));
            if (catalog == null) continue;
            if (catalog.IndexOfScene(sceneName) >= 0) return true;

            // Scènes additives d'un jeu découpé en plusieurs scènes (ex. SeawolfEscape_Game pour SeawolfEscape)
            foreach (GameEntry game in catalog.games)
            {
                if (game != null && game.IsPlayable && sceneName.StartsWith(game.sceneName + "_")) return true;
            }
        }
        return false;
    }
}
