using PowerCutCrew.Buildings;
using PowerCutCrew.Cables;
using UnityEngine;

namespace PowerCutCrew.Shift
{
    /// <summary>
    /// A heat icon on the screen-space marker system for every cable that passes the marker heat (70): the same flashing marker as a building in the dark, with an edge arrow when the
    /// cable is out of view. One marker anchor per outlet; each follows its cable (the plug in its socket, or wherever the plug is).
    /// </summary>
    public class CableHeatMarkers : MonoBehaviour
    {
        /// <summary>The icon after the three breakdowns in the marker prefab (wrench 0, belt 1, breaker 2, heat 3).</summary>
        public const int HeatIcon = 3;

        [SerializeField] private BuildingMarker[] _markers = new BuildingMarker[4];

        public BuildingMarker MarkerOf(int outlet) => _markers[outlet];

        private void Update()
        {
            for (int outlet = 0; outlet < _markers.Length; outlet++)
            {
                BuildingMarker m = _markers[outlet];
                if (m == null) { continue; }
                CableNet cable = CableNet.ForOutlet(outlet);
                if (cable != null && cable.IsSpawned && cable.Heat >= CableTuning.Instance.MarkerHeat && !cable.HasMelted)
                {
                    m.transform.position = cable.transform.position + Vector3.up * 1.6f;
                    m.ShowBreakdown(HeatIcon, "cab.marker.hot", "cab.marker.hot.fix");
                }
                else { m.Hide(); }
            }
        }
    }
}
