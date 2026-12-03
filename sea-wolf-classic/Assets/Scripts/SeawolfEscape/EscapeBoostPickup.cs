using UnityEngine;

/// <summary>
/// Bidon d'huile de Sea Wolf Escape (bonus), posé par EscapeObstacleSpawner juste au-dessus de l'eau, sur un passage
/// praticable. Il recule avec le décor, tourne sur lui-même et flotte sur les vagues. Ramassé par le sous-marin, il
/// déclenche la fusée (EscapeSubmarine.StartRocket) : le sous-marin file tout droit à toute vitesse, entouré de feu, en
/// pulvérisant tout sur son passage.
/// Collider en trigger sans Rigidbody : le sous-marin (Rigidbody cinématique) le détecte ; les torpilles le traversent.
/// </summary>
public class EscapeBoostPickup : MonoBehaviour
{
    [Tooltip("Modèle animé (rotation, flottaison), enfant de cet objet")]
    [SerializeField] private Transform model;

    [Tooltip("Rotation autour de l'axe vertical, en degrés par seconde")]
    [SerializeField] private float spinSpeed = 90f;

    [SerializeField] private float bobAmplitude = 0.15f;
    [SerializeField] private float bobFrequency = 0.6f;

    [Tooltip("Distance derrière la caméra où le bidon est retiré")]
    [SerializeField] private float despawnZ = -20f;

    private bool collected;

    private void Update()
    {
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (flow != null) transform.position += Vector3.back * (flow.Scroller.Speed * Time.deltaTime);
        if (transform.position.z < despawnZ) Destroy(gameObject);

        if (model == null) return;
        model.localRotation = Quaternion.Euler(0f, spinSpeed * Time.time, Mathf.Sin(Time.time * 1.3f) * 8f);
        EscapeOcean ocean = EscapeOcean.Active;
        float swell = ocean != null ? ocean.HeightAt(transform.position) - ocean.WaterLevel : 0f;
        model.localPosition = new Vector3(0f, swell + Mathf.Sin(Time.time * bobFrequency * 2f * Mathf.PI) * bobAmplitude, 0f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (collected) return;
        EscapeSubmarine submarine = other.GetComponentInParent<EscapeSubmarine>();
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (submarine == null || submarine.Destroyed || flow == null || flow.Current != EscapeGameFlow.State.Playing) return;
        if (submarine.CurrentMode != EscapeSubmarine.Mode.Normal) return;

        collected = true;
        submarine.StartRocket();
        Destroy(gameObject);
    }
}
