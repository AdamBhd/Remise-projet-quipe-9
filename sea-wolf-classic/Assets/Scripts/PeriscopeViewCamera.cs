using UnityEngine;

public class PeriscopeViewCamera : MonoBehaviour
{
    [Header("XR tracking")]
    [SerializeField] private Transform xrCamera;
    [SerializeField] private float maxHeadYaw = 40f;

    [Header("Horizontal HUD movement")]
    [SerializeField] private float maxHorizontalOffset = 2.5f;
    [SerializeField] private bool invertYaw;

    private float baseHeadYaw;
    private Vector3 basePosition;

    private void Start()
    {
        // Résolu au Start : dans le périscope, la caméra de cette scène est remplacée par celle de l'hôte
        xrCamera = PeriscopeView.ResolveHead(xrCamera);
        baseHeadYaw = xrCamera != null ? xrCamera.eulerAngles.y : 0f;
        basePosition = transform.localPosition;
    }

    private void LateUpdate()
    {
        if (xrCamera == null) return;

        // Dans le périscope, la course suit celle de la fenêtre de la lunette : même butée dans tous les jeux
        float normalizedYaw;
        if (PeriscopeLens.Active != null)
        {
            normalizedYaw = PeriscopeLens.Active.Aim;
        }
        else
        {
            float yawDelta = Mathf.DeltaAngle(baseHeadYaw, xrCamera.eulerAngles.y);
            normalizedYaw = Mathf.Clamp(yawDelta / Mathf.Max(0.01f, maxHeadYaw), -1f, 1f);
        }
        if (invertYaw) normalizedYaw = -normalizedYaw;

        Vector3 position = basePosition;
        position.x += normalizedYaw * maxHorizontalOffset;
        transform.localPosition = position;
    }
}