using UnityEngine;
using TMPro;

public class FloatingScore : MonoBehaviour
{
    [SerializeField] private TextMeshPro textMesh;
    [SerializeField] private float lifetime = 1f;

    public void Setup(int score)
    {
        if (textMesh != null)
        {
            textMesh.text = $"+{score}";
        }

        // Détruit automatiquement le texte après la durée définie
        Destroy(gameObject, lifetime);
    }

}