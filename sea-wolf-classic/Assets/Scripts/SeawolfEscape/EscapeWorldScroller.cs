using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Défilement du monde vers le joueur : le sous-marin reste en place et tout le reste recule le long de -Z
/// pour simuler son avancée. Fait défiler la texture du fond marin, recycle les éléments de décor
/// (rochers) devant le sous-marin et entraîne les particules en suspension. Les obstacles et les coquillages suivent
/// la même vitesse ; la mer (EscapeOcean) et les nuages du ciel lisent la distance parcourue (Distance, _EscapeScroll).
/// </summary>
public class EscapeWorldScroller : MonoBehaviour
{
    [Header("Fond marin")]
    [SerializeField] private Renderer seabed;
    [Tooltip("Sens de défilement de la texture selon l'orientation des UV du sol (1 ou -1)")]
    [SerializeField] private float seabedUvDirection = -1f;

    [Header("Décor recyclé")]
    [Tooltip("Éléments de décor qui défilent ; repassés devant quand ils sortent derrière la caméra")]
    [SerializeField] private List<Transform> decor = new List<Transform>();
    [SerializeField] private float recycleBehindZ = -25f;
    [SerializeField] private float spawnAheadZ = 140f;

    [Header("Particules entraînées (plancton, bulles)")]
    [Tooltip("Systèmes en espace monde dont les particules reculent avec le décor")]
    [SerializeField] private List<ParticleSystem> drifting = new List<ParticleSystem>();

    private static readonly int ScrollId = Shader.PropertyToID("_EscapeScroll");

    private Material seabedMaterial;
    private float seabedTileLength = 1f;
    private float seabedOffset;
    private Coroutine ramp;

    /// <summary>Vitesse d'avancée du sous-marin, en m/s.</summary>
    public float Speed { get; set; }

    /// <summary>Distance parcourue depuis le début de la scène, en mètres.</summary>
    public float Distance { get; private set; }

    private void Awake()
    {
        // Instance propre à la scène : le décalage de texture ne modifie pas le matériau du projet
        if (seabed != null)
        {
            seabedMaterial = seabed.material;
            // Longueur de sol couverte par une répétition de la texture
            seabedTileLength = seabed.bounds.size.z / Mathf.Max(0.01f, seabedMaterial.GetTextureScale("_BaseMap").y);
        }
    }

    /// <summary>Change progressivement de vitesse.</summary>
    public void RampTo(float speed, float duration)
    {
        if (ramp != null) StopCoroutine(ramp);
        ramp = StartCoroutine(RampRoutine(speed, duration));
    }

    private IEnumerator RampRoutine(float target, float duration)
    {
        float start = Speed;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float u = t / duration;
            Speed = Mathf.Lerp(start, target, u * u * (3f - 2f * u));
            yield return null;
        }
        Speed = target;
        ramp = null;
    }

    private void Update()
    {
        float step = Speed * Time.deltaTime;
        Distance += step;
        Shader.SetGlobalFloat(ScrollId, Distance);

        if (seabedMaterial != null)
        {
            seabedOffset = Mathf.Repeat(seabedOffset + step / seabedTileLength, 1f);
            seabedMaterial.SetTextureOffset("_BaseMap", new Vector2(0f, seabedUvDirection * seabedOffset));
        }

        float span = spawnAheadZ - recycleBehindZ;
        foreach (Transform item in decor)
        {
            if (item == null) continue;
            Vector3 p = item.localPosition;
            p.z -= step;
            if (p.z < recycleBehindZ) p.z += span;
            item.localPosition = p;
        }

        foreach (ParticleSystem system in drifting)
        {
            if (system == null) continue;
            // Les trois axes doivent garder le même mode de courbe (constante ou entre deux constantes)
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.z = velocity.x.mode == ParticleSystemCurveMode.TwoConstants
                ? new ParticleSystem.MinMaxCurve(-Speed, -Speed)
                : new ParticleSystem.MinMaxCurve(-Speed);
        }
    }
}
