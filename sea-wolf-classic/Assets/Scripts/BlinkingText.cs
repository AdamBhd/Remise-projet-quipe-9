using System.Collections;
using UnityEngine;
using TMPro; // Retirez cette ligne si vous utilisez l'UI classique UnityEngine.UI

public class BlinkingText : MonoBehaviour
{
    [SerializeField] private TMP_Text targetText; // Ou "Text" pour l'UI classique
    [SerializeField] private float blinkInterval = 0.5f; // Durée en secondes

    private Coroutine blinkCoroutine;

    private void Awake()
    {
        if (targetText == null)
            targetText = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        // Démarre le clignotement dès que le GameObject (ou le Canvas) est activé
        blinkCoroutine = StartCoroutine(BlinkRoutine());
    }

    private void OnDisable()
    {
        // Stoppe la coroutine proprement et réactive le texte pour la prochaine fois
        if (blinkCoroutine != null)
            StopCoroutine(blinkCoroutine);

        if (targetText != null)
            targetText.enabled = true;
    }

    private IEnumerator BlinkRoutine()
    {
        while (true)
        {
            targetText.enabled = !targetText.enabled;
            yield return new WaitForSeconds(blinkInterval);
        }
    }
}