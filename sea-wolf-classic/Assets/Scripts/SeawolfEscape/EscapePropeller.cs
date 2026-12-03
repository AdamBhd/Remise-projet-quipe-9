using UnityEngine;

/// <summary>
/// Fait tourner l'hélice d'un sous-marin, à une vitesse liée à celle du sous-marin (défilement du décor) : lente dans
/// l'attract mode, rapide en partie, elle ralentit à la fin de la partie.
/// L'hélice tourne autour de son arbre : le pivot est placé au centre du moyeu et son axe Z local suit l'arbre ;
/// les pièces de l'hélice en sont les enfants.
/// </summary>
public class EscapePropeller : MonoBehaviour
{
    [Tooltip("Pivot de l'hélice, au centre du moyeu, axe Z local le long de l'arbre ; les pales en sont les enfants")]
    [SerializeField] private Transform pivot;

    [Tooltip("Sens de rotation (1 ou -1)")]
    [SerializeField] private float direction = 1f;

    [Tooltip("Tours par seconde à l'arrêt (le moteur tourne au ralenti)")]
    [SerializeField] private float idleTurnsPerSecond = 0.5f;

    [Tooltip("Tours par seconde gagnés par m/s de vitesse")]
    [SerializeField] private float turnsPerSpeed = 0.13f;

    [Tooltip("Vitesse de rotation maximale (au-delà, l'œil voit les pales tourner à l'envers)")]
    [SerializeField] private float maxTurnsPerSecond = 3.6f;

    [Tooltip("Temps pour changer de régime, en secondes")]
    [SerializeField] private float responseTime = 0.5f;

    private float turnsPerSecond;
    private float acceleration;

    private void Update()
    {
        if (pivot == null) return;

        EscapeGameFlow flow = EscapeGameFlow.Instance;
        float speed = flow != null ? flow.Scroller.Speed : 0f;
        float target = Mathf.Min(maxTurnsPerSecond, idleTurnsPerSecond + turnsPerSpeed * speed);
        turnsPerSecond = Mathf.SmoothDamp(turnsPerSecond, target, ref acceleration, responseTime);
        pivot.Rotate(Vector3.forward, direction * turnsPerSecond * 360f * Time.deltaTime, Space.Self);
    }
}
