using UnityEngine;

public class RemasteredAudio : MonoBehaviour
{
    public static RemasteredAudio Instance { get; private set; }

    [Header("Sons (Assets/Audio/seawolf_classic)")]
    [SerializeField] private AudioClip reloadClip;
    [SerializeField] private AudioClip torpedoClip;
    [SerializeField] private AudioClip shipHitClip;
    [SerializeField] private AudioClip mineHitClip;
    [SerializeField] private AudioClip enemyTorpedoClip;
    [SerializeField] private AudioClip timeBonusClip;
    [SerializeField] private AudioClip playerHitClip;

    [Header("Musique d'ambiance (Assets/Audio/remastered)")]
    [Tooltip("Jouée en boucle pendant la partie seulement, pas dans les écrans de début et de fin")]
    [SerializeField] private AudioClip musicClip;
    [Tooltip("RebornMusic.wav mesure -27 LUFS : 0,63 la place à -31 LUFS, comme les musiques d'Escape et de Hunt")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.63f;
    [Tooltip("Durée du fondu à l'entrée en partie et à sa fin (s)")]
    [SerializeField, Min(0.01f)] private float musicFade = 0.6f;

    [Header("Volumes")]
    [SerializeField, Range(0f, 1f)] private float reloadVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float torpedoVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float shipHitVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float mineHitVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float enemyTorpedoVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float timeBonusVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float playerHitVolume = 1f;

    private AudioSource reload;
    private AudioSource torpedo;
    private AudioSource shipHit;
    private AudioSource mineHit;
    private AudioSource enemyTorpedo;
    private AudioSource timeBonus;
    private AudioSource playerHit;
    private AudioSource music;
    private float musicLevel;

    private bool ammoArmed = false;
    private int ptBoatsOnScreen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;

        reload = CreateChannel(reloadClip, false);
        torpedo = CreateChannel(torpedoClip, false);
        shipHit = CreateChannel(shipHitClip, false);
        mineHit = CreateChannel(mineHitClip, false);
        enemyTorpedo = CreateChannel(enemyTorpedoClip, false);
        timeBonus = CreateChannel(timeBonusClip, false);
        playerHit = CreateChannel(playerHitClip, false);
        music = CreateChannel(musicClip, true);

        ApplyVolumes();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnValidate() => ApplyVolumes();

    // Musique : seulement en partie ; fondu à l'entrée, fondu puis arrêt à la sortie (elle repart du début à la partie suivante)
    private void Update()
    {
        if (music == null || music.clip == null) return;

        var game = GameManagerRemastered.Instance;
        bool inGame = game != null && game.isPlaying;
        float target = inGame ? 1f : 0f;
        musicLevel = Mathf.MoveTowards(musicLevel, target, Time.unscaledDeltaTime / musicFade);

        if (inGame && !music.isPlaying)
        {
            music.time = 0f;
            music.Play();
        }
        else if (!inGame && musicLevel <= 0f && music.isPlaying)
        {
            music.Stop();
        }
        // Réglage « Musique » de la borne appliqué à chaque image : un changement s'entend tout de suite
        music.volume = musicVolume * musicLevel * ArcadeSettings.MusicGain;
    }

    public void PlayTorpedo()
    {
        Restart(torpedo);
        ammoArmed = false;
        UpdateSonar();
    }

    public void OnTorpedoesReloaded()
    {
        ammoArmed = true;
        UpdateSonar();
    }

    public void PlayShipHit() => Restart(shipHit);

    public void PlayMineHit() => Restart(mineHit);

    public void PlayTimeBonus() => Restart(timeBonus);

    public void PlayPlayerHit() => Restart(playerHit);

    public void PlayEnemyTorpedo()
    {
        Restart(enemyTorpedo);
    }

    private void UpdateSonar()
    {
        bool audible = ammoArmed && ptBoatsOnScreen == 0;
        if (audible && reload.clip != null)
        {
            Restart(reload);
            ammoArmed = false;
        }
        else if (!audible && reload.isPlaying) reload.Stop();
    }

    private static void Restart(AudioSource channel)
    {
        if (channel.clip == null) return;
        channel.Stop();
        channel.Play();
    }

    private AudioSource CreateChannel(AudioClip clip, bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = loop;
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    private void ApplyVolumes()
    {
        if (reload == null) return;
        reload.volume = reloadVolume;
        torpedo.volume = torpedoVolume;
        shipHit.volume = shipHitVolume;
        mineHit.volume = mineHitVolume;
        enemyTorpedo.volume = enemyTorpedoVolume;
        timeBonus.volume = timeBonusVolume;
        if (playerHit != null) playerHit.volume = playerHitVolume;
    }
}