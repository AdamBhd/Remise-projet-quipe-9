using UnityEngine;

/// <summary>Rareté d'une espèce : détermine la lueur affichée autour du poisson (voir FishGlow).</summary>
public enum FishRarity
{
    Common,
    Rare,
    Legendary
}

/// <summary>
/// Décrit une espèce de poisson pour le FishSpawner.
/// Pour ajouter un poisson : clic droit dans Assets/SeaWolfHunt/Resources/Fish >
/// Create > Sea Wolf Hunt > Fish Species, puis glisser le modèle (FBX/prefab) dans "Prefab".
/// </summary>
[CreateAssetMenu(menuName = "Sea Wolf Hunt/Fish Species", fileName = "NewFishSpecies")]
public class FishSpecies : ScriptableObject
{
    [Header("Modèle")]
    public string displayName = "Poisson";

    [Tooltip("Modèle FBX ou prefab du poisson.")]
    public GameObject prefab;

    [Tooltip("Matériau appliqué à tous les renderers du modèle (optionnel).")]
    public Material materialOverride;

    [Tooltip("Animation de nage jouée en boucle. Rempli automatiquement avec le clip « Swim » du FBX si laissé vide.")]
    public AnimationClip swimClip;

    [Tooltip("Longueur du poisson en mètres : le modèle est mis à l'échelle automatiquement.")]
    [Min(0.05f)] public float length = 2.5f;

    [Tooltip("Correction d'orientation si le modèle ne nage pas « tête en avant » (ex. Y = 180).")]
    public Vector3 modelRotationOffset;

    [Header("Animation procédurale (modèles sans squelette)")]
    [Tooltip("Fait onduler le corps et battre queue et nageoires en déformant le mesh. À laisser coché sauf si le modèle a sa propre animation (Swim Clip).")]
    public bool proceduralSwim;

    [Tooltip("Axe de la tête vers la queue, dans l'espace du mesh du FBX (les modèles actuels : Y).")]
    public Vector3 headToTail = Vector3.up;

    [Tooltip("Amplitude du balayage de la queue, en fraction de la longueur du poisson.")]
    [Range(0f, 0.4f)] public float tailSwing = 0.12f;

    [Tooltip("Amplitude du battement des nageoires (0 = immobiles).")]
    [Range(0f, 1.5f)] public float finFlap = 0.45f;

    [Tooltip("Battements par seconde à la vitesse minimale de nage.")]
    [Min(0.1f)] public float beatFrequency = 1.8f;

    [Header("Nage autour du joueur")]
    [Tooltip("Vitesse de nage en m/s (min, max).")]
    public Vector2 speedRange = new Vector2(1.5f, 3f);

    [Tooltip("Distance au joueur en mètres (min, max).")]
    public Vector2 orbitRadiusRange = new Vector2(6f, 10f);

    [Tooltip("Hauteur relative aux yeux du joueur, en mètres (min, max). Négatif = plus bas.")]
    public Vector2 heightRange = new Vector2(-3f, 1.5f);

    [Tooltip("Amplitude des variations de distance pendant la nage (mètres).")]
    [Min(0f)] public float radiusWander = 2f;

    [Tooltip("Amplitude des variations de hauteur pendant la nage (mètres).")]
    [Min(0f)] public float heightWander = 0.8f;

    [Tooltip("Vitesse de l'animation quand le poisson nage à speedRange.x.")]
    [Min(0.01f)] public float animationSpeed = 1f;

    [Header("Fuite (poissons rares et légendaires)")]
    [Tooltip("Durée de la manœuvre d'esquive, en secondes. Les poissons rares et légendaires esquivent une seule fois, dès qu'on les vise.")]
    [Min(0.1f)] public float evadeDuration = 1.2f;

    [Tooltip("Multiplicateur de vitesse pendant l'esquive.")]
    [Min(1f)] public float evadeSpeedMultiplier = 1.5f;

    [Tooltip("Rayon maximal du déplacement d'esquive par rapport à la trajectoire normale, en mètres.")]
    [Min(0.5f)] public float evadeMaxOffset = 3.5f;

    [Tooltip("Poissons rares et légendaires : durée de vie en secondes. Ensuite ils disparaissent, une fois hors de la vue du joueur.")]
    [Min(1f)] public float lifetime = 10f;

    /// <summary>Les poissons rares et légendaires disparaissent après « lifetime » secondes.</summary>
    public bool HasLifetime => rarity != FishRarity.Common;

    /// <summary>Seuls les poissons rares et légendaires savent esquiver.</summary>
    public bool CanEvade => rarity != FishRarity.Common;

    [Header("Apparition")]
    [Tooltip("Commun = aucune traînée, Rare = traînée orange, Légendaire = traînée jaune dorée.")]
    public FishRarity rarity = FishRarity.Common;

    [Tooltip("Points gagnés quand le poisson est capturé (commun 100, rare 500, légendaire 2000).")]
    [Min(0)] public int points = 100;

    [Tooltip("Probabilité relative d'apparition par rapport aux autres espèces.")]
    [Min(0f)] public float spawnWeight = 1f;

    [Tooltip("Nombre maximum de poissons de cette espèce en même temps.")]
    [Min(1)] public int maxAlive = 4;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (swimClip != null || prefab == null)
        {
            return;
        }

        UnityEditor.EditorApplication.delayCall += AutoAssignSwimClip;
    }

    private void AutoAssignSwimClip()
    {
        if (this == null || swimClip != null || prefab == null)
        {
            return;
        }

        string path = UnityEditor.AssetDatabase.GetAssetPath(prefab);
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        AnimationClip best = null;
        foreach (Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is not AnimationClip clip || clip.name.StartsWith("__preview__"))
            {
                continue;
            }

            string lower = clip.name.ToLowerInvariant();
            bool isSwim = lower.Contains("swim") && !lower.Contains("fast");
            if (best == null || isSwim)
            {
                best = clip;
                if (isSwim)
                {
                    break;
                }
            }
        }

        if (best != null)
        {
            swimClip = best;
            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
        }
    }
#endif
}
