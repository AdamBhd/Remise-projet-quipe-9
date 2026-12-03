using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Construit dans la scène ouverte la hiérarchie des écrans de départ, de saisie des initiales et de fin
/// (HuntMenuScreen) au lieu de la générer au lancement. Les sprites sont enregistrés dans Assets/SeaWolfHunt/UI.
/// Relancer le menu remplace l'écran existant.
/// </summary>
public static class HuntMenuScreenBuilder
{
    private const string SpriteFolder = "Assets/SeaWolfHunt/UI";

    [MenuItem("Sea Wolf/Hunt/Créer l'écran de départ et de fin dans la scène")]
    public static void Build()
    {
        HuntGameManager manager = Object.FindAnyObjectByType<HuntGameManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogError("[HuntMenuScreen] Aucun HuntGameManager dans la scène ouverte.");
            return;
        }

        SerializedObject so = new SerializedObject(manager);
        SerializedProperty menuProp = so.FindProperty("menuScreen");
        TMP_Text startText = so.FindProperty("startText").objectReferenceValue as TMP_Text;
        HuntMenuScreen existing = menuProp.objectReferenceValue as HuntMenuScreen;
        Transform anchor = existing != null ? existing.transform : startText != null ? startText.transform : null;
        if (anchor == null)
        {
            Debug.LogError("[HuntMenuScreen] « Start Text » n'est pas assigné sur HuntGameManager : emplacement inconnu.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(SpriteFolder))
        {
            AssetDatabase.CreateFolder("Assets/SeaWolfHunt", "UI");
        }

        HuntMenuScreen menu = HuntMenuScreen.BuildInEditor(anchor, startText != null ? startText.font : null, SpriteFolder);
        Undo.RegisterCreatedObjectUndo(menu.gameObject, "Créer l'écran de départ et de fin");
        if (existing != null)
        {
            menu.transform.SetSiblingIndex(existing.transform.GetSiblingIndex());
            Undo.DestroyObjectImmediate(existing.gameObject);
        }

        menuProp.objectReferenceValue = menu;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        Selection.activeGameObject = menu.gameObject;
        Debug.Log("[HuntMenuScreen] Écrans créés dans la scène (enregistrer la scène pour les conserver).", menu);
    }
}
