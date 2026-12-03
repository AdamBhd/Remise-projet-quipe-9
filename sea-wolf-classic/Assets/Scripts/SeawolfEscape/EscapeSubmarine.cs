using System.Collections;
using UnityEngine;

/// <summary>
/// Sous-marin du joueur. Il reste à z = 0 (c'est le décor qui défile vers lui). De gauche à droite, il se déplace
/// librement entre les parois du canyon, en suivant le cap donné par le joueur (joystick, voir EscapePlayerInput).
/// Il navigue à la surface, porté par les vagues ; tant que le joueur maintient la gâchette de plongée (SetDiveHeld),
/// il descend au niveau inférieur et y reste, puis remonte dès qu'elle est relâchée. Descente et remontée suivent une
/// trajectoire fixe dans l'eau (distances en mètres) : plus le sous-marin va vite, plus elles sont brèves.
/// Le chenal se resserre en profondeur, comme les parois rocheuses, bombées sous l'eau : en plongée près d'une paroi,
/// le sous-marin glisse en douceur vers le centre. Les déplacements sont animés (roulis, tangage) sur le modèle,
/// enfant « Visual ».
/// Bonus et accidents (Mode) :
/// - Fusée (bidon d'huile, StartRocket) : il file tout droit à toute vitesse, entouré de feu, et pulvérise tout ce
///   qu'il touche ; le joueur reprend la main sur les derniers mètres, pendant lesquels il reste invincible et clignote ;
/// - Vol (rampe, TryLaunchFromRamp) : il glisse sur le tablier de la rampe en épousant sa pente, décolle dans l'axe du
///   tremplin, survole une longue portion du parcours puis retombe dans une gerbe d'eau, invincible et clignotant un
///   court instant ;
/// - Emporté (tornade) : il tournoie en s'élevant hors de l'écran ; la partie est perdue ;
/// - Électrocuté (anguille) : il tremble et clignote dans les arcs électriques, puis explose ; la partie est perdue.
/// Il porte un collider en trigger et un Rigidbody cinématique : tout autre obstacle touché met fin à la partie.
/// Une seconde boîte, la sonde de rampe (enfant, calque « EscapeRamp »), plus longue que cette hitbox, ne détecte que
/// les rampes : le saut commence dès que le nez touche le bas de la rampe.
/// </summary>
public class EscapeSubmarine : MonoBehaviour
{
    public enum DepthLevel
    {
        Surface = 0,
        Dive = 1
    }

    public enum Mode
    {
        Normal,
        Rocket,
        Flight,
        Captured,
        Shocked
    }

    [Header("Déplacement latéral")]
    [Tooltip("Écart maximal du centre du sous-marin de part et d'autre de l'axe du canyon à la surface, en mètres : " +
             "la coque (1,1 m de demi-largeur) arrive alors au ras des rochers")]
    [SerializeField] private float lateralLimit = 6.6f;

    [Tooltip("Même écart au fond du plongeon, où les rochers avancent davantage dans le chenal")]
    [SerializeField] private float diveLateralLimit = 5f;

    [Tooltip("Vitesse latérale maximale, en m/s")]
    [SerializeField] private float lateralSpeed = 10f;

    [Tooltip("Temps de lissage du déplacement latéral, en secondes : le sous-marin accélère et freine en douceur")]
    [SerializeField] private float lateralSmoothTime = 0.25f;

    [Header("Niveaux")]
    [Tooltip("Hauteur du sous-marin à la surface (coque à moitié émergée, eau à +0,5 m) puis au fond du plongeon")]
    [SerializeField] private float[] levelHeights = { 0.15f, -3.9f };

    [Header("Plongée maintenue (distances parcourues dans l'eau, en mètres)")]
    [Tooltip("Descente de la surface au niveau inférieur")]
    [SerializeField] private float diveDescent = 10f;

    [Tooltip("Remontée jusqu'à la surface, une fois la gâchette relâchée")]
    [SerializeField] private float diveAscent = 12f;

