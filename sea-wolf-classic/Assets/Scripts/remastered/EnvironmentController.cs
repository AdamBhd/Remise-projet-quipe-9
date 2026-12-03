using UnityEngine;
using System.Collections;

public class EnvironmentController : MonoBehaviour
{
    public static EnvironmentController Instance;

    [Header("Références Scène")]
    [SerializeField] private Light directionalLight;
    [Tooltip("La mer de la scène (EscapeOcean, reprise de Sea Wolf Escape)")]
    [SerializeField] private EscapeOcean ocean;
    [Tooltip("L'objet Player présent dans la scène")]
    [SerializeField] private Transform playerTransform;

    [System.Serializable]
    public struct PhaseEnvironment
    {
        [Header("Skybox")]
        public Material skyboxMaterial;

        [Header("Directional Light")]
        public Color lightColor;
        public float lightIntensity;

        [Header("Fog")]
        public Color fogColor;
        public float fogDensity;

        [Header("Vagues & Caméra")]
        [Tooltip("Hauteur des vagues de la mer (1 = vagues de Sea Wolf Escape)")]
        public float waveScale;
        [Tooltip("Position Y de l'objet Player")]
        public float playerPositionY;
    }

    [Header("Configurations par Phase")]
    public PhaseEnvironment phase1 = new PhaseEnvironment
    {
        lightColor = new Color(1f, 0.96f, 0.88f),
        lightIntensity = 1.1f,

        fogColor = new Color(0.65f, 0.78f, 0.88f),
        fogDensity = 0.001f,

        waveScale = 0.4f,
        playerPositionY = -0.5f
    };

    public PhaseEnvironment phase2 = new PhaseEnvironment
    {
        lightColor = new Color(1f, 0.55f, 0.3f),
        lightIntensity = 0.7f,

        fogColor = new Color(0.45f, 0.30f, 0.40f),
        fogDensity = 0.008f,

        waveScale = 0.7f,
        playerPositionY = -0.3f
    };

    public PhaseEnvironment phase3 = new PhaseEnvironment
    {
        lightColor = new Color(0.25f, 0.35f, 0.6f),
        lightIntensity = 0.25f,

        fogColor = new Color(0.04f, 0.07f, 0.13f),
        fogDensity = 0.018f,

        waveScale = 1f,
        playerPositionY = -0.1f
    };

    [Header("Transition")]
    [SerializeField] private float transitionDuration = 5f;

    private Coroutine transitionCoroutine;
    private Material runtimeSkybox;
    private static readonly int ZenithColorId = Shader.PropertyToID("_ZenithColor");

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        if (ocean == null)
        {
            ocean = FindAnyObjectByType<EscapeOcean>();
        }

