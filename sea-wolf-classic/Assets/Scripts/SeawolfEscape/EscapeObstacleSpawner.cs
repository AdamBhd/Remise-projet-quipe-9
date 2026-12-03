using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Génération procédurale des obstacles de Sea Wolf Escape (scène SeawolfEscape_Game).
/// Les obstacles arrivent par rangées, espacées d'une unité de longueur. En largeur, ils se placent n'importe où entre
/// les parois du canyon ; en hauteur, sur l'un des deux niveaux : 0, la surface (bateaux, mines flottantes, tornades),
/// où navigue le sous-marin, ou 1, le fond de la plongée (ancien sous-marin, mines à chaîne, anguilles), qu'il
/// n'atteint qu'en maintenant la plongée.
/// Algorithme de faisabilité : la largeur du canyon est découpée en tranches fines et, pour chaque tranche, on retient
/// les états possibles du sous-marin en passant la rangée : à la surface ou en plongée. Une rangée n'est acceptée que
/// s'il reste au moins un état possible, atteint depuis un état possible de la rangée précédente compte tenu de la
/// vitesse latérale du sous-marin. Changer de niveau entre deux rangées est possible si le niveau visé est libre sur
/// la rangée précédente (on change tôt), ou si le niveau quitté est libre sur la suivante (on change tard), ou sinon
/// si l'espace entre les deux obstacles laisse le temps de descendre ou de remonter (transitionGap).
/// Les obstacles longs réservent leur place sur les rangées suivantes.
/// Barrage : un obstacle aussi large que le canyon (le gros bateau en travers) barre toute la surface ; il est posé
/// au centre, seul à la surface de sa rangée, et oblige à plonger. Il reste rare (barrierSpacing) et n'apparaît pas
/// dans les rangées qui suivent une rampe, où le sous-marin vole puis amerrit sans pouvoir plonger à temps.
/// Après une rangée, une file de coquillages à ramasser (EscapeCollectible) est souvent posée à la surface, sur une
/// tranche libre et atteignable : elle montre un passage praticable, comme les pièces de Subway Surfers.
/// De temps en temps, un bonus apparaît sur un passage praticable : rampe de saut flottante (EscapeRamp), posée dans
/// la rangée sans bloquer le passage, ou bidon d'huile (EscapeBoostPickup), à la place des coquillages.
/// La densité augmente avec le temps de jeu ; la vitesse, elle, est accélérée par EscapeGameFlow.
/// </summary>
public class EscapeObstacleSpawner : MonoBehaviour
{
    [Serializable]
    public class ObstacleType
    {
        public string name;
        public EscapeObstacle prefab;

        [Tooltip("Niveaux où l'obstacle peut être posé (niveau le plus bas qu'il occupe) : surface, fond du plongeon")]
        public bool[] baseLevels = { true, false };

        [Tooltip("Fréquence relative")]
        public float weight = 1f;

        [Tooltip("Temps de jeu (s) avant la première apparition")]
        public float minTime;
    }

    /// <summary>Place prise par un obstacle dans une rangée : position, demi-largeur et demi-longueur, niveaux du haut et du bas.</summary>
    private struct Footprint
    {
        public float x;
        public float halfWidth;
        public float halfLength;
        public int topLevel;
        public int bottomLevel;

        /// <summary>Faux pour une rampe : elle occupe la place mais ne barre pas le passage.</summary>
        public bool blocking;

        public bool Covers(int level) => level >= topLevel && level <= bottomLevel;
    }

    [SerializeField] private List<ObstacleType> types = new List<ObstacleType>();

