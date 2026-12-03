using System;
using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// Vies du joueur : il commence avec 3 PV et en perd un à chaque missile ennemi qui le touche.
/// Les cœurs (un par PV, placés dans la scène sur l'écran de contrôle sous le regard du joueur) sont masqués au fur et à mesure,
/// et un flash rouge (quad devant la caméra) signale chaque touche.
/// La fin de partie quand il n'en a plus est gérée par le HuntGameManager.
/// </summary>
public class PlayerHealth : MonoBehaviour
{
    public static PlayerHealth Instance { get; private set; }

    [Header("Vie")]
    [SerializeField, Min(1)] private int maxHealth = 3;
    [Tooltip("Durée d'invulnérabilité après une touche, en secondes.")]
    [SerializeField, Min(0f)] private float invulnerabilityDuration = 1f;

    [Header("Joueur")]
    [Tooltip("Tête du joueur, visée par les missiles. Vide = Camera.main.")]
    [SerializeField] private Transform head;

    [Header("Affichage")]
    [Tooltip("Parent des cœurs, masqué hors partie.")]
    [SerializeField] private GameObject heartsRoot;
    [Tooltip("Un cœur par PV, dans l'ordre : le cœur i est visible tant qu'il reste plus de i PV.")]
    [SerializeField] private GameObject[] hearts = new GameObject[0];
    [Tooltip("Quad rouge transparent devant la caméra ; son opacité suit le matériau, multipliée par le fondu.")]
    [SerializeField] private Renderer damageFlash;
    [SerializeField, Min(0.05f)] private float damageFlashDuration = 0.6f;

    [Header("Vibration des manettes à la touche")]
    [SerializeField, Range(0f, 1f)] private float hitHapticAmplitude = 1f;
    [SerializeField, Min(0f)] private float hitHapticDuration = 0.4f;

    public int CurrentHealth { get; private set; }
    public int MaxHealth => maxHealth;
    public bool IsDead => CurrentHealth <= 0;

    /// <summary>PV restants, appelé à chaque changement.</summary>
    public event Action<int> HealthChanged;
    public event Action Died;

    private float invulnerableUntil;
    private float flashEndTime;
    private MaterialPropertyBlock flashProperties;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        CurrentHealth = maxHealth;
        if (damageFlash != null)
        {
            damageFlash.gameObject.SetActive(false);
        }

        RefreshHud();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>Position de la tête du joueur (cible des missiles).</summary>
    public bool TryGetHead(out Vector3 position)
    {
        Transform t = ResolveHead();
        position = t != null ? t.position : default;
        return t != null;
    }

    /// <summary>Retire des PV au joueur, sauf s'il est mort ou encore invulnérable après une touche.</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || amount <= 0 || Time.time < invulnerableUntil || !HuntGameManager.IsPlaying)
        {
            return;
        }

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        invulnerableUntil = Time.time + invulnerabilityDuration;
        flashEndTime = Time.time + damageFlashDuration;
        HuntHaptics.Pulse(XRNode.LeftHand, hitHapticAmplitude, hitHapticDuration);
        HuntHaptics.Pulse(XRNode.RightHand, hitHapticAmplitude, hitHapticDuration);
        HealthChanged?.Invoke(CurrentHealth);
        RefreshHud();

        if (IsDead)
        {
            Died?.Invoke();
        }
    }

    /// <summary>Remet tous les PV (début de partie).</summary>
    public void ResetHealth()
    {
        CurrentHealth = maxHealth;
        invulnerableUntil = 0f;
        flashEndTime = 0f;
        HealthChanged?.Invoke(CurrentHealth);
        RefreshHud();
    }

    /// <summary>Affiche ou masque les cœurs (masqués sur l'écran de départ).</summary>
    public void SetHudVisible(bool visible)
    {
        if (heartsRoot != null && heartsRoot.activeSelf != visible)
        {
            heartsRoot.SetActive(visible);
        }
    }

    private Transform ResolveHead()
    {
        if (head == null && Camera.main != null)
        {
            head = Camera.main.transform;
        }

        return head;
    }

    private void LateUpdate() => UpdateFlash();

    // ---------- Affichage ----------

    private void RefreshHud()
    {
        for (int i = 0; i < hearts.Length; i++)
        {
            if (hearts[i] != null)
            {
                hearts[i].SetActive(i < CurrentHealth);
            }
        }
    }

    private void UpdateFlash()
    {
        if (damageFlash == null)
        {
            return;
        }

        float remaining = flashEndTime - Time.time;
        bool visible = remaining > 0f;
        if (damageFlash.gameObject.activeSelf != visible)
        {
            damageFlash.gameObject.SetActive(visible);
        }

        if (visible)
        {
            Color c = damageFlash.sharedMaterial.color;
            c.a *= remaining / damageFlashDuration;
            flashProperties ??= new MaterialPropertyBlock();
            flashProperties.SetColor("_BaseColor", c);
            flashProperties.SetColor("_Color", c);
            damageFlash.SetPropertyBlock(flashProperties);
        }
    }
}
