using UnityEngine;

public class ShipNightAura : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private MeshRenderer shipRenderer;
    [SerializeField] private Material auraMaterial;

    private Material baseMaterial;
    private bool isAuraActive = false;

    void Awake()
    {
        if (shipRenderer == null)
            shipRenderer = GetComponentInChildren<MeshRenderer>();

        if (shipRenderer != null && shipRenderer.sharedMaterials.Length > 0)
        {
            baseMaterial = shipRenderer.sharedMaterials[0];
        }
    }

    void Start()
    {
        UpdateAuraState(true);
    }

    void Update()
    {
        UpdateAuraState(false);
    }

    private void UpdateAuraState(bool forceUpdate)
    {
        if (GameManagerRemastered.Instance == null || shipRenderer == null || auraMaterial == null)
            return;

        bool shouldBeActive = (GameManagerRemastered.Instance.currentPhase == 3);

        if (shouldBeActive != isAuraActive || forceUpdate)
        {
            isAuraActive = shouldBeActive;

            if (isAuraActive)
            {
                shipRenderer.materials = new Material[] { baseMaterial, auraMaterial };
            }
            else
            {
                shipRenderer.materials = new Material[] { baseMaterial };
            }
        }
    }
}