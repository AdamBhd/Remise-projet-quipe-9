using UnityEngine;

/// <summary>
/// Décrit un type de sous-marin ennemi pour le SubmarineSpawner.
/// Pour en ajouter un : clic droit dans Assets/SeaWolfHunt/Resources/Submarines >
/// Create > Sea Wolf Hunt > Submarine Settings, puis glisser le modèle (FBX/prefab) dans "Prefab".
/// </summary>
[CreateAssetMenu(menuName = "Sea Wolf Hunt/Submarine Settings", fileName = "NewSubmarineSettings")]
public class SubmarineSettings : ScriptableObject
{
    [Header("Modèle")]
    public string displayName = "Sous-marin";

    [Tooltip("Modèle FBX ou prefab du sous-marin.")]
    public GameObject prefab;

    [Tooltip("Matériau appliqué à la coque (optionnel).")]
    public Material hullMaterial;

    [Tooltip("Matériau appliqué aux missiles (nœuds dont le nom contient « Missile Node Name »).")]
    public Material missileMaterial;

    [Tooltip("Animation jouée en boucle (hélice). Remplie automatiquement avec le clip « Screw_Idle » du FBX si laissée vide.")]
    public AnimationClip idleClip;

    [Tooltip("Longueur du sous-marin en mètres : le modèle est mis à l'échelle automatiquement.")]
    [Min(0.5f)] public float length = 8f;

    [Tooltip("Correction d'orientation si le sous-marin n'avance pas « proue en avant » (ex. Y = 180). " +
             "L'axe le plus long du modèle est déjà aligné automatiquement sur l'avant.")]
    public Vector3 modelRotationOffset;

    [Header("Déplacement autour du joueur")]
    [Tooltip("Vitesse de déplacement en m/s (min, max).")]
    public Vector2 speedRange = new Vector2(2f, 3.5f);

    [Tooltip("Distance au joueur en mètres (min, max).")]
    public Vector2 orbitRadiusRange = new Vector2(14f, 22f);

    [Tooltip("Hauteur relative aux yeux du joueur, en mètres (min, max). Négatif = plus bas.")]
    public Vector2 heightRange = new Vector2(-4f, 2f);

    [Tooltip("Amplitude des variations de distance pendant le déplacement (mètres).")]
    [Min(0f)] public float radiusWander = 3f;

    [Header("Attaque")]
    [Tooltip("Durée du déplacement avant chaque arrêt, en secondes (min, max).")]
    public Vector2 moveDurationRange = new Vector2(3f, 5f);

    [Tooltip("Temps passé à freiner et à se tourner vers le joueur avant le tir, en secondes.")]
    [Min(0.1f)] public float aimDuration = 1.5f;

    [Tooltip("Temps d'arrêt après le tir avant de repartir, en secondes.")]
    [Min(0f)] public float recoverDuration = 0.8f;

    [Tooltip("Préfixe du nom des missiles dans le modèle (Missle_1_L, Missle_1_R…).")]
    public string missileNodeName = "Missle";

    [Tooltip("Longueur du missile tiré, en mètres.")]
    [Min(0.1f)] public float missileLength = 1.2f;

    [Tooltip("Vitesse du missile en m/s.")]
    [Min(0.1f)] public float missileSpeed = 6f;

    [Tooltip("Virage maximal du missile vers le joueur, en degrés par seconde (0 = trajectoire rectiligne).")]
    [Min(0f)] public float missileHoming = 15f;

    [Header("Effets")]
    [Tooltip("Obsolète : le sous-marin touché joue maintenant l'effet de particules sous-marin (HuntUnderwaterExplosion).")]
    public GameObject submarineExplosionPrefab;

    [Tooltip("Échelle de l'effet de destruction du sous-marin (éclair, nuage, bulles, débris).")]
    [Min(0.01f)] public float submarineExplosionScale = 1f;

    [Tooltip("Explosion jouée quand un missile ennemi explose (abattu ou arrivé sur le joueur). Vide = sphère lumineuse simple.")]
    public GameObject missileExplosionPrefab;

    [Tooltip("Échelle de l'explosion des missiles.")]
    [Min(0.01f)] public float missileExplosionScale = 1f;

    [Tooltip("Asset de bulles bubbles_5.glb : la même traînée que les torpilles du joueur. Vide = pas de traînée.")]
    public GameObject missileBubbleAsset;

    [Tooltip("Taille et animation de la traînée de bulles des missiles ennemis.")]
    public BubbleTrailEffect.Settings missileBubbleTrail = new BubbleTrailEffect.Settings();

    [Header("Apparition")]
    [Tooltip("Probabilité relative d'apparition par rapport aux autres sous-marins.")]
    [Min(0f)] public float spawnWeight = 1f;

    [Tooltip("Nombre maximum de sous-marins de ce type en même temps.")]
    [Min(1)] public int maxAlive = 2;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (idleClip != null || prefab == null)
        {
            return;
        }

        UnityEditor.EditorApplication.delayCall += AutoAssignIdleClip;
    }

    private void AutoAssignIdleClip()
    {
        if (this == null || idleClip != null || prefab == null)
        {
            return;
        }

        string path = UnityEditor.AssetDatabase.GetAssetPath(prefab);
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        foreach (Object asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__") &&
                clip.name.ToLowerInvariant().Contains("screw"))
            {
                idleClip = clip;
                UnityEditor.EditorUtility.SetDirty(this);
                UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
                return;
            }
        }
    }
#endif
}
