using UnityEngine;

/// <summary>
/// Fait reculer un effet ponctuel avec le décor (gerbe d'eau de l'amerrissage…) : posé sur l'eau, il reste à sa
/// place dans le monde qui défile, comme les obstacles. Ses particules sont simulées en espace local.
/// Avec une part inférieure à 1, l'effet garde une partie de l'élan du sous-marin (embruns projetés vers l'avant) et
/// reste plus longtemps à l'écran.
/// </summary>
public class EscapeDriftWithWorld : MonoBehaviour
{
    [Tooltip("Part de la vitesse de défilement suivie (1 : immobile dans le monde)")]
    [SerializeField, Range(0f, 1f)] private float factor = 1f;

    private void Update()
    {
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (flow != null) transform.position += Vector3.back * (flow.Scroller.Speed * factor * Time.deltaTime);
    }
}
