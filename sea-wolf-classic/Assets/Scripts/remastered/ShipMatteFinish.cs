using UnityEngine;

/// <summary>
/// Retire les reflets des bateaux de Sea Wolf Remastered. Les matériaux glTF importés ont une rugosité de 0 (effet miroir :
/// reflet du ciel et éclats du soleil sur toute la coque). On force une surface mate par MaterialPropertyBlock, sans dupliquer
/// les matériaux (ceux du porte-avions sont 122, en copier un par pièce coûterait de la mémoire).
/// </summary>
public class ShipMatteFinish : MonoBehaviour
{
    private const string RoughnessName = "roughnessFactor";
    private const string MetallicName = "metallicFactor";

    [Tooltip("Rugosité minimale imposée (1 = totalement mat)")]
    [SerializeField, Range(0f, 1f)] private float minRoughness = 0.9f;

    [Tooltip("Métallicité maximale imposée (le métal ne reflète que le ciel)")]
    [SerializeField, Range(0f, 1f)] private float maxMetallic = 0f;

    private static readonly int RoughnessId = Shader.PropertyToID(RoughnessName);
    private static readonly int MetallicId = Shader.PropertyToID(MetallicName);

    private void Awake()
    {
        var block = new MaterialPropertyBlock();
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null) continue;
                bool hasRoughness = material.HasProperty(RoughnessId);
                bool hasMetallic = material.HasProperty(MetallicId);
                if (!hasRoughness && !hasMetallic) continue;

                renderer.GetPropertyBlock(block, i);
                if (hasRoughness) block.SetFloat(RoughnessId, Mathf.Max(material.GetFloat(RoughnessId), minRoughness));
                if (hasMetallic) block.SetFloat(MetallicId, Mathf.Min(material.GetFloat(MetallicId), maxMetallic));
                renderer.SetPropertyBlock(block, i);
            }
        }
    }
}
