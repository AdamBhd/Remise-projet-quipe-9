using UnityEngine;

public class SunContinuousMovement : MonoBehaviour
{
    [Header("Référence")]
    [SerializeField] private Light sunLight;

    [Header("Bornes de Rotation (Jour -> Nuit)")]
    [Tooltip("Angle à midi (début de partie, 60s)")]
    [SerializeField] private Vector3 middayRotation = new Vector3(55f, -20f, 0f);

    [Tooltip("Angle au coucher de soleil (vers 20s)")]
    [SerializeField] private Vector3 sunsetRotation = new Vector3(10f, -50f, 0f);

    [Tooltip("Angle la nuit (0s ou fin de partie)")]
    [SerializeField] private Vector3 nightRotation = new Vector3(-15f, -70f, 0f);

    void Reset()
    {
        sunLight = GetComponent<Light>();
    }

    void Update()
    {
        if (GameManagerRemastered.Instance == null || sunLight == null) return;
        if (!GameManagerRemastered.Instance.isPlaying) return;

        float totalTime = GameManagerRemastered.Instance.initialTime;
        float currentTime = GameManagerRemastered.Instance.timeLeft;
        float progress = Mathf.Clamp01(currentTime / totalTime);

        Vector3 currentEuler;

        if (progress > 0.33f)
        {
            float t = Mathf.InverseLerp(1f, 0.33f, progress);
            currentEuler = Vector3.Lerp(middayRotation, sunsetRotation, t);
        }
        else
        {
            float t = Mathf.InverseLerp(0.33f, 0f, progress);
            currentEuler = Vector3.Lerp(sunsetRotation, nightRotation, t);
        }

        sunLight.transform.rotation = Quaternion.Euler(currentEuler);
    }
}