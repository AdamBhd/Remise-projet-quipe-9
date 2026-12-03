using UnityEngine;

/// <summary>
/// Rampe de saut flottante de Sea Wolf Escape (bonus), posée à la surface par EscapeObstacleSpawner sur un passage
/// praticable. Elle recule avec le décor et flotte sur ses pontons ; le sous-marin qui la touche à la surface la
/// gravit puis s'envole par-dessus une longue portion du parcours (EscapeSubmarine.TryLaunchFromRamp). En plongée, il
/// passe dessous. Elle ne tue pas : son collider en trigger ne couvre que le tablier, au-dessus de l'eau. Il est sur le
/// calque « EscapeRamp » et ne détecte que la sonde de rampe du sous-marin (même calque), plus longue que sa hitbox :
/// le saut se déclenche dès que le nez touche le bas de la rampe.
/// Origine de l'objet : milieu du bord d'attaque (le bas de la rampe), à la hauteur de surface du sous-marin.
/// </summary>
public class EscapeRamp : MonoBehaviour
{
    [Tooltip("Largeur occupée, en mètres (pontons compris) : les obstacles de la rangée gardent leurs distances")]
    [SerializeField, Min(0.5f)] private float width = 5f;

    [Tooltip("Hauteur du tablier au-dessus de la surface (m) selon la distance depuis le bord d'attaque (m), au milieu de la rampe")]
    [SerializeField] private AnimationCurve profile = AnimationCurve.Linear(0f, 0f, 10f, 3f);

    [Tooltip("Distance derrière la caméra où la rampe est retirée")]
    [SerializeField] private float despawnZ = -40f;

    public float Width => width;

    /// <summary>Longueur de la rampe (m), du bord d'attaque au tremplin.</summary>
    public float Length => profile.length > 0 ? profile[profile.length - 1].time : 0f;

    /// <summary>Position du tremplin (haut de la rampe) le long du canyon.</summary>
    public float EndZ => transform.position.z + Length;

    /// <summary>Hauteur du tablier au-dessus de la surface, au droit de cette position le long du canyon.</summary>
    public float HeightAt(float worldZ) => Mathf.Max(0f, profile.Evaluate(Mathf.Clamp(worldZ - transform.position.z, 0f, Length)));

    /// <summary>Pente du tablier au tremplin (mètres de hauteur par mètre parcouru) : direction du décollage.</summary>
    public float EndSlope
    {
        get
        {
            float length = Length;
            float step = Mathf.Min(0.75f, length * 0.5f);
            return step > 0f ? Mathf.Max(0f, (profile.Evaluate(length) - profile.Evaluate(length - step)) / step) : 0f;
        }
    }

    /// <summary>
    /// Hauteur du tablier prolongée au-delà du tremplin par sa tangente (EndSlope) : la trajectoire de la coque qui
    /// dépasse le bord continue tout droit au lieu de retomber.
    /// </summary>
    public float DeckHeightAt(float worldZ)
    {
        float beyond = worldZ - EndZ;
        return beyond > 0f ? HeightAt(EndZ) + EndSlope * beyond : HeightAt(worldZ);
    }

    private void Update()
    {
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (flow == null) return;
        transform.position += Vector3.back * (flow.Scroller.Speed * Time.deltaTime);
        if (transform.position.z + Length < despawnZ) Destroy(gameObject);
    }

    private void OnTriggerEnter(Collider other)
    {
        EscapeSubmarine submarine = other.GetComponentInParent<EscapeSubmarine>();
        EscapeGameFlow flow = EscapeGameFlow.Instance;
        if (submarine == null || flow == null || flow.Current != EscapeGameFlow.State.Playing) return;
        submarine.TryLaunchFromRamp(this);
    }
}
