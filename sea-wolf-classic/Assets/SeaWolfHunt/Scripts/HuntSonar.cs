using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sonar affiché en haut à droite du champ de vision pendant une partie : vue de dessus centrée sur le joueur,
/// orientation fixe (l'avant de l'XR Origin vers le haut) ; un cône blanc indique la direction du regard.
/// Chaque poisson est un point vert, chaque sous-marin un point rouge plus gros. Un point n'apparaît que
/// lorsque la ligne de balayage passe sur sa cible, puis s'estompe à la position détectée jusqu'au passage suivant.
/// Un sous-marin qui se prépare à tirer est révélé immédiatement, clignote en jaune et déclenche le son d'alerte.
///
/// Le sonar est placé dans la scène sous la caméra : sa position et son échelle (1 = rayon du disque, en mètres)
/// sont celles de ce GameObject. Les meshes et matériaux sont dans Assets/SeaWolfHunt/Sonar ; le menu
/// « Sea Wolf/Hunt/Créer ou mettre à jour le sonar » (HuntSonarBuilder) les régénère.
/// </summary>
public class HuntSonar : MonoBehaviour
{
    [Header("Références")]
    [Tooltip("Tête du joueur (caméra). Vide : la caméra principale.")]
    [SerializeField] private Transform head;
    [Tooltip("Partie visible du sonar, masquée hors partie.")]
    [SerializeField] private GameObject display;
    [SerializeField] private Transform sweep;
    [SerializeField] private Transform viewCone;
    [Tooltip("Parent des points ; le modèle de point (désactivé) est cloné pour chaque cible.")]
    [SerializeField] private Transform dotsRoot;
    [SerializeField] private MeshRenderer dotTemplate;

    [Header("Matériaux des points")]
    [SerializeField] private Material fishMaterial;
    [SerializeField] private Material submarineMaterial;
    [SerializeField] private Material alertMaterial;

    [Header("Détection")]
    [Tooltip("Distance réelle correspondant au bord du sonar, en mètres. Les cibles plus loin restent sur le bord.")]
    [SerializeField, Min(1f)] private float range = 30f;

    [Header("Balayage")]
    [Tooltip("Durée d'un tour complet de la ligne de balayage, en secondes.")]
    [SerializeField, Min(0.1f)] private float sweepPeriod = 3f;
    [Tooltip("Durée pendant laquelle un point révélé par le balayage s'estompe, en secondes.")]
    [SerializeField, Min(0.1f)] private float blipFadeDuration = 2.8f;
    [Tooltip("Rayon d'un point de poisson, en fraction du rayon du sonar.")]
    [SerializeField, Range(0.01f, 0.2f)] private float fishDotSize = 0.045f;
    [Tooltip("Rayon d'un point de sous-marin, en fraction du rayon du sonar.")]
    [SerializeField, Range(0.01f, 0.2f)] private float submarineDotSize = 0.07f;

    [Header("Son de balayage")]
    [Tooltip("Son joué à chaque passage de la ligne de balayage au sommet du sonar (début d'un tour).")]
    [SerializeField] private AudioClip sweepClip;
    [SerializeField, Range(0f, 1f)] private float sweepVolume = 0.6f;
    [Tooltip("Si coché, la durée d'un tour de balayage est celle du son (« Période de balayage » est alors ignorée).")]
    [SerializeField] private bool matchSweepToClip = true;
    [Tooltip("Avec « Match Sweep To Clip » : durée d'un tour = durée du son × ce facteur (le son est joué au début de chaque tour).")]
    [SerializeField, Min(1f)] private float sweepClipMultiplier = 2f;

    [Header("Alerte de tir")]
    [Tooltip("Son joué quand un sous-marin commence à se préparer à tirer.")]
    [SerializeField] private AudioSource alertAudio;
    [Tooltip("Durée du clignotement à partir du début de la préparation du tir, en secondes.")]
    [SerializeField, Min(0.1f)] private float alertDuration = 1.5f;
    [Tooltip("Nombre de clignotements par seconde.")]
    [SerializeField, Min(0.5f)] private float blinkFrequency = 6f;

    private readonly List<MeshRenderer> dots = new List<MeshRenderer>();
    private readonly Dictionary<Component, Blip> blips = new Dictionary<Component, Blip>();
    private readonly List<Component> staleBlips = new List<Component>();
    private MaterialPropertyBlock dotProperties;
    private FishSpawner[] fishSpawners = new FishSpawner[0];
    private SubmarineSpawner[] submarineSpawners = new SubmarineSpawner[0];
    private float nextSpawnerSearch;
    private float lastSweepAngle = float.NaN;
    private int usedDots;

