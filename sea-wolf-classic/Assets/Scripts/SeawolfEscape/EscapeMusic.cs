using UnityEngine;

/// <summary>
/// Musique de fond de Sea Wolf Escape (scène principale), en boucle : douce sur l'écran titre (attract mode), un peu
/// plus forte dès que la partie commence (travelling d'intro puis partie), puis fondu jusqu'au silence quand le
/// sous-marin est perdu ; elle s'arrête alors complètement. Une nouvelle partie recharge la scène : la musique repart
/// du début. Le clip est découpé sans silence final, il boucle sans trou si la partie dure plus longtemps que lui.
/// Les volumes sont relatifs au volume de la borne (AudioListener.volume, voir ArcadeSettings) et multipliés par son
/// réglage « Musique » (ArcadeSettings.MusicGain).
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class EscapeMusic : MonoBehaviour
{
    [SerializeField] private AudioSource source;

    // EscapeMusic.ogg est très fort (-8,5 LUFS) : volumes bas pour rester au niveau des autres musiques (-31 LUFS en partie)
    [Tooltip("Volume sur l'écran titre (5 dB sous la partie)")]
    [SerializeField, Range(0f, 1f)] private float menuVolume = 0.042f;

    [Tooltip("Volume pendant la partie : 0,075 place EscapeMusic.ogg (-8,5 LUFS) à -31 LUFS")]
    [SerializeField, Range(0f, 1f)] private float gameVolume = 0.075f;

    [Tooltip("Montée du volume au lancement (écran titre) et au début de la partie, en secondes")]
    [SerializeField] private float riseDuration = 1.5f;

    [Tooltip("Fondu de sortie quand le sous-marin est perdu, en secondes")]
    [SerializeField] private float deathFadeDuration = 2f;

    private EscapeGameFlow flow;
    private float target;
    private float rate;
    private bool stopping;
    // Niveau du fondu, avant le réglage « Musique » de la borne
    private float level;

    private void Reset() => source = GetComponent<AudioSource>();

    private void Awake()
    {
        if (source == null) source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.priority = 0;
        source.volume = 0f;
        level = 0f;
    }

    private void Start()
    {
        flow = EscapeGameFlow.Instance;
        if (flow != null) flow.StateChanged += OnStateChanged;
        OnStateChanged(flow != null ? flow.Current : EscapeGameFlow.State.Attract);
        if (!stopping) source.Play();
    }

    private void OnDestroy()
    {
        if (flow != null) flow.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged(EscapeGameFlow.State state)
    {
        switch (state)
        {
            case EscapeGameFlow.State.Attract:
                FadeTo(menuVolume, riseDuration);
                break;
            case EscapeGameFlow.State.GameOver:
                FadeTo(0f, deathFadeDuration);
                stopping = true;
                break;
            default: // travelling d'intro et partie
                FadeTo(gameVolume, riseDuration);
                break;
        }
    }

    private void FadeTo(float volume, float duration)
    {
        target = volume;
        rate = Mathf.Abs(volume - level) / Mathf.Max(0.01f, duration);
        stopping = false;
    }

    private void Update()
    {
        level = Mathf.MoveTowards(level, target, rate * Time.unscaledDeltaTime);
        source.volume = level * ArcadeSettings.MusicGain;
        if (stopping && source.isPlaying && level <= 0f) source.Stop();
    }
}
