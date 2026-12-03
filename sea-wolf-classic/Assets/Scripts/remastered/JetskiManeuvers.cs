using UnityEngine;

/// <summary>
/// Navigation dynamique d'un jetski (exigence 3.3.2.13) : accélérations soudaines et écarts de trajectoire
/// (virage brusque en profondeur, puis retour), avec inclinaison du jetski dans les virages.
/// Ajouté par ShipSpawnerRemastered au spawn ; travaille avec le Target du jetski.
/// </summary>
public class JetskiManeuvers : MonoBehaviour
{
    [Header("Montée en vitesse au spawn")]
    [Tooltip("Vitesse finale / vitesse de départ (fixé par ShipSpawnerRemastered)")]
    public float rampSpeedRatio = 1f;
    public float rampDuration = 2f;

    [Header("Accélérations")]
    public float burstMultiplier = 1.7f;
    public float burstDuration = 0.8f;
    public Vector2 burstInterval = new Vector2(1.2f, 3f);

    [Header("Écarts de trajectoire")]
    [Tooltip("Amplitude maximale de l'écart en profondeur (Z)")]
    public float swerveDistance = 1.2f;
    [Tooltip("Vitesse latérale pendant l'écart")]
    public float swerveSpeed = 5f;
    public Vector2 swerveInterval = new Vector2(1f, 2.5f);
    public float swerveTilt = 18f;

    private Target target;
    private float speedFactor = 1f;
    private float rampElapsed;
    private float burstEnd;
    private float nextBurst;
    private float nextSwerve;
    private float baseZ;
    private float targetOffset;
    private float offset;
    private float baseYaw;
    private bool initialized;

    private void Start()
    {
        target = GetComponentInChildren<Target>();
        baseZ = transform.position.z;
        baseYaw = transform.eulerAngles.y;
        nextBurst = Time.time + Random.Range(burstInterval.x, burstInterval.y);
        nextSwerve = Time.time + Random.Range(swerveInterval.x, swerveInterval.y);
        initialized = true;
    }

    private void Update()
    {
        if (!initialized || target == null) return;
        if (GameManagerRemastered.Instance != null && !GameManagerRemastered.Instance.isPlaying) return;

        float now = Time.time;

        // Montée progressive de la vitesse de départ vers la vitesse de croisière
        rampElapsed += Time.deltaTime;
        float ramp = Mathf.Lerp(1f, rampSpeedRatio, rampElapsed / Mathf.Max(rampDuration, 0.0001f));

        // Accélération brusque, puis retour à la vitesse normale (on module la vitesse du Target par ratio
        // pour ne pas écraser le changement de vitesse à l'impact)
        if (now >= burstEnd && now >= nextBurst)
        {
            burstEnd = now + burstDuration;
            nextBurst = burstEnd + Random.Range(burstInterval.x, burstInterval.y);
        }
        float wantedFactor = ramp * (now < burstEnd ? burstMultiplier : 1f);
        if (!Mathf.Approximately(wantedFactor, speedFactor))
        {
            target.speed *= wantedFactor / speedFactor;
            speedFactor = wantedFactor;
        }

        // Écart soudain : nouveau décalage en profondeur tiré au hasard, rejoint rapidement
        if (now >= nextSwerve)
        {
            nextSwerve = now + Random.Range(swerveInterval.x, swerveInterval.y);
            float side = Random.value < 0.5f ? -1f : 1f;
            targetOffset = Mathf.Abs(targetOffset) > 0.01f && Random.value < 0.4f ? 0f : side * Random.Range(0.5f, 1f) * swerveDistance;
        }

        float previous = offset;
        offset = Mathf.MoveTowards(offset, targetOffset, swerveSpeed * Time.deltaTime);
        Vector3 p = transform.position;
        p.z += offset - previous;
        transform.position = p;

        // Le jetski s'incline vers la direction du virage
        float lateralVelocity = (offset - previous) / Mathf.Max(Time.deltaTime, 0.0001f);
        float yaw = baseYaw + Mathf.Clamp(lateralVelocity / swerveSpeed, -1f, 1f) * swerveTilt;
        Vector3 e = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(e.x, yaw, e.z);
    }
}
