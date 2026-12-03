using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Crée ou met à jour le sonar de Sea Wolf Hunt dans la scène ouverte : meshes et matériaux dans
/// Assets/SeaWolfHunt/Sonar, hiérarchie sous la caméra principale.
///
/// Les meshes sont toujours régénérés (modifier les constantes ci-dessous puis relancer le menu) ;
/// les matériaux existants et un sonar déjà présent dans la scène sont conservés tels quels.
/// </summary>
public static class HuntSonarBuilder
{
    private const string AssetFolder = "Assets/SeaWolfHunt/Sonar";
    private const int CircleSegments = 32;

    // Ouverture de la traînée qui s'estompe derrière la ligne de balayage, en degrés.
    private const float SweepTrailAngle = 50f;
    // Ouverture du cône indiquant la direction du regard, en degrés.
    private const float ViewConeAngle = 60f;

    // Position du centre du sonar dans le repère de la caméra, et rayon du disque en mètres.
    private static readonly Vector3 DefaultLocalPosition = new Vector3(0.55f, 0.22f, 1.2f);
    private const float DefaultRadius = 0.16f;

    [MenuItem("Sea Wolf/Hunt/Créer ou mettre à jour le sonar")]
    public static void Build()
    {
        if (!AssetDatabase.IsValidFolder(AssetFolder))
        {
            AssetDatabase.CreateFolder("Assets/SeaWolfHunt", "Sonar");
        }

        Mesh disc = SaveMesh(BuildDiscMesh(), "Sonar Disc");
        Mesh ring = SaveMesh(BuildRingMesh(0.94f, 1f), "Sonar Ring");
        Mesh halfRing = SaveMesh(BuildRingMesh(0.48f, 0.5f), "Sonar Half Range Ring");
        Mesh sweepMesh = SaveMesh(BuildSweepMesh(SweepTrailAngle), "Sonar Sweep");
        Mesh viewConeMesh = SaveMesh(BuildViewConeMesh(ViewConeAngle), "Sonar View Cone");

        // L'ordre de rendu (dernier argument) empile les couches : fond, anneaux et balayage, puis points.
        Material background = LoadOrCreateMaterial("Sonar Background", new Color(0f, 0.12f, 0.05f, 0.6f), 0);
        Material ringMaterial = LoadOrCreateMaterial("Sonar Ring", new Color(0.2f, 1f, 0.4f, 0.8f), 1);
        Material sweepMaterial = LoadOrCreateMaterial("Sonar Sweep", new Color(0.2f, 1f, 0.4f, 1f), 1);
        Material viewConeMaterial = LoadOrCreateMaterial("Sonar View Cone", new Color(1f, 1f, 1f, 0.3f), 1);
        Material fish = LoadOrCreateMaterial("Sonar Fish Dot", new Color(0.2f, 1f, 0.3f, 1f), 2);
        Material submarine = LoadOrCreateMaterial("Sonar Submarine Dot", new Color(1f, 0.1f, 0.1f, 1f), 2);
        Material alert = LoadOrCreateMaterial("Sonar Alert Dot", new Color(1f, 0.9f, 0.2f, 1f), 2);
        AssetDatabase.SaveAssets();

        if (Object.FindAnyObjectByType<HuntSonar>(FindObjectsInactive.Include) != null)
        {
            Debug.Log("[HuntSonar] Meshes mis à jour ; le sonar existant de la scène est conservé.");
            return;
        }

        Camera cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
        if (cam == null)
        {
            Debug.LogError("[HuntSonar] Aucune caméra dans la scène : impossible de placer le sonar.");
            return;
        }

        var root = new GameObject("Hunt Sonar").transform;
        root.SetParent(cam.transform, false);
        root.localPosition = DefaultLocalPosition;
        root.localScale = Vector3.one * DefaultRadius;

        Transform display = new GameObject("Display").transform;
        display.SetParent(root, false);

        // Les décalages en Z évitent le z-fighting ; ils sont divisés par le rayon car le sonar est mis à l'échelle.
        CreatePart("Background", disc, background, display, 0f);
        CreatePart("Ring", ring, ringMaterial, display, 0f);
        CreatePart("Half Range Ring", halfRing, ringMaterial, display, 0f);
        Transform sweep = CreatePart("Sweep", sweepMesh, sweepMaterial, display, -0.001f);
        Transform viewCone = CreatePart("View Cone", viewConeMesh, viewConeMaterial, display, -0.0015f);
        CreatePart("Player", disc, ringMaterial, display, 0f).localScale = Vector3.one * 0.05f;

        Transform dots = new GameObject("Dots").transform;
        dots.SetParent(display, false);
        dots.localPosition = new Vector3(0f, 0f, -0.002f / DefaultRadius);
        Transform dotTemplate = CreatePart("Dot Template", disc, fish, dots, 0f);
        dotTemplate.gameObject.SetActive(false);

        HuntSonar sonar = root.gameObject.AddComponent<HuntSonar>();
        var so = new SerializedObject(sonar);
        so.FindProperty("head").objectReferenceValue = cam.transform;
        so.FindProperty("display").objectReferenceValue = display.gameObject;
        so.FindProperty("sweep").objectReferenceValue = sweep;
        so.FindProperty("viewCone").objectReferenceValue = viewCone;
        so.FindProperty("dotsRoot").objectReferenceValue = dots;
        so.FindProperty("dotTemplate").objectReferenceValue = dotTemplate.GetComponent<MeshRenderer>();
        so.FindProperty("fishMaterial").objectReferenceValue = fish;
        so.FindProperty("submarineMaterial").objectReferenceValue = submarine;
        so.FindProperty("alertMaterial").objectReferenceValue = alert;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RegisterCreatedObjectUndo(root.gameObject, "Créer le sonar");
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = root.gameObject;
    }

