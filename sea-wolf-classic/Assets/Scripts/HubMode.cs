/// <summary>
/// Mode du hub choisi au lancement du jeu, conservé pendant toute la session (retour du périscope compris)
/// et redemandé au lancement suivant.
/// - Réalité mixte : la borne est posée dans la pièce réelle, le joueur s'en approche en marchant.
/// - Réalité virtuelle : la borne est dans une salle d'arcade, le joueur s'y déplace au joystick.
/// </summary>
public static class HubMode
{
    public enum Kind
    {
        None,
        MixedReality,
        VirtualReality
    }

    public static Kind Current { get; set; } = Kind.None;

    // Le rechargement du domaine est désactivé en Play Mode : le choix est redemandé à chaque lancement
    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Current = Kind.None;
}