    [Header("Rangées")]
    [Tooltip("Longueur d'une unité : écart entre deux rangées, en mètres")]
    [SerializeField] private float unitLength = 20f;
    [Tooltip("Première rangée au début de la partie")]
    [SerializeField] private float firstRowZ = 70f;
    [Tooltip("Distance d'apparition des nouvelles rangées (dans le brouillard)")]
    [SerializeField] private float spawnZ = 150f;
    [Tooltip("Demi-largeur de la zone où les obstacles sont posés, en mètres : un peu en deçà des parois rocheuses, pour ne pas s'y enfoncer")]
    [SerializeField] private float canyonHalfWidth = 7f;
    [Tooltip("Même demi-largeur au fond du plongeon, où les parois avancent dans le chenal")]
    [SerializeField] private float diveCanyonHalfWidth = 5.6f;
    [Tooltip("Écart minimal entre deux obstacles d'une même rangée, en mètres")]
    [SerializeField] private float minGap = 1f;

    [Header("Faisabilité")]
    [Tooltip("Finesse du découpage de la largeur du canyon, en mètres")]
    [SerializeField] private float slotSize = 0.5f;
    [Tooltip("Distance minimale entre l'axe du sous-marin et le bord d'un obstacle pour passer : demi-largeur du sous-marin et marge")]
    [SerializeField] private float clearance = 1.3f;
    [Tooltip("Distance retranchée à l'unité de longueur pour le déplacement entre deux rangées : il faut être en place avant d'arriver sur un obstacle")]
    [SerializeField] private float approachMargin = 8f;
    [Tooltip("Part de la vitesse latérale maximale retenue dans le calcul (marge pour le temps de réaction du joueur)")]
    [SerializeField, Range(0.2f, 1f)] private float lateralSafety = 0.7f;
    [Tooltip("Espace libre minimal (m) entre un obstacle et le suivant, sur la même tranche, pour passer de l'un au-dessus " +
             "de l'autre en dessous (ou l'inverse) : le temps de plonger ou de remonter, avec une marge de réaction")]
    [SerializeField] private float transitionGap = 11f;

    [Header("Difficulté")]
    [Tooltip("Obstacles par rangée au début (min, max)")]
    [SerializeField] private Vector2Int startPerRow = new Vector2Int(1, 2);
    [Tooltip("Obstacles par rangée en fin de progression (min, max)")]
    [SerializeField] private Vector2Int endPerRow = new Vector2Int(3, 4);
    [SerializeField, Range(0f, 1f)] private float startEmptyRowChance = 0.3f;
    [SerializeField, Range(0f, 1f)] private float endEmptyRowChance = 0.08f;
    [Tooltip("Temps de jeu (s) pour passer de la difficulté de départ à celle de fin")]
    [SerializeField] private float difficultyRampTime = 150f;
    [Tooltip("Obstacles longs simultanés au plus")]
    [SerializeField] private int maxLongObstacles = 1;

    [Header("Barrage")]
    [Tooltip("Distance minimale entre deux barrages (obstacle aussi large que le canyon), en mètres")]
    [SerializeField] private float barrierSpacing = 160f;
    [Tooltip("Distance sans barrage après une rampe, en mètres : le vol, l'amerrissage et le temps de plonger")]
    [SerializeField] private float rampBarrierClearance = 240f;

    [Header("Coquillages")]
    [Tooltip("Coquillage à ramasser")]
    [SerializeField] private EscapeCollectible shellPrefab;
    [Tooltip("Probabilité qu'une file de coquillages suive une rangée")]
    [SerializeField, Range(0f, 1f)] private float shellTrailChance = 0.55f;
    [SerializeField, Min(1)] private int shellsPerTrail = 5;
    [Tooltip("Écart entre deux coquillages d'une file, en mètres ; la file commence 3 m après la rangée et s'arrête avant la suivante")]
    [SerializeField] private float shellSpacing = 3f;
    [Tooltip("Hauteur des coquillages au-dessus du niveau de surface du sous-marin")]
    [SerializeField] private float shellHeight = 0.55f;

