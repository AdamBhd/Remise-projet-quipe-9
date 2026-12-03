using UnityEngine;

public class Torpedo3D : MonoBehaviour
{
    [SerializeField] private float speed = 30f;
    [SerializeField] private float maxDistance = 180f;

    private Vector3 initialPosition;
    private bool hasHit = false;

    void Start()
    {
        initialPosition = transform.position;
    }

    void Update()
    {
        transform.position += speed * Time.deltaTime * transform.forward;

        if (Vector3.Distance(initialPosition, transform.position) >= maxDistance)
        {
            if (!hasHit && GameManagerRemastered.Instance != null)
            {
                GameManagerRemastered.Instance.ResetCombo();
                GameManagerRemastered.Instance.ResetClipCombo();
            }
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasHit) return;

        if (other.CompareTag("ShipTarget") || other.CompareTag("Enemy") || other.transform.root.CompareTag("ShipTarget"))
        {
            hasHit = true;

            if (GameManagerRemastered.Instance != null)
            {
                GameManagerRemastered.Instance.RegisterHit();
            }

            other.SendMessageUpwards("TakeDamage", 1, SendMessageOptions.DontRequireReceiver);

            Destroy(gameObject);
        }
    }
}