        if (playerTransform == null)
        {
            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                playerTransform = playerObj.transform;
            }
        }

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
    }

    void Start()
    {
        if (phase1.skyboxMaterial != null)
        {
            runtimeSkybox = new Material(phase1.skyboxMaterial);
            RenderSettings.skybox = runtimeSkybox;
        }

        ApplyImmediate(phase1);
    }

    public void SetPhase(int phase)
    {
        PhaseEnvironment target = phase switch
        {
            2 => phase2,
            3 => phase3,
            _ => phase1
        };

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
        }

        transitionCoroutine = StartCoroutine(TransitionRoutine(target));
    }

    private IEnumerator TransitionRoutine(PhaseEnvironment target)
    {
        float elapsed = 0f;

        Material startSkybox = runtimeSkybox != null ? new Material(runtimeSkybox) : null;

        Color startLightColor = directionalLight != null ? directionalLight.color : Color.white;
        float startLightIntensity = directionalLight != null ? directionalLight.intensity : 1f;
        Quaternion startLightRotation = directionalLight != null ? directionalLight.transform.rotation : Quaternion.identity;

        Color startFogColor = RenderSettings.fogColor;
        float startFogDensity = RenderSettings.fogDensity;

        float startWaveScale = ocean != null ? ocean.WaveScale : target.waveScale;

        float startPlayerY = playerTransform != null ? playerTransform.position.y : target.playerPositionY;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            if (runtimeSkybox != null && startSkybox != null && target.skyboxMaterial != null)
            {
                LerpSkyboxProperties(startSkybox, target.skyboxMaterial, runtimeSkybox, smoothT);
                RenderSettings.skybox = runtimeSkybox;
                UpdateOceanSky();
            }

            if (directionalLight != null)
            {
                directionalLight.color = Color.Lerp(startLightColor, target.lightColor, smoothT);
                directionalLight.intensity = Mathf.Lerp(startLightIntensity, target.lightIntensity, smoothT);
            }

            RenderSettings.fogColor = Color.Lerp(startFogColor, target.fogColor, smoothT);
            RenderSettings.fogDensity = Mathf.Lerp(startFogDensity, target.fogDensity, smoothT);

            if (ocean != null)
            {
                ocean.WaveScale = Mathf.Lerp(startWaveScale, target.waveScale, smoothT);
            }

            if (playerTransform != null)
            {
                float curY = Mathf.Lerp(startPlayerY, target.playerPositionY, smoothT);
                playerTransform.position = new Vector3(playerTransform.position.x, curY, playerTransform.position.z);
            }

            yield return null;
        }

        ApplyImmediate(target);

        if (startSkybox != null) Destroy(startSkybox);
        transitionCoroutine = null;
    }

    private void ApplyImmediate(PhaseEnvironment env)
    {
        if (runtimeSkybox != null && env.skyboxMaterial != null)
        {
            runtimeSkybox.CopyPropertiesFromMaterial(env.skyboxMaterial);
            RenderSettings.skybox = runtimeSkybox;
            UpdateOceanSky();
        }

        if (directionalLight != null)
        {
            directionalLight.color = env.lightColor;
            directionalLight.intensity = env.lightIntensity;
        }

        RenderSettings.fogColor = env.fogColor;
        RenderSettings.fogDensity = env.fogDensity;

        if (ocean != null)
        {
            ocean.WaveScale = env.waveScale;
        }

        if (playerTransform != null)
        {
            playerTransform.position = new Vector3(playerTransform.position.x, env.playerPositionY, playerTransform.position.z);
        }
    }

    // L'eau reflète le ciel de la phase en cours
    private void UpdateOceanSky()
    {
        if (ocean != null && runtimeSkybox != null && runtimeSkybox.HasProperty(ZenithColorId))
        {
            ocean.SkyZenith = runtimeSkybox.GetColor(ZenithColorId);
        }
    }

    private void LerpSkyboxProperties(Material from, Material to, Material destination, float t)
    {
        LerpColorProperty(from, to, destination, "_ZenithColor", t);
        LerpColorProperty(from, to, destination, "_HorizonColor", t);
        LerpColorProperty(from, to, destination, "_GroundColor", t);
        LerpColorProperty(from, to, destination, "_HorizonFogColor", t);
        LerpColorProperty(from, to, destination, "_CloudTint", t);

        LerpFloatProperty(from, to, destination, "_SunSize", t);
        LerpFloatProperty(from, to, destination, "_SunHaze", t);
        LerpFloatProperty(from, to, destination, "_AtmosphereThickness", t);
        LerpFloatProperty(from, to, destination, "_SkyExposure", t);
        LerpFloatProperty(from, to, destination, "_SkySaturation", t);
        LerpFloatProperty(from, to, destination, "_HorizonHeight", t);
        LerpFloatProperty(from, to, destination, "_HorizonSharpness", t);
        LerpFloatProperty(from, to, destination, "_HorizonFogDensity", t);
        LerpFloatProperty(from, to, destination, "_CloudRotationY", t);
        LerpFloatProperty(from, to, destination, "_CloudCoverage", t);
        LerpFloatProperty(from, to, destination, "_CloudSoftness", t);
        LerpFloatProperty(from, to, destination, "_CloudScale", t);
        LerpFloatProperty(from, to, destination, "_CloudBaseHeight", t);
    }

    private void LerpFloatProperty(Material from, Material to, Material destination, string propertyName, float t)
    {
        if (!from.HasProperty(propertyName) || !to.HasProperty(propertyName) || !destination.HasProperty(propertyName)) return;
        destination.SetFloat(propertyName, Mathf.Lerp(from.GetFloat(propertyName), to.GetFloat(propertyName), t));
    }

    private void LerpColorProperty(Material from, Material to, Material destination, string propertyName, float t)
    {
        if (!from.HasProperty(propertyName) || !to.HasProperty(propertyName) || !destination.HasProperty(propertyName)) return;
        destination.SetColor(propertyName, Color.Lerp(from.GetColor(propertyName), to.GetColor(propertyName), t));
    }

    void OnEnable()
    {
        GameManagerRemastered.OnGameReset += ResetImmediate;
    }

    void OnDisable()
    {
        GameManagerRemastered.OnGameReset -= ResetImmediate;
    }

    private void OnDestroy()
    {
        if (runtimeSkybox != null) Destroy(runtimeSkybox);
    }

    public void ResetImmediate()
    {
        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        ApplyImmediate(phase1);
    }
}