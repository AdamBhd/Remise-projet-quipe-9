using UnityEngine;

public class BirdFlock : MonoBehaviour
{
    [Header("Vol")]
    [SerializeField] private float speed = 8f;
    [SerializeField] private float bobAmplitude = 0.5f;
    [SerializeField] private float bobFrequency = 1.2f;
    [SerializeField] private float despawnLimitX = 140f;

    private Vector3 direction = Vector3.right;
    private float initialY;
    private float timeOffset;

    public void Setup(Vector3 moveDir, float flightSpeed)
    {
        direction = moveDir.normalized;
        speed = flightSpeed;

        // Oriente le modèle dans le sens du vol
        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    void Start()
    {
        initialY = transform.position.y;
        timeOffset = Random.Range(0f, 10f);
    }

    void Update()
    {
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;

        // Déplacement horizontal
        transform.position += direction * speed * Time.deltaTime;

        // Légère ondulation verticale naturelle du vol
        float wave = Mathf.Sin((Time.time + timeOffset) * bobFrequency) * bobAmplitude;
        Vector3 pos = transform.position;
        pos.y = initialY + wave;
        transform.position = pos;

        // Destruction dès que la volée sort de la vue
        if (Mathf.Abs(transform.position.x) > despawnLimitX)
        {
            Destroy(gameObject);
        }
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