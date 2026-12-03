using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Permission « données spatiales » du Quest (com.oculus.permission.USE_SCENE), nécessaire à la Depth API
/// (occlusion) et au scan de la pièce (murs, meubles). Demandée une seule fois, partagée par tous les composants.
/// Hors Android (éditeur, PC), elle est considérée comme accordée.
/// </summary>
public static class ScenePermission
{
    private const string Name = "com.oculus.permission.USE_SCENE";

#if UNITY_ANDROID && !UNITY_EDITOR
    // Les callbacks de permission peuvent arriver hors du thread principal
    private static volatile bool granted;
    private static bool requested;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        granted = false;
        requested = false;
    }
#endif

    /// <summary>Vrai une fois la permission accordée. Peut être interrogé à chaque image.</summary>
    public static bool IsGranted
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!granted && Permission.HasUserAuthorizedPermission(Name)) granted = true;
            return granted;
#else
            return true;
#endif
        }
    }

    /// <summary>Demande la permission au joueur si elle n'est pas encore accordée (une seule fois par session).</summary>
    public static void Request()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (requested || IsGranted) return;
        requested = true;

        var callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += _ => granted = true;
        Permission.RequestUserPermission(Name, callbacks);
#endif
    }
}
