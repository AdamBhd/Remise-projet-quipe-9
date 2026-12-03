using System.Collections;
using UnityEngine;

/// <summary>
/// Sons de Sea Wolf Hunt (Assets/SeaWolfHunt/Sounds) : torpille lancée, sous-marin détruit, missile ennemi
/// intercepté, poisson attrapé, et chaîne du harpon pendant son déploiement.
/// Placé dans la scène ; les sons ponctuels peuvent se superposer. Les sons venant d'un point du monde (alerte de
/// tir, explosions de sous-marin et de missile) sont spatialisés en 3D : panoramique gauche/droite selon la position
/// par rapport à la tête du joueur. Les autres sont joués en 2D. La chaîne a sa propre source (« chainsSource »)
/// pour pouvoir être coupée quand le harpon revient.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class HuntAudio : MonoBehaviour
{
    public static HuntAudio Instance { get; private set; }

    [SerializeField] private AudioClip torpedoLaunchClip;
    [SerializeField, Range(0f, 1f)] private float torpedoLaunchVolume = 1f;
    [SerializeField] private AudioClip submarineDestroyedClip;
    [SerializeField, Range(0f, 1f)] private float submarineDestroyedVolume = 1f;
    [Tooltip("Son joué quand un sous-marin ennemi tire un missile.")]
    [SerializeField] private AudioClip enemyFireClip;
    [SerializeField, Range(0f, 1f)] private float enemyFireVolume = 1f;
    [Tooltip("Durée maximale du son de tir ennemi, en secondes (fondu compris).")]
    [SerializeField, Min(0.1f)] private float enemyFireDuration = 3f;
    [Tooltip("Durée du fondu à la fin du son de tir ennemi, en secondes.")]
    [SerializeField, Min(0f)] private float enemyFireFadeOut = 1f;
    [SerializeField] private AudioClip missileInterceptedClip;
    [SerializeField, Range(0f, 1f)] private float missileInterceptedVolume = 1f;
    [SerializeField] private AudioClip fishCaughtClip;
    [SerializeField, Range(0f, 1f)] private float fishCaughtVolume = 1f;
    [Tooltip("Son joué quand le joueur est touché par un missile ennemi.")]
    [SerializeField] private AudioClip playerHitClip;
    [SerializeField, Range(0f, 1f)] private float playerHitVolume = 1f;
    [Tooltip("Source dédiée au son de chaîne du harpon (clip et volume réglés sur la source).")]
    [SerializeField] private AudioSource chainsSource;

    [Header("Musique de fond")]
    [Tooltip("Musique jouée en boucle pendant toute la scène (Feel The Heat).")]
    [SerializeField] private AudioClip musicClip;
    [Tooltip("Volume de la musique, relatif au volume de la borne (AudioListener.volume) ; les effets restent au premier plan. " +
             "Feel The Heat mesure -13,2 LUFS : 0,13 la place à -31 LUFS, comme les musiques de Reborn et d'Escape.")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.13f;

    [Header("Spatialisation")]
    [Tooltip("Distance en dessous de laquelle le son garde son volume maximal, en mètres.")]
    [SerializeField, Min(0.1f)] private float spatialMinDistance = 10f;
    [Tooltip("Distance au-delà de laquelle le son est inaudible, en mètres.")]
    [SerializeField, Min(1f)] private float spatialMaxDistance = 80f;

    private AudioSource source;
    private AudioSource musicSource;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        source = GetComponent<AudioSource>();
    }

    private void Start()
    {
        ArcadeSettings.Changed += ApplyMusicVolume;
        StartMusic();
    }

    // Volume de la scène multiplié par le réglage « Musique » de la borne (les effets n'en dépendent pas)
    private void ApplyMusicVolume()
    {
        if (musicSource != null)
        {
            musicSource.volume = musicVolume * ArcadeSettings.MusicGain;
        }
    }

    // Source dédiée (2D, en boucle) : la musique repart de zéro à chaque lancement de la scène et s'arrête avec elle.
    private void StartMusic()
    {
        if (musicClip == null)
        {
            return;
        }

        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
        }

        musicSource.clip = musicClip;
        ApplyMusicVolume();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.spatialBlend = 0f;
        musicSource.priority = 0;
        musicSource.outputAudioMixerGroup = source.outputAudioMixerGroup;
        musicSource.Play();
    }

    private void OnValidate() => ApplyMusicVolume();

    private void OnDestroy()
    {
        ArcadeSettings.Changed -= ApplyMusicVolume;
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void PlayTorpedoLaunch() => Play(torpedoLaunchClip, torpedoLaunchVolume);

    /// <summary>Tir d'un sous-marin ennemi : le clip est long, il est écourté avec un fondu.</summary>
    public void PlayEnemyFire(Vector3 position)
    {
        AudioSource shot = PlayAt(enemyFireClip, enemyFireVolume, position);
        if (shot != null && enemyFireClip.length > enemyFireDuration)
        {
            StartCoroutine(FadeOutAndDestroy(shot, enemyFireDuration, Mathf.Min(enemyFireFadeOut, enemyFireDuration)));
        }
    }

    private IEnumerator FadeOutAndDestroy(AudioSource s, float duration, float fade)
    {
        float volume = s.volume;
        yield return new WaitForSeconds(duration - fade);
        for (float t = 0f; t < fade && s != null; t += Time.deltaTime)
        {
            s.volume = volume * (1f - t / fade);
            yield return null;
        }

        if (s != null)
        {
            Destroy(s.gameObject);
        }
    }

    public void PlaySubmarineDestroyed(Vector3 position) => PlayAt(submarineDestroyedClip, submarineDestroyedVolume, position);

    public void PlayMissileIntercepted(Vector3 position) => PlayAt(missileInterceptedClip, missileInterceptedVolume, position);

    public void PlayFishCaught() => Play(fishCaughtClip, fishCaughtVolume);

    /// <summary>Joueur touché : son 2D, entendu au centre.</summary>
    public void PlayPlayerHit() => Play(playerHitClip, playerHitVolume);

    /// <summary>Lance le son de chaîne au début du tir du harpon.</summary>
    public void StartChains()
    {
        if (chainsSource != null && chainsSource.clip != null)
        {
            chainsSource.Stop();
            chainsSource.Play();
        }
    }

    /// <summary>Coupe le son de chaîne quand le harpon est revenu.</summary>
    public void StopChains()
    {
        if (chainsSource != null)
        {
            chainsSource.Stop();
        }
    }

    /// <summary>Joue un son émis depuis « position » (monde), spatialisé par rapport à l'AudioListener.</summary>
    public AudioSource PlayAt(AudioClip clip, float volume, Vector3 position)
    {
        if (clip == null)
        {
            return null;
        }

        GameObject go = new GameObject("Hunt 3D Sound");
        go.transform.position = position;
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.volume = volume;
        s.outputAudioMixerGroup = source.outputAudioMixerGroup;
        s.spatialBlend = 1f;
        s.spread = 0f; // source ponctuelle : le panoramique suit vraiment la direction
        s.dopplerLevel = 0f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = spatialMinDistance;
        s.maxDistance = spatialMaxDistance;
        s.Play();
        Destroy(go, clip.length + 0.1f);
        return s;
    }

    /// <summary>Alerte de tir d'un sous-marin, entendue depuis sa position.</summary>
    public void PlayAlertAt(AudioClip clip, float volume, Vector3 position) => PlayAt(clip, volume, position);

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null)
        {
            source.PlayOneShot(clip, volume);
        }
    }
}
