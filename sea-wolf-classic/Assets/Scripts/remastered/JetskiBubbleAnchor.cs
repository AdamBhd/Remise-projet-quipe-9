using UnityEngine;

/// <summary>
/// Point d'attache du sillage de bulles d'un jetski (Sea Wolf Remastered) : il reste à l'arrière du jetski et suit la
/// hauteur des vagues de la mer (EscapeOcean), pour que les bulles restent dans l'eau au lieu de flotter au-dessus.
/// </summary>
public class JetskiBubbleAnchor : MonoBehaviour
{
    [Tooltip("Hauteur par rapport à la surface de l'eau (mètres, négatif = sous la surface)")]
    public float heightOffset;

    private void Update() => Follow();

    public void Follow()
    {
        EscapeOcean ocean = EscapeOcean.Active;
        if (ocean == null) return;
        Vector3 position = transform.position;
        position.y = ocean.HeightAt(position) + heightOffset;
        transform.position = position;
    }
}
