using UnityEngine;

public class EnemyTorpedo : MonoBehaviour
{
    [Header("Paramètres")]
    public float speed = 15f;
    public int pointsIfDestroyed = 5;

    [Header("Effets Visuels d'impact")]
    [SerializeField] GameObject destroyTorpedoVfx;

    private Vector3 targetPosition;

    void Start()
    {
        if (RemasteredAudio.Instance != null)
        {
            RemasteredAudio.Instance.PlayEnemyTorpedo();
        }

        Transform player = PeriscopeController.PlayerView != null ? PeriscopeController.PlayerView : Camera.main != null ? Camera.main.transform : null;
        if (player != null)
            targetPosition = new Vector3(player.position.x, 0f, player.position.z);
        else
            targetPosition = Vector3.zero;

        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f;

        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    void Update()
    {
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;

        transform.position = Vector3.MoveTowards(transform.position, targetPosition, speed * Time.deltaTime);

        if (Vector3.Distance(transform.position, targetPosition) <= 1.2f)
        {
            if (GameManagerRemastered.Instance != null)
                GameManagerRemastered.Instance.LoseLife();

            Destroy(gameObject);
        }
    }

    public void TakeDamage(int dmg)
    {
        if (GameManagerRemastered.Instance != null)
            GameManagerRemastered.Instance.AddScore(pointsIfDestroyed);

        if (destroyTorpedoVfx != null)
        {
            Instantiate(destroyTorpedoVfx, transform.position, Quaternion.identity);
        }

        Destroy(gameObject);
    }

    void OnEnable()
    {
        GameManagerRemastered.OnGameReset += HandleGameReset;
    }

    void OnDisable()
    {
        GameManagerRemastered.OnGameReset -= HandleGameReset;
    }

    private void HandleGameReset()
    {
        Destroy(gameObject);
    }
}