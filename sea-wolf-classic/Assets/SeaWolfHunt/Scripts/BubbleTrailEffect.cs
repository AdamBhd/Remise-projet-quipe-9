using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Joue l'asset bubbles_5.glb (Sketchfab / Alembic) comme une traînée de bulles derrière une torpille.
///
/// Le .glb contient 126 meshes ("frames") qui apparaissent chacun via une animation d'échelle
/// (1e-10 -> 1) sans jamais disparaître, sans textures ni UV, à une échelle d'environ 200 unités.
/// Ce composant :
///  - désactive l'Animator importé et affiche UNE seule frame à la fois (flipbook) ;
///  - mesure le flux de bulles et l'aligne automatiquement derrière la torpille, à la taille voulue en mètres ;
///  - remplace le matériau par un matériau URP transparent de bulles ;
///  - boucle la partie "stable" du flux tant que la torpille vit, puis joue la dissipation des bulles.
/// </summary>
public class BubbleTrailEffect : MonoBehaviour
{
    [Serializable]
    public class Settings
    {
        [Tooltip("Longueur de la traînée de bulles, en mètres (monde).")]
        [Min(0.01f)] public float trailLength = 1.2f;

        [Tooltip("Distance supplémentaire entre l'arrière de la torpille et le début des bulles (mètres).")]
        public float tailOffset = 0.02f;

        [Tooltip("Rotation supplémentaire (roulis) autour de l'axe de la traînée, en degrés.")]
        public float roll;

        [Tooltip("Vitesse de lecture du flipbook (l'asset est animé à 30 images/s).")]
        [Min(1f)] public float framesPerSecond = 30f;

        [Tooltip("Première frame de la boucle (avant : les bulles sortent de la torpille).")]
        [Min(0)] public int loopStartFrame = 20;

        [Tooltip("Dernière frame de la boucle (après : les bulles se dissipent).")]
        [Min(0)] public int loopEndFrame = 114;

        [Tooltip("Quand la torpille disparaît, les bulles restent dans l'eau et se dissipent.")]
        public bool playDissipationOnDestroy = true;

        [Tooltip("Matériau optionnel. Vide = Resources/BubbleTrailMaterial.")]
        public Material materialOverride;
    }

    private const string MaterialResourcePath = "BubbleTrailMaterial";
    private static Material cachedMaterial;

    private Transform target;
    private Vector3 offsetInTarget;
    private Quaternion rotationInTarget;
    private Renderer[] frames;
    private Settings settings;
    private int currentFrame = -1;
    private float playTime;
    private bool dissipating;
    private float dissipateTime;

    /// <summary>
    /// Crée une traînée de bulles derrière <paramref name="torpedo"/>.
    /// </summary>
    public static BubbleTrailEffect Create(GameObject bubblesAsset, Transform torpedo, Vector3 flightDirection, Settings settings)
    {
        if (bubblesAsset == null || torpedo == null)
        {
            return null;
        }

        settings ??= new Settings();
        flightDirection = flightDirection.sqrMagnitude > 0.0001f ? flightDirection.normalized : torpedo.forward;

        // L'arrière de la torpille est calculé AVANT d'ajouter les bulles.
        Vector3 tail = ComputeTail(torpedo, flightDirection) - flightDirection * settings.tailOffset;

        GameObject pivot = new GameObject("Bubble Trail");
        BubbleTrailEffect effect = pivot.AddComponent<BubbleTrailEffect>();

        GameObject model = Instantiate(bubblesAsset, pivot.transform, false);
        model.name = "bubbles_5";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        if (!effect.Setup(model.transform, settings))
        {
            Destroy(pivot);
            return null;
        }

        // Le pivot regarde vers l'arrière : son +Z suit la traînée.
        pivot.transform.SetPositionAndRotation(
            tail,
            Quaternion.LookRotation(-flightDirection, Vector3.up) * Quaternion.Euler(0f, 0f, settings.roll));

        effect.target = torpedo;
        effect.offsetInTarget = torpedo.InverseTransformPoint(tail);
        effect.rotationInTarget = Quaternion.Inverse(torpedo.rotation) * pivot.transform.rotation;
        effect.ShowFrame(0);
        return effect;
    }