    private static Transform CreatePart(string partName, Mesh mesh, Material material, Transform parent, float z)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, 0f, z / DefaultRadius);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    private static Material LoadOrCreateMaterial(string materialName, Color color, int layer)
    {
        string path = $"{AssetFolder}/{materialName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = HuntModelUtility.CreateTransparentMaterial(materialName, color, false);
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10 + layer;
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    /// <summary>Écrase le contenu du mesh existant pour garder les références de la scène.</summary>
    private static Mesh SaveMesh(Mesh mesh, string meshName)
    {
        string path = $"{AssetFolder}/{meshName}.asset";
        mesh.name = meshName;
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(existing);
        return existing;
    }

    /// <summary>Disque de rayon 1 dans le plan XY, visible depuis -Z (la caméra).</summary>
    private static Mesh BuildDiscMesh()
    {
        var vertices = new Vector3[CircleSegments + 1];
        var triangles = new int[CircleSegments * 3];
        vertices[CircleSegments] = Vector3.zero;
        for (int i = 0; i < CircleSegments; i++)
        {
            float a = i * Mathf.PI * 2f / CircleSegments;
            vertices[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            triangles[i * 3] = CircleSegments;
            triangles[i * 3 + 1] = (i + 1) % CircleSegments;
            triangles[i * 3 + 2] = i;
        }

        var mesh = new Mesh { vertices = vertices, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Anneau entre « inner » et « outer » (rayon 1 = bord du sonar).</summary>
    private static Mesh BuildRingMesh(float inner, float outer)
    {
        var vertices = new Vector3[CircleSegments * 2];
        var triangles = new int[CircleSegments * 6];
        for (int i = 0; i < CircleSegments; i++)
        {
            float a = i * Mathf.PI * 2f / CircleSegments;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            vertices[i * 2] = dir * inner;
            vertices[i * 2 + 1] = dir * outer;

            int next = (i + 1) % CircleSegments;
            triangles[i * 6] = i * 2;
            triangles[i * 6 + 1] = next * 2 + 1;
            triangles[i * 6 + 2] = i * 2 + 1;
            triangles[i * 6 + 3] = i * 2;
            triangles[i * 6 + 4] = next * 2;
            triangles[i * 6 + 5] = next * 2 + 1;
        }

        var mesh = new Mesh { vertices = vertices, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Ligne de balayage pointant vers le haut (rayon 1) suivie d'une traînée en éventail dont
    /// l'opacité diminue jusqu'à « trailAngle » degrés derrière elle. Les sommets portent l'opacité
    /// (en blanc) ; la couleur vient du matériau.
    /// </summary>
    private static Mesh BuildSweepMesh(float trailAngle)
    {
        const float lineAngle = 1.5f;
        const float trailStartAlpha = 0.45f;
        int trailSegments = Mathf.Max(1, Mathf.CeilToInt(trailAngle / 3f));
        var vertices = new List<Vector3>();
        var colors = new List<Color>();
        var triangles = new List<int>();

        void AddWedge(float fromDeg, float toDeg, float fromAlpha, float toAlpha)
        {
            int start = vertices.Count;
            float a0 = (90f + fromDeg) * Mathf.Deg2Rad;
            float a1 = (90f + toDeg) * Mathf.Deg2Rad;
            vertices.Add(Vector3.zero);
            vertices.Add(new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f));
            vertices.Add(new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f));
            colors.Add(new Color(1f, 1f, 1f, fromAlpha));
            colors.Add(new Color(1f, 1f, 1f, fromAlpha));
            colors.Add(new Color(1f, 1f, 1f, toAlpha));
            // Angle croissant = sens antihoraire : (centre, toDeg, fromDeg) est vu de face par la caméra.
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 1);
        }

        AddWedge(-lineAngle, 0f, 1f, 1f);
        for (int i = 0; i < trailSegments && trailAngle > 0f; i++)
        {
            float t0 = (float)i / trailSegments;
            float t1 = (float)(i + 1) / trailSegments;
            AddWedge(trailAngle * t0, trailAngle * t1, trailStartAlpha * (1f - t0), trailStartAlpha * (1f - t1));
        }

        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Éventail centré sur le haut du sonar, opaque au centre et qui s'estompe vers le bord.</summary>
    private static Mesh BuildViewConeMesh(float angle)
    {
        int segments = Mathf.Max(1, Mathf.CeilToInt(angle / 5f));
        var vertices = new Vector3[segments + 2];
        var colors = new Color[segments + 2];
        var triangles = new int[segments * 3];
        vertices[0] = Vector3.zero;
        colors[0] = Color.white;
        for (int i = 0; i <= segments; i++)
        {
            float a = (90f - angle / 2f + angle * i / segments) * Mathf.Deg2Rad;
            vertices[i + 1] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * 0.94f;
            colors[i + 1] = new Color(1f, 1f, 1f, 0.25f);
        }

        for (int i = 0; i < segments; i++)
        {
            // Angle croissant = sens antihoraire : (centre, i + 1, i) est vu de face par la caméra.
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 2;
            triangles[i * 3 + 2] = i + 1;
        }

        var mesh = new Mesh { vertices = vertices, colors = colors, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }
}
