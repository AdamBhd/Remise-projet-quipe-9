using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Cible pouvant être détruite par une torpille du joueur (sous-marins, missiles ennemis, poissons).
/// Les modèles n'ont pas de collider : la touche est testée par rayon contre leur boîte englobante.
/// </summary>
public interface ITorpedoTarget
{
    /// <summary>Distance le long du rayon jusqu'à la cible, si elle est touchée avant maxDistance.</summary>
    bool TryIntersect(Ray ray, float maxDistance, float margin, out float distance);

    /// <summary>Appelé quand une torpille touche la cible.</summary>
    void OnTorpedoHit();
}

/// <summary>
/// Ajouté à chaque torpille tirée : teste à chaque frame le trajet parcouru contre toutes les cibles
/// enregistrées, détruit la cible touchée la plus proche et la torpille.
/// </summary>
public class TorpedoImpact : MonoBehaviour
{
    private static readonly List<ITorpedoTarget> targets = new List<ITorpedoTarget>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => targets.Clear();

    public static void Register(ITorpedoTarget target)
    {
        if (!targets.Contains(target))
        {
            targets.Add(target);
        }
    }

    public static void Unregister(ITorpedoTarget target) => targets.Remove(target);

    [Tooltip("Marge ajoutée autour des cibles pour la détection de touche, en mètres.")]
    [SerializeField, Min(0f)] private float hitMargin = 0.2f;

    private Vector3 previousPosition;

    private void Start()
    {
        previousPosition = transform.position;
    }

    private void LateUpdate()
    {
        Vector3 current = transform.position;
        Vector3 segment = current - previousPosition;
        float length = segment.magnitude;
        Vector3 from = previousPosition;
        previousPosition = current;
        if (length < 1e-5f)
        {
            return;
        }

        Ray ray = new Ray(from, segment / length);
        ITorpedoTarget hit = null;
        float best = float.MaxValue;
        for (int i = targets.Count - 1; i >= 0; i--)
        {
            ITorpedoTarget target = targets[i];
            if (target == null || (target is Object obj && obj == null))
            {
                targets.RemoveAt(i);
                continue;
            }

            if (target.TryIntersect(ray, length, hitMargin, out float d) && d < best)
            {
                best = d;
                hit = target;
            }
        }

        if (hit == null)
        {
            return;
        }

        hit.OnTorpedoHit();
        Destroy(gameObject);
    }
}
