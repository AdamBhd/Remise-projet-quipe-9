using UnityEngine;
using System.Collections.Generic;

public class MultiMeshBoatAura : MonoBehaviour
{
    [Header("Matériau de lueur nocturne")]
    [SerializeField] private Material auraMaterial;

    private class MeshData
    {
        public MeshRenderer renderer;
        public Material[] originalMaterials;
        public Material[] auraMaterials;
    }

    private List<MeshData> meshDataList = new List<MeshData>();
    private bool isAuraActive = false;
    private bool isEnemyTorpedo;

    void Awake()
    {
        // Torpille ennemie : surbrillance rouge permanente, même de jour (elle est difficile à voir)
        isEnemyTorpedo = GetComponent<EnemyTorpedo>() != null;

        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>();

        foreach (var rend in renderers)
        {
            if (rend == null) continue;

            if (rend.GetComponent<ParticleSystem>() != null) continue;

            Material[] originals = rend.sharedMaterials;
            if (originals == null || originals.Length == 0) continue;

            Material[] withAura = new Material[originals.Length + 1];
            for (int i = 0; i < originals.Length; i++)
            {
                withAura[i] = originals[i];
            }
            withAura[withAura.Length - 1] = auraMaterial;

            meshDataList.Add(new MeshData
            {
                renderer = rend,
                originalMaterials = originals,
                auraMaterials = withAura
            });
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
        if (GameManagerRemastered.Instance == null || auraMaterial == null) return;

        bool shouldBeActive = isEnemyTorpedo || GameManagerRemastered.Instance.currentPhase == 3;

        if (shouldBeActive != isAuraActive || forceUpdate)
        {
            isAuraActive = shouldBeActive;

            for (int i = 0; i < meshDataList.Count; i++)
            {
                var data = meshDataList[i];
                if (data.renderer != null)
                {
                    data.renderer.materials = isAuraActive ? data.auraMaterials : data.originalMaterials;
                }
            }
        }
    }
}