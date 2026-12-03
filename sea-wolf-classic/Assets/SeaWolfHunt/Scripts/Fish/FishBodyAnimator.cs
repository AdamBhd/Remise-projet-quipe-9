using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Anime un poisson sans squelette en déformant son mesh à chaque image :
///  - le corps ondule (la queue balaie de gauche à droite, la tête bouge à peine) ;
///  - les nageoires (tout ce qui dépasse du corps) battent : les latérales haut/bas, les dorsales de côté.
/// Le poisson est lu dans l'espace du mesh : l'axe « tête vers queue » vient de FishSpecies.headToTail.
/// Les données de forme sont calculées une fois par mesh ; chaque poisson déforme sa propre copie du mesh.
/// </summary>
public class FishBodyAnimator : MonoBehaviour
{
    private const int Bins = 24;
    private const float WaveLag = 2.4f; // retard de phase (rad) entre la tête et la queue

    private class ShapeData
    {
        public Vector3[] baseVertices;
        public float[] u;        // 0 = tête, 1 = queue
        public float[] lat;      // coordonnées dans la section (relatives à l'axe du corps)
        public float[] up;
        public float[] ext;      // distance dont le sommet dépasse du corps (0 = corps)
        public float length;
    }

    private static readonly Dictionary<Mesh, ShapeData> cache = new Dictionary<Mesh, ShapeData>();

    private MeshFilter filter;
    private Mesh mesh;
    private ShapeData data;
    private Vector3[] vertices;
    private Vector3 axis, lateral, upAxis;
    private Renderer meshRenderer;
    private float phase;
    private float frequency;
    private float swing;       // amplitude de la queue, en unités du mesh
    private float flap;        // amplitude des nageoires (sans unité)
    private float speedFactor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => cache.Clear();

    /// <summary>Ajoute l'animation à tous les meshes du modèle (rien si l'espèce n'en veut pas).</summary>
    public static void Attach(GameObject model, FishSpecies species, float speedFactor)
    {
        if (!species.proceduralSwim)
        {
            return;
        }

        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Renderer r = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || r == null)
            {
                continue;
            }

            if (!mf.sharedMesh.isReadable)
            {
                Debug.LogWarning($"FishBodyAnimator : le mesh « {mf.sharedMesh.name} » n'est pas lisible " +
                                 "(activer Read/Write dans l'import du modèle).", species);
                continue;
            }

