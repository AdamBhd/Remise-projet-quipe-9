using System.Collections;
using UnityEngine;

/// <summary>
/// Monstre marin qui poursuit le sous-marin. Il nage sur place en boucle (Animator) pendant l'attract mode ;
/// pendant l'intro, il se jette en avant puis décroche vers l'arrière et disparaît derrière la caméra.
/// </summary>
public class EscapeMonster : MonoBehaviour
{
    [Tooltip("Sous-marin poursuivi : le monstre reste à sa profondeur")]
    [SerializeField] private EscapeSubmarine target;

    [Tooltip("Position du monstre par rapport au sous-marin pendant la poursuite : sous l'eau, sous le sous-marin qui " +
             "file à la surface")]
    [SerializeField] private Vector3 chaseOffset = new Vector3(0f, -3.6f, -11f);

    [Header("Ondulation")]
    [SerializeField] private float swayAmplitude = 0.35f;
    [SerializeField] private float swayFrequency = 0.35f;

    [Header("Décrochage pendant l'intro")]
    [Tooltip("Élan vers l'avant (m) au début de l'intro, comme pour mordre")]
    [SerializeField] private float lungeDistance = 2.5f;

    [Tooltip("Recul total (m) à la fin de l'intro : le monstre sort du champ par l'arrière")]
    [SerializeField] private float fallBackDistance = 45f;

    private float zShift;
    private float yShift;

    private void LateUpdate()
    {
        if (target == null) return;

        float sway = Mathf.Sin(Time.time * swayFrequency * 2f * Mathf.PI) * swayAmplitude;
        Vector3 anchor = target.transform.localPosition;
        transform.localPosition = new Vector3(anchor.x + chaseOffset.x, anchor.y + chaseOffset.y + sway + yShift, chaseOffset.z + zShift);
    }

    /// <summary>Élan puis décrochage pendant la durée de l'intro ; le monstre est masqué à la fin.</summary>
    public void FallBehind(float duration)
    {
        StopAllCoroutines();
        StartCoroutine(FallBehindRoutine(duration));
    }

    private IEnumerator FallBehindRoutine(float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float u = t / duration;
            // 0 → 30 % : élan vers le sous-marin ; ensuite le monstre perd du terrain de plus en plus vite
            float lunge = Mathf.Sin(Mathf.Clamp01(u / 0.3f) * Mathf.PI * 0.5f) * lungeDistance;
            float drop = Mathf.Pow(Mathf.Clamp01((u - 0.3f) / 0.7f), 2f);
            zShift = lunge * (1f - drop) - fallBackDistance * drop;
            yShift = -4f * drop;
            yield return null;
        }

        zShift = -fallBackDistance;
        gameObject.SetActive(false);
    }
}