    [Tooltip("Durée minimale d'une descente ou d'une remontée complète, en secondes : à grande vitesse, le mouvement reste fluide")]
    [SerializeField] private float minDiveTransition = 0.35f;

    [Header("Animation")]
    [Tooltip("Modèle animé (roulis, tangage, vagues), enfant de cet objet")]
    [SerializeField] private Transform visual;
    [SerializeField] private float maxRoll = 22f;
    [SerializeField] private float maxPitch = 18f;

    [Tooltip("Part du mouvement des vagues suivie par le modèle à la surface")]
    [SerializeField, Range(0f, 1f)] private float waveFollow = 0.8f;

    [Tooltip("Inclinaison donnée par la pente des vagues, en degrés par unité de pente")]
    [SerializeField] private float waveTilt = 25f;

    [Header("Torpilles")]
    [Tooltip("Point de lancement, sous la coque : caché par le sous-marin depuis la caméra")]
    [SerializeField] private Transform torpedoSpawn;

    [Header("Bidon d'huile : fusée")]
    [Tooltip("Vitesse de défilement pendant la fusée, en m/s")]
    [SerializeField] private float rocketSpeed = 70f;

    [Tooltip("Distance parcourue sans les commandes, tout droit, en mètres")]
    [SerializeField] private float rocketLockedDistance = 200f;

    [Tooltip("Distance totale du bonus, en mètres : au-delà de la partie sans commandes, le joueur reprend la main mais reste invincible")]
    [SerializeField] private float rocketTotalDistance = 250f;

    [Tooltip("Effet de météorite (feu autour du sous-marin)")]
    [SerializeField] private EscapeRocketFire rocketFire;

    [Header("Rampe : saut")]
    [Tooltip("Sonde de rampe : boîte en trigger qui ne détecte que les rampes ; sa longueur est celle de la coque posée sur le tablier")]
    [SerializeField] private BoxCollider rampProbe;

    [Tooltip("Hauteur dont la coque sort de l'eau en montant sur la rampe (sa flottaison), en mètres")]
    [SerializeField] private float rampLift = 1.1f;

    [Tooltip("Distance franchie en l'air, du haut de la rampe à l'amerrissage, en mètres")]
    [SerializeField] private float flightDistance = 150f;

    [Tooltip("Vitesse de défilement pendant le vol, en m/s")]
    [SerializeField] private float flightSpeed = 55f;

    [Tooltip("Hauteur du sommet du vol (centre du sous-marin), en mètres : il reste dans le cadre de la caméra, qui ne monte pas")]
    [SerializeField] private float flightApex = 7.5f;

    [Tooltip("Part du vol (0 à 1) où le sommet est atteint")]
    [SerializeField, Range(0.2f, 0.8f)] private float flightApexAt = 0.4f;

    [Tooltip("Invincibilité après l'amerrissage, en mètres parcourus")]
    [SerializeField] private float landingGraceDistance = 45f;

    [Tooltip("Inclinaison maximale (tangage) en l'air, en degrés")]
    [SerializeField] private float flightMaxPitch = 32f;

    [Header("Invincibilité")]
    [Tooltip("Clignotements par seconde pendant l'invincibilité de fin de bonus")]
    [SerializeField] private float blinkRate = 9f;

    [Header("Tornade")]
    [Tooltip("Durée de l'envol en tournoyant, en secondes")]
    [SerializeField] private float tornadoDuration = 2.4f;

    [Tooltip("Hauteur atteinte, en mètres : bien au-dessus du cadre de la caméra")]
    [SerializeField] private float tornadoRise = 32f;

    [Header("Anguille : électrocution")]
    [Tooltip("Durée de l'électrocution avant l'explosion, en secondes")]
    [SerializeField] private float shockDuration = 1.3f;

