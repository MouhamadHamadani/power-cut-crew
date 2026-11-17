using PowerCutCrew.Fuel;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>Host: a can that lands hard while it is nearly full spills some of its fuel where it hit.</summary>
    public class CanSpillSensor : MonoBehaviour
    {
        private FuelCan _can;
        private float _nextSpill;

        private void Awake() => _can = GetComponent<FuelCan>();

        private void OnCollisionEnter(Collision collision)
        {
            HazardNet net = HazardNet.Instance;
            if (_can == null || net == null || !net.IsServer || !_can.IsSpawned || _can.Item.IsHeld || Time.time < _nextSpill || collision.contactCount == 0) { return; }
            HazardTuning t = HazardTuning.Instance;
            float liters = t.ImpactSpill(collision.relativeVelocity.magnitude, _can.Amount, _can.Capacity);
            if (liters <= 0f) { return; }
            _nextSpill = Time.time + t.ImpactCooldown;
            net.HostSpill(collision.GetContact(0).point, _can.HostTake(liters));
            NetMetrics.Count("spilledCans");
        }
    }
}
