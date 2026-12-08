using PowerCutCrew.Core;
using System.Collections.Generic;
using PowerCutCrew.Cables;
using PowerCutCrew.Generator;
using PowerCutCrew.Net;
using UnityEngine;

namespace PowerCutCrew.Buildings
{
    /// <summary>
    /// Host only: ticks the street's buildings together (the shift calls it). It feeds each building's demand into the power grid (so the generator
    /// sees the load), asks the grid whether each building has power, pays money, shows the neighbors' speech bubbles and counts the events.
    /// </summary>
    public class BuildingDirector
    {
        private readonly BuildingGroup _group;
        private readonly List<BuildingNet> _buildings = new List<BuildingNet>();
        private readonly System.Random _rng;
        private bool[] _powered;
        private bool[] _wasUnpowered;
        private BuildingEvent[] _events;

        /// <param name="extraRequesting">Buildings that may ask at once on top of the tuning's number (later shifts of a run); the solo preset still caps it.</param>
        public BuildingDirector(int seed, int extraRequesting = 0)
        {
            _group = new BuildingGroup(SoloTuning.RequestingFor(BuildingTuning.Instance.MaxRequesting + Mathf.Max(0, extraRequesting)));
            _rng = new System.Random(seed);
            var found = new List<BuildingNet>();
            foreach (BuildingNet b in BuildingNet.All)
            {
                if (b != null && b.IsServer && b.Model != null && b.Active) { found.Add(b); }   // a vacant slot sits the shift out
            }
            found.Sort((a, b) => a.Index.CompareTo(b.Index));
            foreach (BuildingNet b in found)
            {
                _buildings.Add(b);
                _group.Add(b.Model);
            }
            _powered = new bool[_buildings.Count];
            _wasUnpowered = new bool[_buildings.Count];
            _events = new BuildingEvent[_buildings.Count];
        }

        public BuildingGroup Group => _group;
        public IReadOnlyList<BuildingNet> Buildings => _buildings;

        /// <summary>The shift begins: fresh schedules.</summary>
        public void Begin()
        {
            _group.StartAll();
            PublishAll();
        }

        /// <summary>The shift is over (or the street is reset): nothing requests, nothing is drawn, no speech bubbles.</summary>
        public void End()
        {
            _group.StopAll();
            GeneratorNet gen = GeneratorNet.Instance;
            foreach (BuildingNet b in _buildings)
            {
                if (gen != null) { gen.Grid.SetDraw(b.Index, 0f); }
                b.HostClearBubble();
            }
            PublishAll();
        }

        private void PublishAll()
        {
            foreach (BuildingNet b in _buildings) { b.HostPublishNow(); }
        }

        /// <summary>Advance the buildings by dt. Returns the money they paid in this tick.</summary>
        public float Tick(float dt)
        {
            GeneratorNet gen = GeneratorNet.Instance;
            for (int i = 0; i < _buildings.Count; i++)
            {
                BuildingNet b = _buildings[i];
                _powered[i] = gen != null && gen.Feeds(b.Index);
            }
            float money = _group.Tick(dt, _powered, _events);
            for (int i = 0; i < _buildings.Count; i++)
            {
                BuildingNet b = _buildings[i];
                if (gen != null) { gen.Grid.SetDraw(b.Index, b.Model.Amps); }
                if (b.Model.Requesting && !_powered[i]) { AttributeDark(b, gen, dt); }
                HandleEvents(b, _events[i]);

                // a Requesting building that was in the dark and now has power again: somebody re-plugged it (a sputtering engine's dips are not a re-plug)
                bool dark = b.Model.Requesting && !_powered[i] && (gen == null || !gen.InDip);
                if (_wasUnpowered[i] && b.Model.Requesting && _powered[i]) { NetMetrics.Count("replugs"); }
                _wasUnpowered[i] = dark;
                b.HostPublish();
            }
            return money;
        }

        /// <summary>
        /// Diagnostics for bot runs: why a building that wants power is in the dark right now. The seconds go into the metrics as sum_dark_&lt;cause&gt;: the generator is not running
        /// (off, out of fuel, overheated), a breakdown (a dip of the sputtering engine, the tripped outlet), or cable handling (no plug taken to this building yet, a plug in somebody's
        /// hand on its way, the cable snapped or melted and the reel is still empty).
        /// </summary>
        private static void AttributeDark(BuildingNet b, GeneratorNet gen, float dt)
        {
            string cause;
            PowerSocket socket = b.Socket;
            if (gen == null || gen.State != GeneratorState.Running) { cause = "generator_" + (gen != null ? gen.State.ToString() : "none"); }
            else if (socket != null && socket.Occupied)
            {
                cause = gen.Grid.IsTripped(b.Index >= 0 && gen.Grid.OutletOf(b.Index) >= 0 ? gen.Grid.OutletOf(b.Index) : -1) ? "breaker" : (gen.InDip ? "sputter" : "other");
            }
            else
            {
                bool inHand = false, snapped = false;
                foreach (CableNet c in CableNet.All)
                {
                    if (c == null || !c.IsServer) { continue; }
                    if (c.State == CableState.Held) { inHand = true; }
                    if (c.State == CableState.Snapped) { snapped = true; }
                }
                cause = inHand ? "cable_in_hand" : (snapped ? "cable_snapped_waiting_for_reel" : "no_plug_taken");
            }
            NetMetrics.Accumulate("dark_" + cause, dt);
        }

        private void HandleEvents(BuildingNet b, BuildingEvent e)
        {
            if (e == BuildingEvent.None) { return; }
            if ((e & BuildingEvent.SpikeStarted) != 0) { NetMetrics.Count("spikes"); }
            if ((e & BuildingEvent.BecameAngry) != 0) { NetMetrics.Count("angryBuildings"); }
            // one line at a time per building: the most important trigger wins
            if ((e & BuildingEvent.Recovered) != 0) { NetMetrics.Count("recoveredBuildings"); b.HostShowBubble(BubbleTrigger.Recovered, _rng); return; }
            if ((e & BuildingEvent.BecameAngry) != 0) { b.HostShowBubble(BubbleTrigger.Angry, _rng); }
            else if ((e & BuildingEvent.SpikeStarted) != 0) { b.HostShowBubble(BubbleTrigger.Spike, _rng); }
            else if ((e & BuildingEvent.UnpoweredLong) != 0) { b.HostShowBubble(BubbleTrigger.Unpowered, _rng); }
            else if ((e & BuildingEvent.RequestStarted) != 0) { b.HostShowBubble(BubbleTrigger.Request, _rng); }
        }
    }
}