    [Header("Bonus")]
    [Tooltip("Rampe de saut flottante")]
    [SerializeField] private EscapeRamp rampPrefab;
    [SerializeField] private float rampWeight = 1f;
    [Tooltip("Bidon d'huile (fusée)")]
    [SerializeField] private EscapeBoostPickup boostPrefab;
    [SerializeField] private float boostWeight = 1f;
    [Tooltip("Temps de jeu (s) avant le premier bonus")]
    [SerializeField] private float bonusMinTime = 20f;
    [Tooltip("Distance minimale entre deux bonus, en mètres")]
    [SerializeField] private float bonusSpacing = 500f;
    [Tooltip("Probabilité qu'une rangée porte un bonus, une fois cette distance parcourue")]
    [SerializeField, Range(0f, 1f)] private float bonusChance = 0.2f;
    [Tooltip("Hauteur du bidon au-dessus du niveau de surface du sous-marin")]
    [SerializeField] private float boostHeight = 0.7f;

    private readonly List<(int rowsLeft, Footprint footprint)> reservations = new List<(int, Footprint)>();
    private readonly List<EscapeObstacle> longObstacles = new List<EscapeObstacle>();

    // États possibles du sous-marin en passant la dernière rangée, par tranche : à la surface ou en plongée
    private bool[] surface;
    private bool[] submerged;
    private bool[] nextSurface;
    private bool[] nextSubmerged;
    private List<Footprint> previousRow = new List<Footprint>();
    private int slots;
    private float lateralLimit;
    private EscapeGameFlow flow;
    private float lastRowZ;
    private float playTime;
    private bool started;
    private float generated;
    private float nextBonusAt;
    private float nextBarrierAt;
    private float lastRampAt = float.NegativeInfinity;
    private bool barrierAllowed;
    // Coquillages posés après la rangée précédente : retirés si la rangée suivante est un barrage (ils y mèneraient tout droit)
    private readonly List<EscapeCollectible> lastTrail = new List<EscapeCollectible>();

    private void Update()
    {
        if (flow == null)
        {
            flow = EscapeGameFlow.Instance;
            if (flow == null) return;
        }
        if (flow.Current != EscapeGameFlow.State.Playing) return;

        if (!started)
        {
            started = true;
            lateralLimit = flow.Submarine.LateralLimit;
            slots = Mathf.FloorToInt(2f * lateralLimit / slotSize) + 1;
            surface = new bool[slots];
            nextSurface = new bool[slots];
            submerged = new bool[slots];
            nextSubmerged = new bool[slots];
            for (int s = 0; s < slots; s++) surface[s] = true;
            nextBonusAt = bonusSpacing * 0.5f;
            for (float z = firstRowZ; z <= spawnZ; z += unitLength) SpawnRow(z);
            lastRowZ = spawnZ - (spawnZ - firstRowZ) % unitLength;
        }

        playTime += Time.deltaTime;
        lastRowZ -= flow.Scroller.Speed * Time.deltaTime;
        while (lastRowZ + unitLength <= spawnZ)
        {
            lastRowZ += unitLength;
            SpawnRow(lastRowZ);
        }
    }

    private float SlotX(int slot) => -lateralLimit + slot * slotSize;

    private int SlotOf(float x) => Mathf.Clamp(Mathf.RoundToInt((x + lateralLimit) / slotSize), 0, slots - 1);