            FishBodyAnimator a = mf.gameObject.AddComponent<FishBodyAnimator>();
            a.Init(mf, r, species, speedFactor);
        }
    }

    private void Init(MeshFilter mf, Renderer r, FishSpecies species, float speed)
    {
        filter = mf;
        meshRenderer = r;
        data = GetShape(mf.sharedMesh, r.sharedMaterials, species.headToTail, out axis, out lateral, out upAxis);
        mesh = Instantiate(mf.sharedMesh);
        mesh.name = mf.sharedMesh.name + " (anim)";
        mesh.MarkDynamic();
        mf.sharedMesh = mesh;
        vertices = new Vector3[data.baseVertices.Length];

        swing = species.tailSwing * data.length;
        flap = species.finFlap;
        frequency = species.beatFrequency;
        speedFactor = speed;
        phase = Random.Range(0f, Mathf.PI * 2f);

        Bounds b = mesh.bounds;
        b.Expand(swing * 2f + data.length * flap * 0.3f);
        mesh.bounds = b;
    }

    private void Update()
    {
        if (!meshRenderer.isVisible)
        {
            return; // hors champ : inutile de déformer
        }

        phase += Time.deltaTime * Mathf.PI * 2f * frequency * speedFactor;
        float finPhaseA = phase * 0.85f;
        float finPhaseB = phase * 0.85f + 1.3f;
        Vector3[] baseV = data.baseVertices;

        for (int i = 0; i < baseV.Length; i++)
        {
            float u = data.u[i];
            float envelope = u * u;
            float wave = Mathf.Sin(phase - u * WaveLag) * swing * envelope;
            Vector3 offset = lateral * wave;

            float ext = data.ext[i];
            if (ext > 0f)
            {
                float lat = data.lat[i];
                float up = data.up[i];
                float radius = Mathf.Max(0.0001f, Mathf.Sqrt(lat * lat + up * up));
                // Nageoires latérales : haut/bas ; dorsales et ventrales : de côté.
                offset += upAxis * (Mathf.Sin(finPhaseA) * flap * ext * Mathf.Abs(lat) / radius);
                offset += lateral * (Mathf.Sin(finPhaseB) * flap * ext * up / radius);
            }

            vertices[i] = baseV[i] + offset;
        }

        mesh.vertices = vertices;
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            Destroy(mesh);
        }
    }

    // ---------- Analyse de la forme ----------

    private static ShapeData GetShape(Mesh shared, Material[] materials, Vector3 headToTail,
                                      out Vector3 axis, out Vector3 lateral, out Vector3 upAxis)
    {
        axis = headToTail.sqrMagnitude > 1e-6f ? headToTail.normalized : Vector3.up;
        Vector3 reference = Mathf.Abs(Vector3.Dot(axis, Vector3.right)) < 0.9f ? Vector3.right : Vector3.forward;
        lateral = Vector3.Normalize(reference - axis * Vector3.Dot(reference, axis));
        upAxis = Vector3.Cross(axis, lateral);

        if (cache.TryGetValue(shared, out ShapeData cached) && cached != null)
        {
            return cached;
        }

        Vector3[] v = shared.vertices;
        int n = v.Length;
        ShapeData d = new ShapeData
        {
            baseVertices = v,
            u = new float[n],
            lat = new float[n],
            up = new float[n],
            ext = new float[n]
        };

        float aMin = float.MaxValue, aMax = float.MinValue;
        float[] a = new float[n];
        for (int i = 0; i < n; i++)
        {
            a[i] = Vector3.Dot(v[i], axis);
            aMin = Mathf.Min(aMin, a[i]);
            aMax = Mathf.Max(aMax, a[i]);
        }

        float span = Mathf.Max(1e-4f, aMax - aMin);
        d.length = span;

        // Sommets du corps (hors matériaux « Fins »), pour mesurer l'épaisseur du corps le long de l'axe.
        bool[] isBody = new bool[n];
        for (int s = 0; s < shared.subMeshCount; s++)
        {
            bool fins = s < materials.Length && materials[s] != null && materials[s].name.Contains("Fins");
            if (fins)
            {
                continue;
            }

            foreach (int idx in shared.GetIndices(s))
            {
                isBody[idx] = true;
            }
        }

        for (int i = 0; i < n; i++)
        {
            d.u[i] = (a[i] - aMin) / span;
            d.lat[i] = Vector3.Dot(v[i], lateral);
            d.up[i] = Vector3.Dot(v[i], upAxis);
        }

        // Centre et rayon du corps par tranche.
        float[] centerLat = new float[Bins], centerUp = new float[Bins], bodyRadius = new float[Bins];
        bool[] filled = new bool[Bins];
        List<float>[] radii = new List<float>[Bins];
        float[] sumLat = new float[Bins], sumUp = new float[Bins];
        int[] count = new int[Bins];
        for (int i = 0; i < n; i++)
        {
            if (!isBody[i])
            {
                continue;
            }

            int b = Mathf.Min(Bins - 1, (int)(d.u[i] * Bins));
            sumLat[b] += d.lat[i];
            sumUp[b] += d.up[i];
            count[b]++;
        }

        for (int b = 0; b < Bins; b++)
        {
            if (count[b] > 0)
            {
                centerLat[b] = sumLat[b] / count[b];
                centerUp[b] = sumUp[b] / count[b];
                filled[b] = true;
                radii[b] = new List<float>();
            }
        }

        for (int i = 0; i < n; i++)
        {
            if (!isBody[i])
            {
                continue;
            }

            int b = Mathf.Min(Bins - 1, (int)(d.u[i] * Bins));
            radii[b].Add(Mathf.Sqrt(Sq(d.lat[i] - centerLat[b]) + Sq(d.up[i] - centerUp[b])));
        }

        for (int b = 0; b < Bins; b++)
        {
            if (filled[b])
            {
                radii[b].Sort();
                bodyRadius[b] = radii[b][Mathf.Min(radii[b].Count - 1, (int)(radii[b].Count * 0.8f))];
            }
        }

        // Tranches vides (queue sans corps) : on prolonge la dernière tranche connue.
        for (int b = 0; b < Bins; b++)
        {
            if (filled[b])
            {
                continue;
            }

            int src = b;
            while (src >= 0 && !filled[src]) src--;
            if (src < 0)
            {
                src = b;
                while (src < Bins && !filled[src]) src++;
            }

            if (src >= 0 && src < Bins)
            {
                centerLat[b] = centerLat[src];
                centerUp[b] = centerUp[src];
                bodyRadius[b] = bodyRadius[src] * 0.5f;
            }
        }

        float maxExt = 1e-4f;
        for (int i = 0; i < n; i++)
        {
            int b = Mathf.Min(Bins - 1, (int)(d.u[i] * Bins));
            float r = Mathf.Sqrt(Sq(d.lat[i] - centerLat[b]) + Sq(d.up[i] - centerUp[b]));
            float e = Mathf.Max(0f, r - bodyRadius[b] * 1.05f);
            d.ext[i] = e;
            d.lat[i] -= centerLat[b];
            d.up[i] -= centerUp[b];
            maxExt = Mathf.Max(maxExt, e);
        }

        // Adoucit la transition corps → nageoire : 0 près du corps, 1 au bout des nageoires.
        for (int i = 0; i < n; i++)
        {
            float w = Mathf.Clamp01(d.ext[i] / maxExt);
            d.ext[i] = d.ext[i] * w * (3f - 2f * w) * 1f;
            if (d.ext[i] < 1e-5f)
            {
                d.ext[i] = 0f;
            }
        }

        cache[shared] = d;
        return d;
    }

    private static float Sq(float x) => x * x;
}