    [Tooltip("Arcs et étincelles autour de la coque (enfant de Visual, inactif hors électrocution)")]
    [SerializeField] private GameObject shockEffect;

    [Tooltip("Éclair bleu qui illumine la coque pendant l'électrocution")]
    [SerializeField] private Light shockLight;

    [Tooltip("Teinte de la coque dans les éclairs (alterne avec une teinte sombre, comme une décharge) ; le bleu " +
             "électrique vient du contour cyan, des arcs et de l'éclair (ShockFX)")]
    [SerializeField, ColorUsage(false, true)] private Color shockTint = new Color(2.2f, 2.4f, 2.8f, 1f);

    [SerializeField] private Color shockDark = new Color(0.08f, 0.09f, 0.12f, 1f);

    private float steering;
    private float lateralVelocity;
    private Vector3 velocity;
    private bool diveHeld;
    private float depthProgress;
    private float heightVelocity;
    private float waveOffset;
    private float waveOffsetVelocity;

    private EscapeRamp ramp;
    private bool airborne;
    private float flightStart;
    private float launchHeight;
    private float launchSlope;
    private float flightSlope;
    private float flightPitchGain = 1f;
    private float rocketLockEnd;
    private float graceEnd = float.NegativeInfinity;
    private Renderer[] visualRenderers;
    private bool blinkHidden;
    private Quaternion visualTilt = Quaternion.identity;

    /// <summary>La partie est en cours pour le sous-marin (désactivé pendant l'attract mode, l'intro et après sa perte).</summary>
    public bool ControlsEnabled { get; set; }

    /// <summary>
    /// Les commandes du joueur sont suspendues par un bonus (fusée, vol) ou la tornade, sans que la partie soit arrêtée.
    /// </summary>
    public bool InputLocked => CurrentMode != Mode.Normal;

    /// <summary>Le sous-marin a heurté un obstacle.</summary>
    public bool Destroyed { get; private set; }

    public Mode CurrentMode { get; private set; } = Mode.Normal;

    /// <summary>Invincible : bonus en cours, ou ses derniers mètres (le sous-marin clignote).</summary>
    public bool Invincible => CurrentMode == Mode.Rocket || CurrentMode == Mode.Flight || Travelled < graceEnd;

    /// <summary>La caméra doit cesser de suivre le sous-marin de côté (il tournoie dans la tornade).</summary>
    public bool CameraHold => CurrentMode == Mode.Captured || CurrentMode == Mode.Shocked;

    /// <summary>Le sous-marin est sous la surface, ou y descend.</summary>
    public bool IsDiving => depthProgress > 0.001f;

    /// <summary>Niveau le plus proche de la hauteur actuelle du sous-marin.</summary>
    public DepthLevel Depth => transform.localPosition.y < (levelHeights[0] + levelHeights[1]) * 0.5f ? DepthLevel.Dive : DepthLevel.Surface;

    public Transform TorpedoSpawn => torpedoSpawn != null ? torpedoSpawn : transform;

    /// <summary>Écart latéral maximal (m) de part et d'autre de l'axe du canyon, à la surface.</summary>
    public float LateralLimit => lateralLimit;

    /// <summary>Écart latéral maximal (m) au fond du plongeon.</summary>
    public float DiveLateralLimit => diveLateralLimit;

    /// <summary>Écart latéral maximal (m) à cette hauteur : de celui du fond du plongeon à celui de la surface.</summary>
    public float LateralLimitAt(float y) => Mathf.Lerp(diveLateralLimit, lateralLimit, Mathf.InverseLerp(levelHeights[1], levelHeights[0], y));

    /// <summary>Vitesse latérale maximale, en m/s.</summary>
    public float LateralSpeed => lateralSpeed;

    /// <summary>Distances (m) de la descente et de la remontée complètes.</summary>
    public float DiveDescent => diveDescent;
    public float DiveAscent => diveAscent;