    private void SpawnRow(float z)
    {
        generated += unitLength;

        // Place déjà prise par les obstacles longs des rangées précédentes
        var reserved = new List<Footprint>();
        for (int i = reservations.Count - 1; i >= 0; i--)
        {
            reserved.Add(reservations[i].footprint);
            if (reservations[i].rowsLeft <= 1) reservations.RemoveAt(i);
            else reservations[i] = (reservations[i].rowsLeft - 1, reservations[i].footprint);
        }
        longObstacles.RemoveAll(o => o == null);

        float difficulty = Mathf.Clamp01(playTime / Mathf.Max(1f, difficultyRampTime));
        bool empty = UnityEngine.Random.value < Mathf.Lerp(startEmptyRowChance, endEmptyRowChance, difficulty);
        int min = Mathf.RoundToInt(Mathf.Lerp(startPerRow.x, endPerRow.x, difficulty));
        int max = Mathf.RoundToInt(Mathf.Lerp(startPerRow.y, endPerRow.y, difficulty));
        int wanted = empty ? 0 : UnityEngine.Random.Range(min, max + 1);

        // Bonus de cette rangée : rampe (dans la rangée) ou bidon (après la rangée)
        bool bonusAllowed = playTime >= bonusMinTime && generated >= nextBonusAt
                            && flow.Submarine.CurrentMode == EscapeSubmarine.Mode.Normal
                            && UnityEngine.Random.value < bonusChance;
        bool wantRamp = false;
        bool wantBoost = false;
        if (bonusAllowed)
        {
            float rw = rampPrefab != null ? Mathf.Max(0f, rampWeight) : 0f;
            float bw = boostPrefab != null ? Mathf.Max(0f, boostWeight) : 0f;
            if (rw + bw > 0f)
            {
                wantRamp = UnityEngine.Random.value * (rw + bw) < rw;
                wantBoost = !wantRamp;
            }
        }

        barrierAllowed = !wantRamp && generated >= nextBarrierAt && generated - lastRampAt >= rampBarrierClearance;

        var placements = new List<(ObstacleType type, Footprint footprint)>();
        var footprints = new List<Footprint>();
        Footprint? rampSpot = null;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            placements.Clear();
            footprints.Clear();
            footprints.AddRange(reserved);
            rampSpot = null;
            if (wantRamp && attempt < 20)
            {
                float rampHalf = rampPrefab.Width * 0.5f;
                float rampMax = Mathf.Max(0f, Mathf.Min(canyonHalfWidth, lateralLimit) - rampHalf);
                var spot = new Footprint
                {
                    x = UnityEngine.Random.Range(-rampMax, rampMax), halfWidth = rampHalf, halfLength = rampPrefab.Length * 0.5f,
                    topLevel = 0, bottomLevel = 0, blocking = false
                };
                if (!Overlaps(footprints, spot))
                {
                    footprints.Add(spot);
                    rampSpot = spot;
                }
            }

            int longCount = longObstacles.Count;
            int count = rampSpot.HasValue ? Mathf.Max(0, wanted - 1) : wanted;
            for (int k = 0; k < count; k++)
            {
                ObstacleType type = PickType(longCount < maxLongObstacles);
                if (type == null) break;
                int baseLevel = PickBaseLevel(type);
                int topLevel = baseLevel - type.prefab.HeightLevels + 1;
                if (baseLevel < 0 || topLevel < 0) continue;

                float half = type.prefab.Width * 0.5f;
                float xMax = Mathf.Max(0f, (baseLevel > 0 ? diveCanyonHalfWidth : canyonHalfWidth) - half);
                var footprint = new Footprint
                {
                    x = UnityEngine.Random.Range(-xMax, xMax), halfWidth = half, halfLength = type.prefab.HalfLength,
                    topLevel = topLevel, bottomLevel = baseLevel, blocking = true
                };
                if (Overlaps(footprints, footprint)) continue;

                footprints.Add(footprint);
                placements.Add((type, footprint));
                if (type.prefab.LengthUnits > 1) longCount++;
            }
            // La rampe doit être atteignable à la surface, sinon on retente
            if (Propagate(footprints) && (!rampSpot.HasValue || nextSurface[SlotOf(rampSpot.Value.x)])) break;
            placements.Clear(); // rangée infranchissable : on retente un autre tirage
            rampSpot = null;
        }
        if (placements.Count == 0 && !rampSpot.HasValue)
        {
            footprints.Clear();
            footprints.AddRange(reserved);
            Propagate(footprints);
        }
        Commit(footprints);

        EscapeSubmarine sub = flow.Submarine;
        foreach (var (type, footprint) in placements)
        {
            int units = type.prefab.LengthUnits;
            var position = new Vector3(footprint.x, sub.LevelHeight(footprint.bottomLevel), z + (units - 1) * unitLength * 0.5f);
            EscapeObstacle obstacle = Instantiate(type.prefab, position, type.prefab.transform.rotation, flow.transform);
            if (IsBarrier(type))
            {
                nextBarrierAt = generated + barrierSpacing;
                foreach (EscapeCollectible shell in lastTrail) if (shell != null) Destroy(shell.gameObject);
            }
            if (units > 1)
            {
                longObstacles.Add(obstacle);
                reservations.Add((units - 1, footprint));
            }
        }