    private bool Setup(Transform model, Settings s)
    {
        settings = s;

        // L'animation importée (échelle 1e-10 -> 1) empile les frames : on la coupe et on pilote nous-mêmes.
        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
        {
            animator.enabled = false;
        }

        foreach (Animation animation in model.GetComponentsInChildren<Animation>(true))
        {
            animation.Stop();
            animation.enabled = false;
        }

        List<Renderer> found = new List<Renderer>();
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh != null && filter.TryGetComponent(out Renderer renderer))
            {
                found.Add(renderer);
            }
        }

        if (found.Count == 0)
        {
            Debug.LogWarning("BubbleTrailEffect : aucun mesh trouvé dans l'asset de bulles.", this);
            return false;
        }

        // Ordre des frames : suffixe numérique du nom (BlobMesh001_7_20, _21, ...), sinon ordre de la hiérarchie.
        List<Renderer> ordered = new List<Renderer>(found);
        ordered.Sort((a, b) =>
        {
            int na = TrailingNumber(a.name), nb = TrailingNumber(b.name);
            return na != nb ? na.CompareTo(nb) : found.IndexOf(a).CompareTo(found.IndexOf(b));
        });
        frames = ordered.ToArray();

        Material material = ResolveMaterial(s);
        foreach (Renderer renderer in frames)
        {
            // Annule l'échelle 1e-10 laissée par l'import.
            for (Transform t = renderer.transform; t != null && t != model; t = t.parent)
            {
                if (Mathf.Abs(t.localScale.x) < 0.0001f)
                {
                    t.localScale = Vector3.one;
                }
            }

            renderer.enabled = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (material != null)
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    materials[i] = material;
                }

                renderer.sharedMaterials = materials;
            }
        }

        int last = frames.Length - 1;
        s.loopEndFrame = Mathf.Clamp(s.loopEndFrame, 0, last);
        s.loopStartFrame = Mathf.Clamp(s.loopStartFrame, 0, s.loopEndFrame);

        AlignAndScale(model, s);
        return true;
    }

    /// <summary>
    /// Mesure le flux (émetteur = 1re frame, flux complet = frame de début de boucle) dans l'espace du modèle,
    /// puis place l'émetteur à l'origine du pivot, oriente le flux sur +Z et met à l'échelle en mètres.
    /// </summary>
    private void AlignAndScale(Transform model, Settings s)
    {
        Matrix4x4 toModel = model.worldToLocalMatrix;

        Vector3 emitter = toModel.MultiplyPoint3x4(
            frames[0].transform.TransformPoint(frames[0].GetComponent<MeshFilter>().sharedMesh.bounds.center));

        Renderer stream = frames[s.loopStartFrame];
        Bounds streamBounds = stream.GetComponent<MeshFilter>().sharedMesh.bounds;
        Matrix4x4 streamToModel = toModel * stream.transform.localToWorldMatrix;
        Vector3 streamCenter = streamToModel.MultiplyPoint3x4(streamBounds.center);

        Vector3 flow = streamCenter - emitter;
        if (flow.sqrMagnitude < 1e-6f)
        {
            flow = Vector3.forward;
        }

        flow.Normalize();

        float rawLength = 0f;
        Vector3 c = streamBounds.center, e = streamBounds.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);
            rawLength = Mathf.Max(rawLength, Vector3.Dot(streamToModel.MultiplyPoint3x4(corner) - emitter, flow));
        }

        if (rawLength < 1e-4f)
        {
            rawLength = 1f;
        }

        Vector3 up = Mathf.Abs(Vector3.Dot(flow, Vector3.up)) > 0.95f ? Vector3.right : Vector3.up;
        Quaternion rotation = Quaternion.Inverse(Quaternion.LookRotation(flow, up));
        float scale = s.trailLength / rawLength;

        model.localRotation = rotation;
        model.localScale = Vector3.one * scale;
        model.localPosition = -(rotation * (emitter * scale));
    }

    private void Update()
    {
        if (frames == null)
        {
            return;
        }

        bool targetAlive = target != null && target.gameObject.activeInHierarchy;
        if (!targetAlive && !dissipating)
        {
            if (!settings.playDissipationOnDestroy || settings.loopEndFrame >= frames.Length - 1)
            {
                Destroy(gameObject);
                return;
            }

            dissipating = true;
            dissipateTime = 0f;
        }

        if (dissipating)
        {
            dissipateTime += Time.deltaTime * settings.framesPerSecond;
            int frame = settings.loopEndFrame + 1 + Mathf.FloorToInt(dissipateTime);
            if (frame >= frames.Length)
            {
                Destroy(gameObject);
                return;
            }

            ShowFrame(frame);
            return;
        }

        playTime += Time.deltaTime * settings.framesPerSecond;
        int index = Mathf.FloorToInt(playTime);
        if (index >= settings.loopStartFrame)
        {
            int loopLength = settings.loopEndFrame - settings.loopStartFrame + 1;
            index = settings.loopStartFrame + (index - settings.loopStartFrame) % loopLength;
        }

        ShowFrame(index);
    }

    private void LateUpdate()
    {
        if (!dissipating && target != null)
        {
            transform.SetPositionAndRotation(
                target.TransformPoint(offsetInTarget),
                target.rotation * rotationInTarget);
        }
    }

    private void ShowFrame(int index)
    {
        index = Mathf.Clamp(index, 0, frames.Length - 1);
        if (index == currentFrame)
        {
            return;
        }

        if (currentFrame >= 0 && frames[currentFrame] != null)
        {
            frames[currentFrame].enabled = false;
        }

        if (frames[index] != null)
        {
            frames[index].enabled = true;
        }

        currentFrame = index;
    }

    private static Vector3 ComputeTail(Transform torpedo, Vector3 direction)
    {
        Renderer[] renderers = torpedo.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return torpedo.position;
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        Vector3 ext = bounds.extents;
        float halfLength = Mathf.Abs(ext.x * direction.x) + Mathf.Abs(ext.y * direction.y) + Mathf.Abs(ext.z * direction.z);
        return bounds.center - direction * halfLength;
    }

    private static Material ResolveMaterial(Settings s)
    {
        if (s.materialOverride != null)
        {
            return s.materialOverride;
        }

        if (cachedMaterial != null)
        {
            return cachedMaterial;
        }

        cachedMaterial = Resources.Load<Material>(MaterialResourcePath);
        if (cachedMaterial != null)
        {
            return cachedMaterial;
        }

        // Secours : matériau URP Lit transparent créé à l'exécution.
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogWarning("BubbleTrailEffect : matériau de bulles introuvable, matériau d'origine conservé.");
            return null;
        }

        Material m = new Material(shader) { name = "BubbleTrailMaterial (runtime)" };
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Smoothness", 0.95f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.EnableKeyword("_EMISSION");
        m.SetColor("_BaseColor", new Color(0.8f, 0.93f, 1f, 0.35f));
        m.SetColor("_EmissionColor", new Color(0.12f, 0.2f, 0.26f));
        m.renderQueue = (int)RenderQueue.Transparent;
        cachedMaterial = m;
        return m;
    }

    private static int TrailingNumber(string name)
    {
        int end = name.Length;
        int start = end;
        while (start > 0 && char.IsDigit(name[start - 1]))
        {
            start--;
        }

        return start < end && int.TryParse(name.Substring(start, end - start), out int value) ? value : int.MaxValue;
    }
}