    /// <summary>Hauteur d'un niveau (0 : surface, 1 : fond du plongeon).</summary>
    public float LevelHeight(int level) => levelHeights[Mathf.Clamp(level, 0, levelHeights.Length - 1)];

    public int LevelCount => levelHeights.Length;

    /// <summary>Hauteur du niveau le plus proche (torpilles : elles filent toujours à un niveau, jamais entre deux).</summary>
    public float NearestLevelHeight => LevelHeight((int)Depth);

    /// <summary>Cap actuel, de -1 (paroi gauche) à +1 (paroi droite), pour reprendre la main là où se trouve le sous-marin.</summary>
    public float CurrentSteering => Mathf.Clamp(transform.localPosition.x / Mathf.Max(0.01f, lateralLimit), -1f, 1f);

    private EscapeGameFlow Flow => EscapeGameFlow.Instance;
    private float Travelled => Flow != null ? Flow.Scroller.Distance : 0f;
    private float ScrollSpeed => Flow != null ? Flow.Scroller.Speed : 16f;

    private void Awake()
    {
        if (visual != null) visualRenderers = visual.GetComponentsInChildren<Renderer>(true);
    }

    private void Start()
    {
        transform.localPosition = new Vector3(0f, levelHeights[0], 0f);
    }

    /// <summary>
    /// Cap latéral demandé : -1 contre la paroi gauche, 0 dans l'axe du canyon, +1 contre la paroi droite.
    /// Le sous-marin s'y rend à sa vitesse maximale, en douceur.
    /// </summary>
    public void Steer(float normalized)
    {
        steering = Mathf.Clamp(normalized, -1f, 1f);
    }

    /// <summary>Gâchette de plongée maintenue (true) ou relâchée : le sous-marin descend ou remonte.</summary>
    public void SetDiveHeld(bool held)
    {
        diveHeld = held && ControlsEnabled && !InputLocked;
    }

    // ---------- Bonus ----------

    /// <summary>Bidon d'huile ramassé : fusée tout droit, à toute vitesse, en pulvérisant les obstacles.</summary>
    public void StartRocket()
    {
        if (!ControlsEnabled || Destroyed || CurrentMode == Mode.Captured || CurrentMode == Mode.Shocked) return;
        EndFlight(false);
        CurrentMode = Mode.Rocket;
        diveHeld = false;
        rocketLockEnd = Travelled + rocketLockedDistance;
        graceEnd = Travelled + rocketTotalDistance;
        if (Flow != null) Flow.OverrideSpeed(rocketSpeed, 0.6f);
        if (rocketFire != null) rocketFire.Play();
        EscapeEffects.Play(EscapeEffects.Kind.BoostCollected, transform.position);
    }

    /// <summary>Le sous-marin touche une rampe : il la gravit puis s'envole. Sans effet en plongée ou pendant un autre bonus.</summary>
    public bool TryLaunchFromRamp(EscapeRamp target)
    {
        if (!ControlsEnabled || Destroyed || CurrentMode != Mode.Normal) return false;
        if (transform.localPosition.y < levelHeights[0] - 0.6f) return false; // passe dessous en plongée
        CurrentMode = Mode.Flight;
        ramp = target;
        airborne = false;
        diveHeld = false;
        flightSlope = 0f;
        flightPitchGain = 1f;
        return true;
    }

    // Fin du vol : amerrissage (gerbe d'eau, invincibilité) ou interruption par un autre bonus
    private void EndFlight(bool landed)
    {
        if (CurrentMode != Mode.Flight) return;
        CurrentMode = Mode.Normal;
        ramp = null;
        airborne = false;
        if (Flow != null) Flow.ReleaseSpeed(0.8f);
        if (!landed) return;
        graceEnd = Mathf.Max(graceEnd, Travelled + landingGraceDistance);
        EscapeEffects.Play(EscapeEffects.Kind.Splash, transform.position);
    }

    // ---------- Collisions ----------

