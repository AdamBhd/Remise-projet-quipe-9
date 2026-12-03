using UnityEngine;

/// <summary>
/// Petit panneau de contrôle (temps et score) placé sous le regard du joueur : il suit la tête en lacet
/// (avec un léger retard) mais pas en tangage, et se trouve assez bas pour n'être visible qu'en baissant la tête.
/// Le panneau est toujours orienté face aux yeux.
/// </summary>
public class HuntControlPanel : MonoBehaviour
{
    [Tooltip("Tête du joueur (caméra). Vide : la caméra principale.")]
    [SerializeField] private Transform head;
    [Tooltip("Distance horizontale entre les yeux et le panneau, en mètres.")]
    [SerializeField, Min(0.1f)] private float forwardDistance = 0.4f;
    [Tooltip("Hauteur du panneau sous les yeux, en mètres.")]
    [SerializeField, Min(0f)] private float dropBelowEyes = 0.55f;
    [Tooltip("Vitesse à laquelle le panneau rattrape la direction du regard (plus grand = plus rigide).")]
    [SerializeField, Min(0.1f)] private float followSpeed = 5f;

    private Vector3 smoothedForward;

    private void OnEnable()
    {
        ResolveHead();
        smoothedForward = Vector3.zero; // repositionne immédiatement à la réactivation
        Follow(1f);
    }

    private void LateUpdate() => Follow(1f - Mathf.Exp(-followSpeed * Time.deltaTime));

    private void Follow(float blend)
    {
        if (head == null)
        {
            return;
        }

        Vector3 forward = head.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 1e-4f)
        {
            // Regard vertical : l'avant de la tête est donné par son axe « haut » (vers le bas) ou « bas ».
            forward = head.forward.y < 0f ? head.up : -head.up;
            forward.y = 0f;
        }

        if (forward.sqrMagnitude < 1e-4f)
        {
            return;
        }

        forward.Normalize();
        smoothedForward = smoothedForward.sqrMagnitude < 1e-4f
            ? forward
            : Vector3.Slerp(smoothedForward, forward, blend).normalized;

        Vector3 position = head.position + smoothedForward * forwardDistance + Vector3.down * dropBelowEyes;
        transform.SetPositionAndRotation(position, Quaternion.LookRotation(position - head.position, Vector3.up));
    }

    private void ResolveHead()
    {
        if (head == null && Camera.main != null)
        {
            head = Camera.main.transform;
        }
    }
}
