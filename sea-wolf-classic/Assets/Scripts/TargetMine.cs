using UnityEngine;

public class TargetMine : MonoBehaviour
{
    [SerializeField] private float speed = 3f;
    [SerializeField] private float rightBoundary = 12f;
    [Tooltip("Point de sortie optionnel. S'il est assigné, il remplace rightBoundary.")]
    [SerializeField] private Transform exitPoint;
    private float? configuredExitX;

    public void ConfigureExitPoint(float exitX) => configuredExitX = Mathf.Abs(exitX);

    [Header("Explosion Prefabs")]
    [SerializeField] private GameObject explosionPrefab1;
    [SerializeField] private GameObject explosionPrefab2;
    [SerializeField] private float explosionDuration = 1f;

    void Update()
    {
        transform.Translate(Vector3.right * speed * Time.deltaTime, Space.World);

        float exitX = configuredExitX ?? (exitPoint != null ? Mathf.Abs(exitPoint.position.x) : rightBoundary);
        if (transform.position.x > Mathf.Abs(exitX))
        {
            Destroy(gameObject);
        }
    }

    public void OnHit()
    {
        SpawnExplosion();

        if (SeaWolfAudio.Instance != null)
        {
            SeaWolfAudio.Instance.PlayMineHit();
        }

        Destroy(gameObject);
    }

    private void SpawnExplosion()
    {
        // Choix aléatoire entre les deux prefabs
        GameObject chosenPrefab = (Random.value < 0.5f) ? explosionPrefab1 : explosionPrefab2;

        if (chosenPrefab != null)
        {
            // Instancie le prefab à la position et rotation actuelles de la mine
            GameObject explosionInstance = Instantiate(chosenPrefab, transform.position, transform.rotation);

            // Détruit l'instance après explosionDuration (retire cette ligne si le prefab se détruit déjà tout seul)
            Destroy(explosionInstance, explosionDuration);
        }
    }
}