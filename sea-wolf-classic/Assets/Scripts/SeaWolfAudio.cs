using UnityEngine;

/// <summary>
/// Sons de Sea Wolf, déclenchés comme sur la borne d'origine (Midway, 1976) :
/// - sonar : « ping » en boucle dès le début de la partie ; il se coupe au tir d'une torpille ou à l'arrivée
///   du PT Boat, et ne reprend qu'une fois les torpilles rechargées ;
/// - torpille : au lancement ;
/// - explosions : navire touché, mine touchée ;
/// - plongée (dive) : bourdonnement oscillant tant que le PT Boat traverse l'écran.
/// Chaque son a son propre canal : un nouveau déclenchement relance le son, comme les circuits de la borne.
/// </summary>
public class SeaWolfAudio : MonoBehaviour
{
    public static SeaWolfAudio Instance { get; private set; }

    [Header("Sons (Assets/Audio/seawolf_classic)")]
    [SerializeField] private AudioClip sonarClip;
    [SerializeField] private AudioClip torpedoClip;
    [SerializeField] private AudioClip shipHitClip;
    [SerializeField] private AudioClip mineHitClip;
    [SerializeField] private AudioClip diveClip;
    [SerializeField] private AudioClip timeBonusClip;

    [Header("Volumes")]
    [SerializeField, Range(0f, 1f)] private float sonarVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float torpedoVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float shipHitVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float mineHitVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float diveVolume = 1f;

    private AudioSource sonar;
    private AudioSource torpedo;
    private AudioSource shipHit;
    private AudioSource mineHit;
    private AudioSource dive;
    private AudioSource timeBonus;

    private bool sonarArmed = true; // réarmé à chaque rechargement des torpilles
    private int ptBoatsOnScreen;

    // Le rechargement du domaine est désactivé en Play Mode : on repart d'une instance vide à chaque lancement
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    private void Awake()
    {
        Instance = this;

        sonar = CreateChannel(sonarClip, true);
        torpedo = CreateChannel(torpedoClip, false);
        shipHit = CreateChannel(shipHitClip, false);
        mineHit = CreateChannel(mineHitClip, false);
        dive = CreateChannel(diveClip, true);
        timeBonus = CreateChannel(timeBonusClip, false);
        ApplyVolumes();
    }

    // Le sonar « ping » dès le début de la partie
    private void Start() => UpdateSonar();

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Permet de régler les volumes pendant le Play Mode
    private void OnValidate() => ApplyVolumes();

    public void PlayTorpedo()
    {
        Restart(torpedo);
        sonarArmed = false;
        UpdateSonar();
    }

    public void OnTorpedoesReloaded()
    {
        sonarArmed = true;
        UpdateSonar();
    }

    public void PlayShipHit() => Restart(shipHit);

    public void PlayMineHit() => Restart(mineHit);

    public void PlayTimeBonus() => Restart(timeBonus);

    public void OnPTBoatEnter()
    {
        ptBoatsOnScreen++;
        sonarArmed = false;
        if (dive.clip != null && !dive.isPlaying) dive.Play();
        UpdateSonar();
    }

    public void OnPTBoatExit()
    {
        ptBoatsOnScreen = Mathf.Max(0, ptBoatsOnScreen - 1);
        if (ptBoatsOnScreen == 0) dive.Stop();
        UpdateSonar();
    }

    private void UpdateSonar()
    {
        bool audible = sonarArmed && ptBoatsOnScreen == 0;
        if (audible && sonar.clip != null && !sonar.isPlaying) sonar.Play();
        else if (!audible && sonar.isPlaying) sonar.Stop();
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
        source.spatialBlend = 0f; // son d'arcade, non spatialisé
        return source;
    }

    private void ApplyVolumes()
    {
        if (sonar == null) return;
        sonar.volume = sonarVolume;
        torpedo.volume = torpedoVolume;
        shipHit.volume = shipHitVolume;
        mineHit.volume = mineHitVolume;
        dive.volume = diveVolume;
        timeBonus.volume = diveVolume;
    }
}
