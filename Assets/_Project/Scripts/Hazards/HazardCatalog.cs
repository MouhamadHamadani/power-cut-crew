using Unity.Netcode;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>The network prefabs of the hazards. Loaded from Resources/HazardCatalog.</summary>
    [CreateAssetMenu(menuName = "Power Cut Crew/Config/Hazard Catalog", fileName = "HazardCatalog")]
    public class HazardCatalog : ScriptableObject
    {
        public NetworkObject Manager;
        public NetworkObject Extinguisher;
    }
}