    /// <summary>Dernière détection d'une cible par le balayage : la position est figée jusqu'au passage suivant.</summary>
    private class Blip
    {
        public Vector3 position;
        public float revealTime = float.NegativeInfinity;
        public bool seen;
    }

    private void Awake()
    {
        if (head == null && Camera.main != null)
        {
            head = Camera.main.transform;
        }

        // Un tour de balayage dure exactement le son de sonar : le ping se termine quand la ligne revient en haut
        if (sweepClip != null && matchSweepToClip)
        {
            sweepPeriod = Mathf.Max(0.1f, sweepClip.length * sweepClipMultiplier);
            // Même proportion qu'avant (2,8 s pour 3 s) : l'écho s'éteint juste avant le passage suivant
            blipFadeDuration = sweepPeriod * 0.93f;
        }

        if (dotTemplate != null)
        {
            dotTemplate.gameObject.SetActive(false);
        }
    }

    private void OnEnable() => EnemySubmarine.AttackWarning += OnAttackWarning;

    private void OnDisable() => EnemySubmarine.AttackWarning -= OnAttackWarning;

    private void OnAttackWarning(EnemySubmarine sub)
    {
        if (alertAudio != null && alertAudio.clip != null && HuntGameManager.IsPlaying)
        {
            // Entendue depuis le sous-marin lui-même ; la source du sonar sert de repli (2D)
            if (HuntAudio.Instance != null && sub != null)
            {
                HuntAudio.Instance.PlayAlertAt(alertAudio.clip, alertAudio.volume, sub.transform.position);
            }
            else
            {
                alertAudio.PlayOneShot(alertAudio.clip);
            }
        }
    }

    private void PlaySweepSound()
    {
        // Le sonar est dans le champ de vision du joueur : son 2D, via la source d'alerte (repli : HuntAudio)
        if (alertAudio != null)
        {
            alertAudio.PlayOneShot(sweepClip, sweepVolume);
        }
        else if (HuntAudio.Instance != null && head != null)
        {
            HuntAudio.Instance.PlayAlertAt(sweepClip, sweepVolume, head.position);
        }
    }

