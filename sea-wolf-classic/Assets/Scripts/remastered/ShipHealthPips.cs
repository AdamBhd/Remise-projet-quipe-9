using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Points de vie d'un bateau de Sea Wolf Remastered, montrés par des feux de mât (comme les feux de navigation d'un
/// vrai navire) : un petit feu allumé par coup que le bateau peut encore encaisser, empilés en tête de mât. Un feu
/// s'éteint à chaque coup reçu. Le joueur voit ainsi qu'un cargo demande deux torpilles, sans élément d'interface
/// posé sur la scène.
/// Créé par Target pour les bateaux qui ont plus d'un point de vie ; se détruit tout seul quand le bateau disparaît.
/// Dessiné par le shader Arcade/Remastered Ship Health (matériau Resources/Remastered/ShipHealthPips).
/// </summary>
public class ShipHealthPips : MonoBehaviour
{
    private const string MaterialResourcePath = "Remastered/ShipHealthPips";
    // Écart entre la tête de mât et le feu du bas, en mètres
    private const float HeightAboveMast = 0.05f;

    private static readonly int CountId = Shader.PropertyToID("_Count");
    private static readonly int FilledId = Shader.PropertyToID("_Filled");
    private static readonly int MaxSizeId = Shader.PropertyToID("_MaxSize");
    private static Material sharedMaterial;
    private static Mesh quad;
    // Tête de mât de chaque modèle de bateau, dans le repère du bateau : cherchée une seule fois par modèle
    private static readonly Dictionary<string, Vector3> mastTops = new Dictionary<string, Vector3>();

    private Transform ship;
    private Vector3 mastTopInShip;
    private int count;
    private MeshRenderer lampRenderer;
    private MaterialPropertyBlock block;

    // Le rechargement du domaine est désactivé en Play Mode : on repart sans têtes de mât mémorisées
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => mastTops.Clear();

    /// <summary>Allume <paramref name="hitPoints"/> feux en tête de mât de ce bateau. À appeler avant que le bateau
    /// ne change d'échelle (animation d'apparition) : le mât est mesuré ici.</summary>
    public static ShipHealthPips Create(Transform ship, int hitPoints)
    {
        if (ship == null || hitPoints < 1) return null;

        if (sharedMaterial == null) sharedMaterial = Resources.Load<Material>(MaterialResourcePath);
        if (sharedMaterial == null)
        {
            Debug.LogWarning("ShipHealthPips : matériau Resources/" + MaterialResourcePath + " introuvable.");
            return null;
        }

        // Pas enfant du bateau : son échelle n'est pas uniforme et il grossit à l'apparition
        var go = new GameObject("Ship Mast Lights");
        var lamps = go.AddComponent<ShipHealthPips>();
        lamps.Setup(ship, hitPoints);
        return lamps;
    }

    /// <summary>Met à jour le nombre de points de vie restants (feux allumés).</summary>
    public void SetRemaining(int hitPoints)
    {
        if (block == null) return;
        block.SetFloat(FilledId, Mathf.Clamp(hitPoints, 0, count));
        lampRenderer.SetPropertyBlock(block);
    }

    private void Setup(Transform target, int hitPoints)
    {
        ship = target;
        count = hitPoints;

        string model = ship.name.Replace("(Clone)", "").Trim();
        if (!mastTops.TryGetValue(model, out mastTopInShip))
        {
            mastTopInShip = ship.InverseTransformPoint(FindMastTop(ship));
            mastTops[model] = mastTopInShip;
        }
        transform.position = ship.TransformPoint(mastTopInShip) + Vector3.up * HeightAboveMast;

        // Le shader choisit la taille réelle ; l'échelle de l'objet ne sert qu'à la boîte englobante (visibilité)
        float maxSize = sharedMaterial.HasProperty(MaxSizeId) ? sharedMaterial.GetFloat(MaxSizeId) : 1.5f;
        transform.localScale = Vector3.one * (maxSize * (count + 1) * 2f);

        if (quad == null) quad = BuildQuad();
        gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
        lampRenderer = gameObject.AddComponent<MeshRenderer>();
        lampRenderer.sharedMaterial = sharedMaterial;
        lampRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lampRenderer.receiveShadows = false;

        block = new MaterialPropertyBlock();
        block.SetFloat(CountId, count);
        block.SetFloat(FilledId, count);
        lampRenderer.SetPropertyBlock(block);
    }

    private void LateUpdate()
    {
        if (ship == null)
        {
            Destroy(gameObject);
            return;
        }

        // Ces feux sont dessinés après l'interface : cachés pendant les écrans de début et de fin (RebornMenus)
        var game = GameManagerRemastered.Instance;
        lampRenderer.enabled = game == null || game.isPlaying;

        // Suit le mât, y compris pendant l'animation d'apparition du bateau (échelle qui grandit)
        transform.position = ship.TransformPoint(mastTopInShip) + Vector3.up * HeightAboveMast;
    }

    // Point le plus haut du bateau (tête de mât), en coordonnées du monde : sommet le plus haut des meshes lisibles ;
    // pour un mesh non lisible, le haut de sa boîte englobante, au milieu.
    private static Vector3 FindMastTop(Transform ship)
    {
        Vector3 top = ship.position;
        float highest = float.NegativeInfinity;
        var vertices = new List<Vector3>();

        foreach (MeshRenderer renderer in ship.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled) continue;
            Bounds bounds = renderer.bounds;
            if (bounds.max.y <= highest) continue;

            Mesh mesh = renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
            if (mesh != null && mesh.isReadable)
            {
                mesh.GetVertices(vertices);
                Matrix4x4 toWorld = renderer.transform.localToWorldMatrix;
                for (int i = 0; i < vertices.Count; i++)
                {
                    Vector3 world = toWorld.MultiplyPoint3x4(vertices[i]);
                    if (world.y > highest)
                    {
                        highest = world.y;
                        top = world;
                    }
                }
            }
            else
            {
                highest = bounds.max.y;
                top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
            }
        }

        return top;
    }

    // Quad de 1 x 1 centré ; le shader l'oriente face à la caméra. Boîte englobante cubique : le quad tourne.
    private static Mesh BuildQuad()
    {
        var mesh = new Mesh { name = "Ship Mast Lights Quad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f)
        };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
        mesh.hideFlags = HideFlags.HideAndDontSave;
        return mesh;
    }
}
