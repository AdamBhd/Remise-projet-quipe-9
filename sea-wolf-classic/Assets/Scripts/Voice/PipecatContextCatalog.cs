using UnityEngine;

namespace SeaWolf.Voice
{
    /// <summary>Build-retained reference to the existing catalog, available without a launcher manager.</summary>
    [CreateAssetMenu(menuName = "SeaWolf/Voice/Context Catalog")]
    public sealed class PipecatContextCatalog : ScriptableObject
    {
        public GameCatalog catalog;
    }
}
