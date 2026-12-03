using UnityEngine;

/// <summary>
/// Effets de Sea Wolf Escape, dans la scène principale du jeu : mine détruite par une torpille, torpille qui explose
/// contre un obstacle indestructible, sous-marin détruit (fin de partie), coquillage ramassé, bidon d'huile ramassé
/// (power-up), décollage de rampe, amerrissage (gerbe d'eau), sous-marin emporté par une tornade (fusée), électrocuté
/// par une anguille (décharge).
/// Le « cling » des coquillages est doux et monte d'un demi-ton à chaque coquillage d'une même file, sur sa propre
/// source audio pour ne pas désaccorder les explosions.
/// Les prefabs sont interchangeables : par défaut une explosion sous-marine simple du projet,
/// à remplacer par celles du pack War FX une fois celui-ci importé.
/// </summary>
public class EscapeEffects : MonoBehaviour
{
    public enum Kind
    {
        ObstacleDestroyed,
        TorpedoImpact,
        SubmarineDestroyed,
        MineDestroyed,
        ShellCollected,
        BoostCollected,
        RampLaunch,
        Splash,
        TornadoCaught,
        Electrocuted
    }

    [SerializeField] private GameObject obstacleDestroyed;
    [SerializeField] private GameObject torpedoImpact;
    [SerializeField] private GameObject submarineDestroyed;
    [Tooltip("Petit éclat quand un coquillage est ramassé")]
    [SerializeField] private GameObject shellCollected;
    [Tooltip("Gerbe d'eau quand le sous-marin retombe après un saut de rampe")]
    [SerializeField] private GameObject splash;

    [Tooltip("Durée de vie des explosions, en secondes")]
    [SerializeField] private float lifetime = 4f;

    [Header("Sons")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip obstacleSound;
    [Tooltip("Torpille qui heurte un obstacle indestructible (blindage) : choc métallique au lieu d'une explosion")]
    [SerializeField] private AudioClip torpedoImpactSound;

    [Tooltip("Volume du choc métallique de la torpille sur un obstacle indestructible")]
    [SerializeField, Range(0f, 1f)] private float torpedoImpactVolume = 0.45f;
    [SerializeField] private AudioClip submarineSound;
    [SerializeField] private AudioClip shellSound;
    [Tooltip("Mise à feu de la fusée (bidon d'huile)")]
    [SerializeField] private AudioClip boostSound;
    [Tooltip("Décollage du haut de la rampe")]
    [SerializeField] private AudioClip rampSound;
    [Tooltip("Amerrissage après un saut")]
    [SerializeField] private AudioClip splashSound;
    [Tooltip("Sous-marin emporté par une tornade")]
    [SerializeField] private AudioClip tornadoSound;
    [Tooltip("Décharge de l'anguille (le sous-marin électrocuté explose ensuite sans son d'explosion)")]
    [SerializeField] private AudioClip shockSound;

    [Tooltip("Volume du son des coquillages (joué souvent : discret)")]
    [SerializeField, Range(0f, 1f)] private float shellVolume = 0.5f;

    [Tooltip("Hausse de hauteur du son par coquillage ramassé à la suite (1,0595 = un demi-ton)")]
    [SerializeField] private float shellPitchStep = 1.0595f;

    [SerializeField] private int shellPitchSteps = 6;

    [Tooltip("Délai au-delà duquel la série de coquillages repart du son de base, en secondes")]
    [SerializeField] private float shellComboWindow = 0.6f;

    private AudioSource shellSource;
    private float lastShellTime = -10f;
    private int shellCombo;

    private static EscapeEffects instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private void Awake()
    {
        instance = this;
        if (audioSource != null)
        {
            // Source dédiée aux coquillages : sa hauteur change d'un son à l'autre
            shellSource = gameObject.AddComponent<AudioSource>();
            shellSource.playOnAwake = false;
            shellSource.spatialBlend = audioSource.spatialBlend;
            shellSource.outputAudioMixerGroup = audioSource.outputAudioMixerGroup;
            shellSource.volume = audioSource.volume;
        }
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>
    /// Joue l'effet demandé à cette position (sans effet si aucun EscapeEffects dans la scène) ; « silent » : sans son.
    /// </summary>
    public static void Play(Kind kind, Vector3 position, bool silent = false)
    {
        if (instance == null) return;
        instance.Spawn(kind, position, silent);
    }

    private void Spawn(Kind kind, Vector3 position, bool silent)
    {
        // Une mine qui saute fait la même grosse explosion que le sous-marin détruit
        GameObject prefab;
        AudioClip clip;
        switch (kind)
        {
            case Kind.ObstacleDestroyed: prefab = obstacleDestroyed; clip = obstacleSound; break;
            case Kind.TorpedoImpact: prefab = torpedoImpact; clip = torpedoImpactSound != null ? torpedoImpactSound : obstacleSound; break;
            case Kind.ShellCollected: prefab = shellCollected; clip = null; break;
            case Kind.BoostCollected: prefab = shellCollected; clip = boostSound; break;
            case Kind.RampLaunch: prefab = null; clip = rampSound; break;
            case Kind.Splash: prefab = splash; clip = splashSound; break;
            case Kind.TornadoCaught: prefab = null; clip = tornadoSound; break;
            case Kind.Electrocuted: prefab = null; clip = shockSound; break;
            default: prefab = submarineDestroyed; clip = submarineSound; break;
        }
        if (prefab != null)
        {
            // Dans la scène principale (le décor et les obstacles y vivent), même si l'appel vient d'une autre scène
            GameObject effect = Instantiate(prefab, position, Quaternion.identity, transform);
            Destroy(effect, lifetime);
        }

        if (silent) return;
        if (kind == Kind.ShellCollected)
        {
            PlayShellSound();
            return;
        }
        if (audioSource == null || clip == null) return;
        float volume = kind == Kind.TorpedoImpact && clip == torpedoImpactSound ? torpedoImpactVolume : 1f;
        audioSource.PlayOneShot(clip, volume);
    }

    private void PlayShellSound()
    {
        if (shellSource == null || shellSound == null) return;
        shellCombo = Time.time - lastShellTime <= shellComboWindow ? Mathf.Min(shellCombo + 1, shellPitchSteps) : 0;
        lastShellTime = Time.time;
        shellSource.pitch = Mathf.Pow(shellPitchStep, shellCombo);
        shellSource.PlayOneShot(shellSound, shellVolume);
    }
}
