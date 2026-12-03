using UnityEditor;
using UnityEngine;
using UnityEngine.XR.OpenXR;

/// <summary>
/// Garde le Render Mode OpenXR en Multi Pass sur Android (Quest) et sur PC (Standalone). Si quelqu'un le repasse en
/// Single Pass Instanced et le pousse, le réglage est remis en Multi Pass à l'ouverture du projet
/// ou à la prochaine recompilation des scripts.
/// </summary>
[InitializeOnLoad]
public static class ForceMultiPass
{
    private static readonly BuildTargetGroup[] Targets = { BuildTargetGroup.Android, BuildTargetGroup.Standalone };

    static ForceMultiPass()
    {
        // Les réglages OpenXR ne sont pas forcément chargés pendant l'InitializeOnLoad.
        EditorApplication.delayCall += Apply;
    }

    private static void Apply()
    {
        bool changed = false;
        foreach (BuildTargetGroup target in Targets)
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(target);
            if (settings == null || settings.renderMode == OpenXRSettings.RenderMode.MultiPass)
                continue;

            settings.renderMode = OpenXRSettings.RenderMode.MultiPass;
            EditorUtility.SetDirty(settings);
            changed = true;
            Debug.Log($"[ForceMultiPass] Render Mode OpenXR {target} remis en Multi Pass.");
        }

        if (changed) AssetDatabase.SaveAssets();
    }
}
