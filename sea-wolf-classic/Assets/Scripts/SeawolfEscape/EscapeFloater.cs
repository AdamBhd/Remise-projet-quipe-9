using UnityEngine;

/// <summary>
/// Fait flotter un objet sur les vagues de la mer (EscapeOcean) : il monte et descend avec l'eau et s'incline selon la
/// pente de la houle (bateaux, mines flottantes). À placer sur le modèle, enfant de l'objet qui porte les colliders :
/// seul le visuel bouge, la place prise par l'obstacle reste fixe.
/// </summary>
public class EscapeFloater : MonoBehaviour
{
    [Tooltip("Part du mouvement vertical des vagues suivie (un gros bateau en suit moins)")]
    [SerializeField, Range(0f, 1.5f)] private float follow = 0.8f;

    [Tooltip("Inclinaison, en degrés par unité de pente de l'eau")]
    [SerializeField] private float tilt = 22f;

    [Tooltip("Demi-longueur sur laquelle la pente est mesurée, en mètres (environ la demi-longueur de la coque)")]
    [SerializeField] private float span = 3f;

    [Tooltip("Temps de lissage, en secondes : un objet lourd réagit plus lentement")]
    [SerializeField] private float smoothTime = 0.25f;

    private Vector3 baseLocalPosition;
    private Quaternion baseLocalRotation;
    private float lift;
    private float liftVelocity;
    private Vector2 slope;
    private Vector2 slopeVelocity;

    private void Awake()
    {
        baseLocalPosition = transform.localPosition;
        baseLocalRotation = transform.localRotation;
    }

    private void LateUpdate()
    {
        EscapeOcean ocean = EscapeOcean.Active;
        if (ocean == null) return;

        Vector3 anchor = transform.parent != null ? transform.parent.TransformPoint(baseLocalPosition) : baseLocalPosition;
        float targetLift = (ocean.HeightAt(anchor) - ocean.WaterLevel) * follow;
        lift = Mathf.SmoothDamp(lift, targetLift, ref liftVelocity, smoothTime);
        slope = Vector2.SmoothDamp(slope, ocean.SlopeAt(anchor, span), ref slopeVelocity, smoothTime);

        // Pente en repère monde (x : roulis, z : tangage), appliquée avant l'orientation propre du modèle
        Quaternion swell = Quaternion.Euler(-slope.y * tilt, 0f, -slope.x * tilt);
        Quaternion parentRotation = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
        transform.SetPositionAndRotation(anchor + Vector3.up * lift, swell * parentRotation * baseLocalRotation);
    }
}