        lastTrail.Clear();
        if (rampSpot.HasValue)
        {
            // Rampe centrée sur la rangée ; son origine est au bord d'attaque
            var position = new Vector3(rampSpot.Value.x, sub.LevelHeight(0), z - rampPrefab.Length * 0.5f);
            Instantiate(rampPrefab, position, rampPrefab.transform.rotation, flow.transform);
            nextBonusAt = generated + bonusSpacing;
            lastRampAt = generated;
            return; // pas de coquillages : le sous-marin s'envole par-dessus
        }
        if (wantBoost && SpawnBoost(z))
        {
            nextBonusAt = generated + bonusSpacing;
            return;
        }
        if (shellPrefab != null && UnityEngine.Random.value < shellTrailChance) SpawnShellTrail(z);
    }

    // Tranches libres et atteignables à la surface après la dernière rangée
    private List<int> ReachableSurfaceSlots()
    {
        var candidates = new List<int>();
        for (int s = 0; s < slots; s++) if (surface[s]) candidates.Add(s);
        return candidates;
    }

    /// <summary>Bidon d'huile entre cette rangée et la suivante, sur une tranche praticable à la surface.</summary>
    private bool SpawnBoost(float z)
    {
        List<int> candidates = ReachableSurfaceSlots();
        if (candidates.Count == 0) return false;
        float x = SlotX(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
        Instantiate(boostPrefab, new Vector3(x, flow.Submarine.LevelHeight(0) + boostHeight, z + unitLength * 0.5f), Quaternion.identity, flow.transform);
        return true;
    }

    /// <summary>
    /// File de coquillages après la rangée, à la surface, sur une tranche libre et atteignable (y compris à côté des
    /// obstacles longs, qui occupent aussi cette tranche de la rangée) : le sous-marin peut toujours la ramasser.
    /// </summary>
    private void SpawnShellTrail(float z)
    {
        List<int> candidates = ReachableSurfaceSlots();
        if (candidates.Count == 0) return;

        float x = SlotX(candidates[UnityEngine.Random.Range(0, candidates.Count)]);
        float y = flow.Submarine.LevelHeight(0) + shellHeight;
        float last = Mathf.Min(shellsPerTrail - 1, Mathf.FloorToInt((unitLength - 6f) / Mathf.Max(0.5f, shellSpacing)));
        for (int i = 0; i <= last; i++)
        {
            lastTrail.Add(Instantiate(shellPrefab, new Vector3(x, y, z + 3f + i * shellSpacing), Quaternion.identity, flow.transform));
        }
    }

    private bool Overlaps(List<Footprint> placed, Footprint candidate)
    {
        foreach (Footprint other in placed)
        {
            bool sharedLevel = candidate.topLevel <= other.bottomLevel && other.topLevel <= candidate.bottomLevel;
            if (sharedLevel && Mathf.Abs(candidate.x - other.x) < candidate.halfWidth + other.halfWidth + minGap) return true;
        }
        return false;
    }

    /// <summary>
    /// États possibles du sous-marin en passant cette rangée (nextSurface, nextSubmerged), à partir de ceux de la
    /// rangée précédente. Renvoie false si aucun n'est possible : la rangée est infranchissable.
    /// </summary>
    private bool Propagate(List<Footprint> footprints)
    {
        // Vitesse normale à l'arrivée sur la rangée, un peu plus élevée qu'à son apparition (sans les bonus, qui
        // rendent le sous-marin invincible : les rangées générées pendant un bonus sont surtout franchies après)
        float speed = Mathf.Max(1f, flow.BaseSpeed * 1.1f);
        float travel = Mathf.Max(2f, unitLength - approachMargin);
        int range = Mathf.FloorToInt(flow.Submarine.LateralSpeed * lateralSafety * travel / speed / slotSize);

        bool any = false;
        for (int s = 0; s < slots; s++)
        {
            float x = SlotX(s);
            bool surfaceFree = IsFree(footprints, 0, x);
            // Au fond, le chenal est plus étroit
            bool bottomFree = IsFree(footprints, 1, x) && Mathf.Abs(x) <= flow.Submarine.DiveLateralLimit;
            bool fromSurface = Reaches(surface, s, range);
            bool fromSubmerged = Reaches(submerged, s, range);

            // Remonter : depuis la plongée, si l'on a le temps de passer de sous l'obstacle précédent au-dessus de celui-ci
            nextSurface[s] = surfaceFree && (fromSurface || (fromSubmerged && CanSwitch(footprints, x, 1, 0)));
            // Plonger : depuis la surface, de même ; ou rester en plongée
            nextSubmerged[s] = bottomFree && (fromSubmerged || (fromSurface && CanSwitch(footprints, x, 0, 1)));

            any |= nextSurface[s] || nextSubmerged[s];
        }
        return any;
    }

    /// <summary>
    /// Changer de niveau (from → to) entre la rangée précédente et celle-ci, au droit de x : possible si le niveau visé
    /// était libre sur la précédente, si le niveau quitté reste libre sur celle-ci, ou si l'espace entre les deux
    /// obstacles laisse le temps de la descente ou de la remontée.
    /// </summary>
    private bool CanSwitch(List<Footprint> footprints, float x, int from, int to)
    {
        float before = BlockingHalfLength(previousRow, to, x);
        float after = BlockingHalfLength(footprints, from, x);
        if (before < 0f || after < 0f) return true;
        return unitLength - before - after >= transitionGap;
    }

    // Demi-longueur du plus long obstacle qui barre ce niveau au droit de x, ou -1 s'il est libre
    private float BlockingHalfLength(List<Footprint> footprints, int level, float x)
    {
        float half = -1f;
        foreach (Footprint f in footprints)
        {
            if (f.blocking && f.Covers(level) && Mathf.Abs(x - f.x) < f.halfWidth + clearance) half = Mathf.Max(half, f.halfLength);
        }
        return half;
    }

    private void Commit(List<Footprint> footprints)
    {
        Array.Copy(nextSurface, surface, slots);
        Array.Copy(nextSubmerged, submerged, slots);
        previousRow = new List<Footprint>(footprints);
    }

    private bool Reaches(bool[] states, int slot, int range)
    {
        for (int s = Mathf.Max(0, slot - range); s <= Mathf.Min(slots - 1, slot + range); s++)
        {
            if (states[s]) return true;
        }
        return false;
    }

    private bool IsFree(List<Footprint> footprints, int level, float x)
    {
        foreach (Footprint f in footprints)
        {
            if (f.blocking && f.Covers(level) && Mathf.Abs(x - f.x) < f.halfWidth + clearance) return false;
        }
        return true;
    }

    private ObstacleType PickType(bool allowLong)
    {
        float total = 0f;
        foreach (ObstacleType t in types) if (Available(t, allowLong)) total += t.weight;
        if (total <= 0f) return null;
        float pick = UnityEngine.Random.value * total;
        foreach (ObstacleType t in types)
        {
            if (!Available(t, allowLong)) continue;
            pick -= t.weight;
            if (pick <= 0f) return t;
        }
        return null;
    }

    private bool Available(ObstacleType t, bool allowLong) =>
        t.prefab != null && t.weight > 0f && playTime >= t.minTime && (allowLong || t.prefab.LengthUnits <= 1)
        && (barrierAllowed || !IsBarrier(t));

    /// <summary>Obstacle aussi large que le canyon (bateau en travers) : il barre toute la surface.</summary>
    private bool IsBarrier(ObstacleType t) => t.prefab != null && t.prefab.Width >= 2f * canyonHalfWidth;

    private int PickBaseLevel(ObstacleType type)
    {
        var options = new List<int>();
        for (int level = 0; level < 2 && level < type.baseLevels.Length; level++) if (type.baseLevels[level]) options.Add(level);
        return options.Count > 0 ? options[UnityEngine.Random.Range(0, options.Count)] : -1;
    }
}