    private void LateUpdate()
    {
        if (head == null || display == null)
        {
            return;
        }

        bool visible = HuntGameManager.IsPlaying;
        if (display.activeSelf != visible)
        {
            display.SetActive(visible);
        }

        if (!visible)
        {
            lastSweepAngle = float.NaN;
            blips.Clear();
            return;
        }

        // Ligne de balayage : un tour toutes les « sweepPeriod » secondes, dans le sens horaire.
        // Angle mesuré depuis le haut du sonar, dans le sens horaire.
        float sweepAngle = 360f * Mathf.Repeat(Time.time / sweepPeriod, 1f);
        sweep.localRotation = Quaternion.Euler(0f, 0f, -sweepAngle);
        float sweptArc = float.IsNaN(lastSweepAngle) ? -1f : Mathf.Repeat(sweepAngle - lastSweepAngle, 360f);

        // Un « ping » à chaque début de tour (et dès le premier balayage d'une partie).
        if (sweepClip != null && (float.IsNaN(lastSweepAngle) || sweepAngle < lastSweepAngle))
        {
            PlaySweepSound();
        }

        if (Time.time >= nextSpawnerSearch)
        {
            fishSpawners = FindObjectsByType<FishSpawner>();
            submarineSpawners = FindObjectsByType<SubmarineSpawner>();
            nextSpawnerSearch = Time.time + 1f;
        }

        // Vue de dessus à orientation fixe : l'avant de l'XR Origin (racine de la caméra) pointe vers le haut du sonar.
        Quaternion toSonar = Quaternion.Inverse(Quaternion.LookRotation(FlatForward(head.root), Vector3.up));

        // Le cône tourne avec le regard ; on compense aussi le roulis de la tête pour qu'il reste dans le plan du sonar.
        Vector3 look = toSonar * FlatForward(head);
        float yaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;
        viewCone.localRotation = Quaternion.Euler(0f, 0f, -yaw);
        usedDots = 0;

        foreach (Blip blip in blips.Values)
        {
            blip.seen = false;
        }

        foreach (FishSpawner spawner in fishSpawners)
        {
            if (spawner == null)
            {
                continue;
            }

            foreach (FishSwimmer fish in spawner.AliveFish)
            {
                if (fish != null)
                {
                    Blip blip = UpdateBlip(fish, toSonar, sweptArc, false);
                    PlaceDot(blip.position, toSonar, fishDotSize, fishMaterial, BlipAlpha(blip));
                }
            }
        }

        bool blinkOn = Mathf.Repeat(Time.time * blinkFrequency, 1f) < 0.5f;
        foreach (SubmarineSpawner spawner in submarineSpawners)
        {
            if (spawner == null)
            {
                continue;
            }

            foreach (EnemySubmarine sub in spawner.AliveSubmarines)
            {
                if (sub == null)
                {
                    continue;
                }

                // La préparation d'un tir trahit la position du sous-marin : il est révélé sans attendre le balayage.
                bool warning = Time.time - sub.AimStartTime < alertDuration;
                Blip blip = UpdateBlip(sub, toSonar, sweptArc, warning);
                PlaceDot(blip.position, toSonar, submarineDotSize, warning && blinkOn ? alertMaterial : submarineMaterial, BlipAlpha(blip));
            }
        }

        // Les cibles disparues (détruites, hors du jeu) laissent leur dernier écho s'estomper.
        staleBlips.Clear();
        foreach (KeyValuePair<Component, Blip> entry in blips)
        {
            if (entry.Value.seen)
            {
                continue;
            }

            float alpha = BlipAlpha(entry.Value);
            if (alpha <= 0f)
            {
                staleBlips.Add(entry.Key);
            }
            else
            {
                bool isSubmarine = entry.Key is EnemySubmarine;
                PlaceDot(entry.Value.position, toSonar, isSubmarine ? submarineDotSize : fishDotSize,
                    isSubmarine ? submarineMaterial : fishMaterial, alpha);
            }
        }

        foreach (Component key in staleBlips)
        {
            blips.Remove(key);
        }

        lastSweepAngle = sweepAngle;

        for (int i = usedDots; i < dots.Count; i++)
        {
            if (dots[i].gameObject.activeSelf)
            {
                dots[i].gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Direction avant d'un transform projetée sur le plan horizontal.</summary>
    private static Vector3 FlatForward(Transform t)
    {
        Vector3 forward = t.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f)
        {
            forward = t.up;
            forward.y = 0f;
        }

        return forward.sqrMagnitude < 1e-4f ? Vector3.forward : forward.normalized;
    }

    /// <summary>Révèle la cible (position figée, opacité pleine) si la ligne de balayage vient de passer sur elle.</summary>
    private Blip UpdateBlip(Component target, Quaternion toSonar, float sweptArc, bool forceReveal)
    {
        if (!blips.TryGetValue(target, out Blip blip))
        {
            blip = new Blip();
            blips.Add(target, blip);
        }

        blip.seen = true;
        Vector3 position = target.transform.position;
        Vector3 relative = toSonar * (position - head.position);
        float bearing = Mathf.Atan2(relative.x, relative.z) * Mathf.Rad2Deg;

        // La ligne a parcouru l'arc ]lastSweepAngle, sweepAngle] depuis l'image précédente.
        bool swept = sweptArc >= 0f && Mathf.Repeat(bearing - lastSweepAngle, 360f) <= sweptArc;
        if (swept || forceReveal)
        {
            blip.position = position;
            blip.revealTime = Time.time;
        }

        return blip;
    }

    private float BlipAlpha(Blip blip) => 1f - Mathf.Clamp01((Time.time - blip.revealTime) / blipFadeDuration);

    private void PlaceDot(Vector3 worldPosition, Quaternion toSonar, float size, Material material, float alpha)
    {
        if (alpha <= 0f || material == null || dotTemplate == null)
        {
            return;
        }

        Vector3 relative = toSonar * (worldPosition - head.position);
        Vector2 flat = new Vector2(relative.x, relative.z) / range;
        float maxDistance = 1f - size;
        if (flat.sqrMagnitude > maxDistance * maxDistance)
        {
            flat = flat.normalized * maxDistance; // cible hors de portée : sur le bord
        }

        if (usedDots == dots.Count)
        {
            MeshRenderer clone = Instantiate(dotTemplate, dotsRoot);
            clone.name = "Sonar Dot";
            dots.Add(clone);
        }

        MeshRenderer dot = dots[usedDots++];
        if (!dot.gameObject.activeSelf)
        {
            dot.gameObject.SetActive(true);
        }

        dot.sharedMaterial = material;
        Color color = material.color;
        color.a *= alpha;
        dotProperties ??= new MaterialPropertyBlock();
        dotProperties.SetColor("_BaseColor", color);
        dotProperties.SetColor("_Color", color);
        dot.SetPropertyBlock(dotProperties);
        dot.transform.localPosition = new Vector3(flat.x, flat.y, 0f);
        dot.transform.localScale = Vector3.one * size;
    }
}
