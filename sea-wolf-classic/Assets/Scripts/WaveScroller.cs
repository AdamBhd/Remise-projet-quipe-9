using UnityEngine;

public class WaveScroller : MonoBehaviour
{
    [Header("Paramètres du clapotis")]
    [Tooltip("Vitesse de défilement horizontal")]
    [SerializeField] private float scrollSpeed = 0.5f;

    [Tooltip("Effet arcade rétro : mouvement saccadé / binaire si coché")]
    [SerializeField] private bool retroChopMode = false;
    [SerializeField] private float snapInterval = 0.05f; // fréquence du saut en mode rétro
    [SerializeField] private float[] xSteps = new float[] { 1f, 2f, 3f, 4f, 5f };
    private int currentStep = 0;
    private SpriteRenderer spriteRenderer;
    private float timer;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    void Update()
    {
        if (retroChopMode)
{
            // Style arcade saccadé en 5 temps
            timer += Time.deltaTime;
            if (timer >= snapInterval)
            {
                timer = 0f;

                // Passe à l'étape suivante (boucle de 0 à 4)
                currentStep = (currentStep + 1) % xSteps.Length;

                // Applique le décalage correspondant
                transform.localPosition = new Vector3(
                    xSteps[currentStep],
                    transform.localPosition.y,
                    transform.localPosition.z
                );
            }
        }
        else
        {
            // Défilement continu fluide
            Vector2 currentSize = spriteRenderer.size;
            // En mode Tiled, faire défiler la position ou utiliser Material.mainTextureOffset
            // L'astuce la plus propre sans instancier de matériau :
            transform.Translate(Vector3.right * scrollSpeed * Time.deltaTime, Space.World);

            // Si le bandeau a trop bougé, on le réinitialise d'un motif
            if (Mathf.Abs(transform.position.x) > 2f)
            {
                transform.position = new Vector3(0f, transform.position.y, transform.position.z);
            }
        }
    }
}