    private void OnTriggerEnter(Collider other)
    {
        EscapeObstacle obstacle = other.GetComponentInParent<EscapeObstacle>();
        if (Destroyed || !ControlsEnabled || obstacle == null) return;

        // Fusée : tout ce qui est sur son chemin vole en éclats ; en vol ou en fin de bonus, rien ne la touche
        if (CurrentMode == Mode.Rocket)
        {
            obstacle.Smash();
            return;
        }
        if (Invincible) return;

        if (obstacle.CapturesSubmarine)
        {
            // La tornade cesse de reculer : elle emporte le sous-marin sous les yeux du joueur
            obstacle.Anchor();
            StartCoroutine(CapturedRoutine(obstacle.transform));
            return;
        }

        if (obstacle.Electrocutes)
        {
            // L'anguille reste contre la coque pendant la décharge
            obstacle.Anchor();
            StartCoroutine(ShockedRoutine());
            return;
        }

        // Pas de points de vie : le premier obstacle touché détruit le sous-marin
        Destroyed = true;
        ControlsEnabled = false;
        if (visual != null) visual.gameObject.SetActive(false);
        obstacle.HitBySubmarine();
        EscapeEffects.Play(EscapeEffects.Kind.SubmarineDestroyed, transform.position);
        if (Flow != null) Flow.GameOver();
    }

    // Emporté par la tornade : il tournoie autour de son axe en s'élevant hors de l'écran
    private IEnumerator CapturedRoutine(Transform tornado)
    {
        Destroyed = true;
        ControlsEnabled = false;
        CurrentMode = Mode.Captured;
        SetBlinkHidden(false);
        if (rocketFire != null) rocketFire.Stop();
        EscapeEffects.Play(EscapeEffects.Kind.TornadoCaught, transform.position);
        if (Flow != null) Flow.GameOver(tornadoDuration * 0.75f);

        Vector3 start = transform.position;
        Vector3 offset = start - tornado.position;
        offset.y = 0f;
        float radius0 = Mathf.Max(0.8f, offset.magnitude);
        float angle = Mathf.Atan2(offset.z, offset.x);
        float spin = 0f;
        Quaternion startRotation = visual != null ? visual.localRotation : Quaternion.identity;

        for (float t = 0f; t < tornadoDuration; t += Time.deltaTime)
        {
            float u = t / tornadoDuration;
            // Aspiré vers l'axe en tournant de plus en plus vite, il monte en accélérant
            angle += Mathf.Lerp(3f, 11f, u) * Time.deltaTime;
            float radius = Mathf.Lerp(radius0, 1.4f + 2.5f * u * u, Mathf.SmoothStep(0f, 1f, u * 2f));
            float rise = tornadoRise * Mathf.Pow(u, 1.8f);
            Vector3 center = tornado.position;
            transform.position = new Vector3(center.x + Mathf.Cos(angle) * radius, start.y + rise, center.z + Mathf.Sin(angle) * radius);

            if (visual != null)
            {
                spin += Mathf.Lerp(200f, 1100f, u) * Time.deltaTime;
                Quaternion tumble = Quaternion.Euler(Mathf.Sin(t * 5f) * 30f * u, spin, Mathf.Lerp(0f, 50f, u));
                visual.localRotation = tumble * startRotation;
                visual.localPosition = Vector3.zero;
            }
            yield return null;
        }
        if (visual != null) visual.gameObject.SetActive(false);
    }

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    // Électrocuté par l'anguille : secoué de plus en plus fort, il clignote entre le bleu de la décharge et le noir,
    // dans les arcs électriques, puis explose (sans le son d'explosion : celui de la décharge suffit)
    private IEnumerator ShockedRoutine()
    {
        Destroyed = true;
        ControlsEnabled = false;
        CurrentMode = Mode.Shocked;
        SetBlinkHidden(false);
        if (rocketFire != null) rocketFire.Stop();
        EscapeEffects.Play(EscapeEffects.Kind.Electrocuted, transform.position);
        if (Flow != null) Flow.GameOver(shockDuration + 0.6f);
        if (shockEffect != null) shockEffect.SetActive(true);

        var block = new MaterialPropertyBlock();
        Quaternion baseRotation = visual != null ? visual.localRotation : Quaternion.identity;
        float nextFlash = 0f;
        bool bright = false;
        for (float t = 0f; t < shockDuration; t += Time.deltaTime)
        {
            float u = t / shockDuration;
            if (visual != null)
            {
                float shake = Mathf.Lerp(0.03f, 0.14f, u);
                visual.localPosition = Random.insideUnitSphere * shake;
                visual.localRotation = baseRotation * Quaternion.Euler(Random.Range(-1f, 1f) * Mathf.Lerp(2f, 9f, u),
                                                                       Random.Range(-1f, 1f) * Mathf.Lerp(1f, 5f, u),
                                                                       Random.Range(-1f, 1f) * Mathf.Lerp(3f, 12f, u));
            }
            if (Time.time >= nextFlash)
            {
                // Décharges irrégulières, de plus en plus rapprochées
                bright = !bright;
                nextFlash = Time.time + (bright ? Random.Range(0.04f, 0.09f) : Random.Range(0.03f, Mathf.Lerp(0.12f, 0.05f, u)));
                SetHullTint(block, bright ? shockTint : shockDark);
                if (shockLight != null) shockLight.intensity = bright ? Random.Range(5f, 9f) : 0.6f;
            }
            yield return null;
        }

        SetHullTint(null, default);
        if (shockEffect != null) shockEffect.SetActive(false);
        if (visual != null) visual.gameObject.SetActive(false);
        EscapeEffects.Play(EscapeEffects.Kind.SubmarineDestroyed, transform.position, silent: true);
    }

