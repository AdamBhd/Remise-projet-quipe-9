using UnityEngine;

/// <summary>
/// Torpille du sous-marin : lancée sous la coque (point de départ caché par le sous-marin), elle remonte
/// en quelques mètres au niveau du sous-marin (surface ou fond du plongeon) puis file droit devant.
/// Elle détruit les mines et explose contre les autres obstacles (bateaux, ancien sous-marin, anguille) sans les
/// abîmer ; elle traverse les tornades.
/// Collider en trigger et Rigidbody cinématique sur le prefab : les obstacles sont détectés par OnTriggerEnter.
/// </summary>
public class EscapeTorpedo : MonoBehaviour
{
    [Tooltip("Vitesse d'avancée, en m/s")]
    [SerializeField] private float speed = 32f;

    [Tooltip("Distance parcourue pour remonter de la sortie sous la coque à la hauteur du sous-marin")]
    [SerializeField] private float riseDistance = 6f;

    [Tooltip("Distance après laquelle la torpille est détruite")]
    [SerializeField] private float range = 140f;

    private float startY;
    private float cruiseY;
    private float travelled;
    private bool exploded;

    /// <summary>Hauteur de croisière : celle du niveau du sous-marin au moment du tir.</summary>
    public void Launch(float cruiseHeight)
    {
        startY = transform.position.y;
        cruiseY = cruiseHeight;
        travelled = 0f;
        transform.rotation = Quaternion.identity;
    }

    private void Update()
    {
        travelled += speed * Time.deltaTime;

        // Remontée en douceur (ease-out) puis trajectoire rectiligne à la hauteur du sous-marin
        float u = Mathf.Clamp01(travelled / Mathf.Max(0.01f, riseDistance));
        float y = Mathf.Lerp(startY, cruiseY, 1f - (1f - u) * (1f - u));
        Vector3 p = transform.position;
        float forward = speed * Time.deltaTime;
        transform.position = new Vector3(p.x, y, p.z + forward);

        if (travelled >= range) Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        EscapeObstacle obstacle = other.GetComponentInParent<EscapeObstacle>();
        // Le sous-marin, les autres torpilles, les bonus et les tornades (du vent) sont traversés
        if (exploded || obstacle == null || !obstacle.StopsTorpedoes) return;
        exploded = true;

        // Une mine explose avec la torpille ; contre un bateau ou l'ancien sous-marin, seule la torpille explose
        if (!obstacle.HitByTorpedo()) EscapeEffects.Play(EscapeEffects.Kind.TorpedoImpact, transform.position);
        Destroy(gameObject);
    }
}
