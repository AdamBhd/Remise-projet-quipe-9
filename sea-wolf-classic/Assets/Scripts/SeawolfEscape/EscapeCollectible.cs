using UnityEngine;

/// <summary>
/// Coquillage à ramasser, l'équivalent des pièces de Subway Surfers : placé en file par EscapeObstacleSpawner sur un
/// passage praticable, juste au-dessus de l'eau, il recule avec le décor, tourne sur lui-même et suit les vagues
/// (EscapeOcean) en ondulant doucement. Le sous-marin le ramasse en
/// passant dessus pendant la partie ; il compte alors dans le score de fin (EscapeScore).
/// Collider en trigger sans Rigidbody : le sous-marin (Rigidbody cinématique) le détecte ; les torpilles le traversent.
/// </summary>
public class EscapeCollectible : MonoBehaviour
{
    [Tooltip("Modèle animé (rotation, ondulation), enfant de cet objet")]
    [SerializeField] private Transform model;

    [Tooltip("Rotation autour de l'axe vertical, en degrés par seconde")]
    [SerializeField] private float spinSpeed = 120f;

    [SerializeField] private float bobAmplitude = 0.12f;
    [SerializeField] private float bobFrequency = 0.7f;

    [Tooltip("Distance derrière la caméra où le coquillage est retiré")]
    [SerializeField] private float despawnZ = -20f;

    private float phase;
    private bool collected;

    private void Start()
    {
        // Les coquillages d'une même file n'ondulent pas tous ensemble
        phase = Random.value * Mathf.PI * 2f;
    }

    private void Update()
    {
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (flow != null) transform.position += Vector3.back * (flow.Scroller.Speed * Time.deltaTime);
        if (transform.position.z < despawnZ) Destroy(gameObject);

        if (model == null) return;
        model.localRotation = Quaternion.Euler(0f, spinSpeed * Time.time + phase * Mathf.Rad2Deg, 0f);
        EscapeOcean ocean = EscapeOcean.Active;
        float swell = ocean != null ? ocean.HeightAt(transform.position) - ocean.WaterLevel : 0f;
        model.localPosition = new Vector3(0f, swell + Mathf.Sin(Time.time * bobFrequency * 2f * Mathf.PI + phase) * bobAmplitude, 0f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        EscapeSubmarine submarine = other.GetComponentInParent<EscapeSubmarine>();
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (submarine == null || submarine.Destroyed || flow == null || flow.Current != EscapeGameFlow.State.Playing) return;

        collected = true;
        EscapeScore.AddShell();
        EscapeEffects.Play(EscapeEffects.Kind.ShellCollected, transform.position);
        Destroy(gameObject);
    }
}