    // Teinte de la coque pendant l'électrocution (null : couleurs d'origine) ; les particules ne sont pas touchées
    private void SetHullTint(MaterialPropertyBlock block, Color color)
    {
        if (visualRenderers == null) return;
        if (block != null) block.SetColor(BaseColorId, color);
        foreach (Renderer r in visualRenderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            r.SetPropertyBlock(block);
        }
    }

    // ---------- Mouvement ----------

    // Départ et arrivée en douceur, sans à-coup de vitesse verticale
    private static float Ease(float u)
    {
        u = Mathf.Clamp01(u);
        return 0.5f - 0.5f * Mathf.Cos(u * Mathf.PI);
    }

    private void Update()
    {
        if (CurrentMode == Mode.Captured || CurrentMode == Mode.Shocked) return;

        Vector3 current = transform.localPosition;
        float dt = Time.deltaTime;
        float speed = Mathf.Max(1f, ScrollSpeed);

        // Plongée maintenue : progression de 0 (surface) à 1 (fond), à la vitesse de la descente ou de la remontée
        bool down = diveHeld && CurrentMode == Mode.Normal && ControlsEnabled;
        float distance = down ? diveDescent : diveAscent;
        float rate = 1f / Mathf.Max(minDiveTransition, distance / speed);
        depthProgress = Mathf.MoveTowards(depthProgress, down ? 1f : 0f, rate * dt);
        float y = Mathf.Lerp(levelHeights[0], levelHeights[1], Ease(depthProgress));
        // Lissage léger : un relâchement en pleine descente repart vers le haut sans cassure
        y = Mathf.SmoothDamp(current.y, y, ref heightVelocity, 0.06f);

        float pitchLimit = maxPitch;
        float stunt = 0f;
        if (CurrentMode == Mode.Rocket && Travelled >= rocketLockEnd)
        {
            // Fin de la partie sans commandes : le joueur reprend la main, encore invincible (clignote)
            CurrentMode = Mode.Normal;
            if (Flow != null) Flow.ReleaseSpeed(1f);
            if (rocketFire != null) rocketFire.Stop();
        }
        if (CurrentMode == Mode.Flight) y = FlightHeight(current, ref pitchLimit, ref stunt);

        // Cap : celui du joueur ; tout droit pendant la fusée ; vers l'axe de la rampe pendant la montée
        float limit = LateralLimitAt(Mathf.Min(y, levelHeights[0]));
        float targetX = ControlsEnabled && CurrentMode == Mode.Normal ? steering * lateralLimit : current.x;
        if (CurrentMode == Mode.Flight && !airborne && ramp != null) targetX = ramp.transform.position.x;
        targetX = Mathf.Clamp(targetX, -limit, limit);
        float x = Mathf.SmoothDamp(current.x, targetX, ref lateralVelocity, lateralSmoothTime, lateralSpeed);

        Vector3 next = new Vector3(Mathf.Clamp(x, -limit, limit), y, 0f);
        velocity = dt > 0f ? (next - current) / dt : Vector3.zero;
        transform.localPosition = next;

        UpdateBlink();
        if (visual == null) return;

        // Porté par les vagues à la surface ; l'effet s'efface en plongée et en l'air
        float surface = Mathf.InverseLerp(levelHeights[1], levelHeights[0], y) * (1f - Mathf.Clamp01((y - levelHeights[0]) / 1.5f));
        float swell = 0f;
        Vector2 slope = Vector2.zero;
        EscapeOcean ocean = EscapeOcean.Active;
        if (ocean != null)
        {
            Vector3 p = transform.position;
            swell = (ocean.HeightAt(p) - ocean.WaterLevel) * waveFollow;
            slope = ocean.SlopeAt(p, 3f);
        }
        waveOffset = Mathf.SmoothDamp(waveOffset, swell * surface, ref waveOffsetVelocity, 0.12f);

        // S'incline dans les virages, pique du nez en plongée, cabre en montant et suit la houle le reste du temps
        // En saut, le nez épouse la pente du tablier, puis suit la trajectoire (pente exagérée en l'air pour bien la lire)
        float pitch = CurrentMode == Mode.Flight
            ? Mathf.Clamp(-Mathf.Atan(flightSlope) * Mathf.Rad2Deg * flightPitchGain, -pitchLimit, pitchLimit)
            : Mathf.Clamp(-velocity.y * 2.2f, -pitchLimit, pitchLimit) - slope.y * waveTilt * surface;
        float roll = Mathf.Clamp(-velocity.x * 2.5f, -maxRoll, maxRoll) - slope.x * waveTilt * surface;
        // Sur la rampe, la coque reste collée au tablier : l'inclinaison suit presque sans retard
        float tiltRate = CurrentMode == Mode.Flight && !airborne ? 25f : 6f;
        visualTilt = Quaternion.Slerp(visualTilt, Quaternion.Euler(pitch, 0f, roll), 1f - Mathf.Exp(-tiltRate * dt));
        visual.localRotation = stunt != 0f ? visualTilt * Quaternion.Euler(0f, 0f, stunt) : visualTilt;
        visual.localPosition = new Vector3(0f, waveOffset, 0f);
    }

