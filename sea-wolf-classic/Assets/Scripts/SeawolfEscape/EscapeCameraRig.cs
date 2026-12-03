using System.Collections;
using UnityEngine;

/// <summary>
/// Caméra du jeu (rendue sur l'écran du périscope). Trois temps :
/// - attract mode : vue de côté fixe sur la poursuite (pose de « attractView », cadrée sur « attractFocus ») ;
/// - intro : travelling en arc depuis cette vue jusque derrière le sous-marin ;
/// - partie : vue à la 3e personne, au-dessus de l'eau, qui suit le sous-marin dans ses déplacements latéraux.
/// Elle reste à hauteur fixe : elle ne suit ni les vagues ni les plongeons (on voit le sous-marin passer sous l'eau),
/// pour n'ajouter aucun mouvement vertical à l'image ; pendant un plongeon, elle s'incline seulement de quelques degrés
/// vers le bas, en douceur, pour garder le sous-marin dans le cadre. Elle ne monte pas non plus pendant un saut de
/// rampe (le vol reste dans le cadre) ni quand une tornade emporte le sous-marin hors de l'écran, où elle cesse aussi
/// de le suivre de côté. La tête du joueur ne la commande pas.
/// </summary>
public class EscapeCameraRig : MonoBehaviour
{
    [SerializeField] private EscapeSubmarine target;

    [Header("Attract mode")]
    [Tooltip("Pose de la caméra pendant l'attract mode")]
    [SerializeField] private Transform attractView;

    [Tooltip("Point visé pendant l'attract mode (entre le sous-marin et le monstre)")]
    [SerializeField] private Transform attractFocus;

    [Header("Vue à la 3e personne")]
    [Tooltip("Position de la caméra par rapport au sous-marin à la surface (hauteur comptée depuis le niveau de surface, " +
             "même pendant un plongeon)")]
    [SerializeField] private Vector3 followOffset = new Vector3(0f, 3.8f, -12f);

    [Tooltip("Point visé par rapport au sous-marin à la surface")]
    [SerializeField] private Vector3 lookOffset = new Vector3(0f, 0.2f, 18f);

    [Tooltip("Part de la descente du sous-marin suivie par le point visé pendant un plongeon (la caméra s'incline un peu)")]
    [SerializeField, Range(0f, 1f)] private float diveLookFollow = 0.35f;

    [Tooltip("Part du décalage latéral du sous-marin suivie par la caméra (1 = la caméra reste dans son axe)")]
    [SerializeField, Range(0f, 1f)] private float lateralFollow = 0.75f;

    [SerializeField] private float followSharpness = 5f;

    [Header("Travelling")]
    [Tooltip("Écart du point de contrôle de la courbe : plus il est grand, plus la caméra contourne la poursuite")]
    [SerializeField] private float travellingSwing = 6f;

    private bool following;
    private Coroutine intro;
    private float heldX;
    private float heldZ;

    public void ShowAttractView()
    {
        if (intro != null) StopCoroutine(intro);
        following = false;
        if (attractView != null) transform.SetPositionAndRotation(attractView.position, attractView.rotation);
        if (attractFocus != null) transform.LookAt(attractFocus);
    }

    public void PlayIntro(float duration)
    {
        if (intro != null) StopCoroutine(intro);
        intro = StartCoroutine(IntroRoutine(duration));
    }

    private IEnumerator IntroRoutine(float duration)
    {
        following = false;
        Vector3 startPosition = transform.position;
        Vector3 startLook = attractFocus != null ? attractFocus.position : transform.position + transform.forward * 10f;

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float u = Smootherstep(t / duration);
            GetFollowPose(out Vector3 endPosition, out Vector3 endLook);

            // Courbe de Bézier : la caméra contourne la poursuite par l'arrière au lieu de la traverser
            Vector3 control = new Vector3(startPosition.x, Mathf.Max(startPosition.y, endPosition.y) + 1.5f, endPosition.z - travellingSwing);
            Vector3 position = Bezier(startPosition, control, endPosition, u);
            Vector3 look = Vector3.Lerp(startLook, endLook, u);
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position, Vector3.up));
            yield return null;
        }

        following = true;
        intro = null;
    }

    private void LateUpdate()
    {
        if (!following || target == null) return;

        GetFollowPose(out Vector3 position, out Vector3 look);
        float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, position, blend);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look - transform.position, Vector3.up), blend);
    }

    private void GetFollowPose(out Vector3 position, out Vector3 look)
    {
        // Hauteur du niveau de surface, pas celle du sous-marin : la caméra ne plonge pas avec lui
        Vector3 sub = target.transform.position;
        // Emporté par une tornade, le sous-marin tournoie : la caméra ne le suit plus de côté
        if (target.CameraHold)
        {
            sub.x = heldX;
            sub.z = heldZ;
        }
        else
        {
            heldX = sub.x;
            heldZ = sub.z;
        }
        float surfaceY = target.transform.parent != null ? target.transform.parent.TransformPoint(0f, target.LevelHeight(0), 0f).y : target.LevelHeight(0);
        position = new Vector3(sub.x * lateralFollow, surfaceY, sub.z) + followOffset;
        // Seulement vers le bas (plongée) : en saut ou dans la tornade, la caméra ne lève pas les yeux
        look = new Vector3(sub.x, surfaceY + Mathf.Min(0f, sub.y - surfaceY) * diveLookFollow, sub.z) + lookOffset;
    }

    private static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t)
    {
        float s = 1f - t;
        return s * s * a + 2f * s * t * b + t * t * c;
    }

    private static float Smootherstep(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (6f * x - 15f) + 10f);
    }
}
