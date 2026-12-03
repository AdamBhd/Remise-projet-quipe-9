using UnityEngine;

public class ShipBobbing : MonoBehaviour
{
    [Header("bobbin")]
    public float bobSpeed = 1.6f;
    public float bobHeight = 0.12f;

    [Header("Tangage")]
    public float rollSpeed = 1.3f;
    public float rollAngle = 3f;
    public float pitchAngle = 1.2f;

    private Vector3 initialLocalPos;
    private Quaternion initialLocalRot;
    private float timeOffset;

    void Start()
    {
        initialLocalPos = transform.localPosition;
        initialLocalRot = transform.localRotation;
        timeOffset = Random.Range(0f, 10f);
    }

    void Update()
    {
        float t = Time.time + timeOffset;

        float y = initialLocalPos.y + Mathf.Sin(t * bobSpeed) * bobHeight;
        transform.localPosition = new Vector3(initialLocalPos.x, y, initialLocalPos.z);

        float roll = Mathf.Sin(t * rollSpeed) * rollAngle;
        float pitch = Mathf.Cos(t * bobSpeed * 0.8f) * pitchAngle;

        transform.localRotation = initialLocalRot * Quaternion.Euler(pitch, 0f, roll);
    }
}