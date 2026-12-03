using UnityEngine;

/// <summary>
/// Animation de la tornade de Sea Wolf Escape (obstacle de surface, EscapeObstacle « emporte le sous-marin ») :
/// l'entonnoir tourne vite sur lui-même et sa base vagabonde légèrement autour de sa place ; les embruns à sa base
/// suivent. La place prise par l'obstacle (son collider, sur l'objet parent) reste fixe : seul le visuel bouge.
/// </summary>
public class EscapeTornado : MonoBehaviour
{
    [Tooltip("Entonnoir, tourné sur lui-même")]
    [SerializeField] private Transform funnel;

    [Tooltip("Rotation, en degrés par seconde (le modèle d'origine tourne à environ 430°/s)")]
    [SerializeField] private float spinSpeed = -260f;

    [Tooltip("Écart de la base autour de sa place, en mètres")]
    [SerializeField] private float wander = 0.35f;

    [SerializeField] private float wanderFrequency = 0.4f;

    private float phase;

    private void Start()
    {
        phase = Random.value * 10f;
    }

    private void Update()
    {
        if (funnel != null) funnel.localRotation *= Quaternion.Euler(0f, spinSpeed * Time.deltaTime, 0f);
        float t = (Time.time + phase) * wanderFrequency * 2f * Mathf.PI;
        transform.localPosition = new Vector3(Mathf.Sin(t) * wander, 0f, Mathf.Sin(t * 0.7f + 1.3f) * wander * 0.6f);
    }
}