    // Demi-longueur de la coque posée sur le tablier : celle de la sonde de rampe
    private float HullHalfLength => rampProbe != null
        ? Mathf.Max(0.5f, rampProbe.size.z * 0.5f * Mathf.Abs(rampProbe.transform.lossyScale.z))
        : 3.1f;

    // Hauteur de la coque au-dessus de la surface, posée sur le tablier en ce point : elle sort de l'eau en montant
    private float HullHeightOnDeck(float worldZ)
    {
        float deck = ramp.DeckHeightAt(worldZ);
        return deck + rampLift * Mathf.SmoothStep(0f, 1f, deck / 1.2f);
    }

    // Hauteur pendant le saut. Sur la rampe, la coque glisse sur le tablier, appuyée à l'avant et à l'arrière : elle en
    // prend la pente, et décolle quand son centre passe le tremplin, dans l'axe de celui-ci (le tablier est prolongé par
    // sa tangente sous le nez qui dépasse le bord). En l'air, la montée part avec la pente du tremplin et s'arrondit
    // jusqu'au sommet, puis le sous-marin retombe flightDistance mètres plus loin. Un tonneau au milieu, pour le spectacle.
    // Renseigne flightSlope (pente de la trajectoire) et flightPitchGain (exagération du tangage).
    private float FlightHeight(Vector3 current, ref float pitchLimit, ref float stunt)
    {
        float surfaceY = levelHeights[0];
        pitchLimit = flightMaxPitch;
        heightVelocity = 0f;
        if (!airborne)
        {
            if (ramp == null)
            {
                EndFlight(false);
                return surfaceY;
            }
            float z = transform.position.z;
            float half = HullHalfLength;
            float nose = HullHeightOnDeck(z + half);
            float tail = HullHeightOnDeck(z - half);
            // Sur un tablier creux, la coque repose sur ses deux extrémités ; sur une bosse, sur son milieu
            float h = Mathf.Max(0.5f * (nose + tail), HullHeightOnDeck(z));
            flightSlope = (nose - tail) / (2f * half);
            flightPitchGain = 1f;
            float y = surfaceY + h;
            if (z >= ramp.EndZ)
            {
                // Le centre passe le tremplin : décollage dans son axe
                airborne = true;
                flightStart = Travelled;
                launchHeight = y;
                launchSlope = Mathf.Max(flightSlope, ramp.EndSlope);
                if (Flow != null) Flow.OverrideSpeed(flightSpeed, 0.4f);
                EscapeEffects.Play(EscapeEffects.Kind.RampLaunch, transform.position);
            }
            return y;
        }

        float travelled = Travelled - flightStart;
        float d = Mathf.Clamp01(travelled / Mathf.Max(1f, flightDistance));
        float apex = Mathf.Max(flightApex, launchHeight + 0.5f);
        float height;
        if (d < flightApexAt)
        {
            // Montée : 1 - (1 - u)^k part avec la pente du tremplin (k ajusté) et arrive à plat au sommet
            float riseLength = flightApexAt * flightDistance;
            float rise = apex - launchHeight;
            float k = Mathf.Clamp(launchSlope * riseLength / rise, 1.5f, 12f);
            float u = d / flightApexAt;
            height = launchHeight + rise * (1f - Mathf.Pow(1f - u, k));
            flightSlope = rise * k * Mathf.Pow(1f - u, k - 1f) / riseLength;
        }
        else
        {
            float fallLength = (1f - flightApexAt) * flightDistance;
            float u = (d - flightApexAt) / (1f - flightApexAt);
            height = Mathf.Lerp(apex, surfaceY, u * u);
            flightSlope = -2f * u * (apex - surfaceY) / fallLength;
        }
        // Au décollage, le nez garde exactement l'angle du tremplin ; l'exagération ne vient qu'ensuite
        flightPitchGain = Mathf.Lerp(1f, 2.2f, Mathf.InverseLerp(0f, 25f, travelled));
        stunt = 360f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.65f, d));
        if (d >= 1f)
        {
            EndFlight(true);
            return surfaceY;
        }
        return height;
    }

    // Fin de bonus : invincible, le sous-marin clignote
    private void UpdateBlink()
    {
        bool blinking = CurrentMode == Mode.Normal && Invincible && ControlsEnabled;
        bool hidden = blinking && Mathf.Repeat(Time.time * blinkRate, 1f) < 0.4f;
        SetBlinkHidden(hidden);
    }

    private void SetBlinkHidden(bool hidden)
    {
        if (hidden == blinkHidden || visualRenderers == null) return;
        blinkHidden = hidden;
        foreach (Renderer r in visualRenderers)
        {
            if (r != null && !(r is ParticleSystemRenderer)) r.enabled = !hidden;
        }
    }
}
