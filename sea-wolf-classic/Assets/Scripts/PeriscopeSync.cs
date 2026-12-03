using UnityEngine;

public class PeriscopeSync : MonoBehaviour
{
    [Header("Références")]
    public Transform playerCamera;   // Glisser la Main Camera du XR Origin
    public Transform reticle2D;       // Glisser le GameObject du réticule 2D

    [Header("Limites de visée")]
    public float maxAngle = 40f;      // Angle max à gauche et à droite (degrés)
    public float reticleRangeX = 8f;  // Déplacement horizontal max dans ton jeu 2D

    void Start()
    {
        // Dans le périscope, la caméra de cette scène est remplacée par celle de l'hôte
        playerCamera = PeriscopeView.ResolveHead(playerCamera);
    }

    void Update()
    {
        if (playerCamera == null || reticle2D == null) return;

        // Récupérer l'angle horizontal (Yaw)
        float angleY = playerCamera.eulerAngles.y;
        if (angleY > 180f) angleY -= 360f; // Ramène entre -180° et +180°

        // Normaliser entre -1 (gauche) et +1 (droite)
        float normalized = Mathf.Clamp(angleY / maxAngle, -1f, 1f);

        // Appliquer sur la position X du réticule 2D
        Vector3 pos = reticle2D.localPosition;
        pos.x = normalized * reticleRangeX;
        reticle2D.localPosition = pos;
    }
}