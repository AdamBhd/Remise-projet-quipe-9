using UnityEngine.XR.Management;

/// <summary>
/// Indique si le jeu tourne avec un casque XR (Quest, Link) ou sans (build Mac / PC, éditeur sans casque).
/// </summary>
public static class XRPresence
{
    /// <summary>
    /// Vrai dès qu'un fournisseur XR s'est initialisé. Fiable dès le premier Awake du jeu, contrairement à
    /// XRSettings.isDeviceActive qui reste faux tant que la session OpenXR n'est pas prête (quelques images
    /// après le lancement) : avec ce dernier, le casque était pris pour une absence de casque au démarrage.
    /// </summary>
    public static bool IsXRLoaded
    {
        get
        {
            XRGeneralSettings settings = XRGeneralSettings.Instance;
            return settings != null && settings.Manager != null && settings.Manager.activeLoader != null;
        }
    }
}
