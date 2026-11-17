using System;
using System.Collections.Generic;
using UnityEngine;

namespace PowerCutCrew.Hazards
{
    /// <summary>The numbers of spills and fire (filled from <c>HazardTuning</c>, or by tests).</summary>
    public struct HazardSettings
    {
        public float MinRadius, MaxRadius, RadiusPerLiter;
        public float EvaporateSeconds, BurnSeconds;
        public float MergeDistance;
        public int MaxPuddles;
        public float SparkRange, SpreadRange, SpreadDelay;
        public float GeneratorIgniteRange, GeneratorIgniteHeat;
        public float GeneratorHeatRange, GeneratorHeatPerSecond;
        public float ExtinguishSeconds;

        public static HazardSettings Defaults => new HazardSettings
        {
            MinRadius = 0.45f, MaxRadius = 1.6f, RadiusPerLiter = 0.12f,
            EvaporateSeconds = 60f, BurnSeconds = 20f,
            MergeDistance = 0.9f, MaxPuddles = 12,
            SparkRange = 1f, SpreadRange = 0.5f, SpreadDelay = 1.5f,
            GeneratorIgniteRange = 1.2f, GeneratorIgniteHeat = 90f,
            GeneratorHeatRange = 2.5f, GeneratorHeatPerSecond = 2f,
            ExtinguishSeconds = 1.6f,
        };
    }

    /// <summary>A pool of spilled fuel on the ground.</summary>
    public class Puddle
    {
        public int Id;
        public Vector2 Position;       // x, z
        public float Liters, Radius;
        public float Age;              // seconds since the last fuel landed in it
        public bool Burning;
        public float BurnedFor;
        public float Fire = 1f;        // 1 = full flames, 0 = put out
    }

    [Flags]
    public enum HazardEvent { None = 0, Ignited = 1, Spread = 2, BurnedOut = 4, Evaporated = 8, PutOut = 16 }

    /// <summary>
    /// Spills and fire (plain C#, host only, unit tested). Spilled fuel lies in puddles that grow with what lands in them and dry up after a minute. A puddle catches fire from
    /// a spark next to it, from a burning puddle that touches it, or from a generator that is nearly overheating right beside it. A fire burns for 20 seconds and is then gone,
    /// puddle and all, unless somebody sprays it out first. Nobody is ever hurt: the game only gets hotter, slower and angrier around a fire.
    /// </summary>
    public class HazardModel
    {
        private readonly HazardSettings _s;
        private readonly List<Puddle> _puddles = new List<Puddle>();
        private int _nextId = 1;

        public HazardModel(HazardSettings settings) { _s = settings; }

        public IReadOnlyList<Puddle> Puddles => _puddles;
        public int FiresStarted { get; private set; }
        public int FiresPutOut { get; private set; }
        public int FiresBurnedOut { get; private set; }
        public int Spills { get; private set; }

        public int BurningCount
        {
            get
            {
                int n = 0;
                foreach (Puddle p in _puddles) { if (p.Burning) { n++; } }
                return n;
            }
        }

        public float RadiusFor(float liters) => Mathf.Clamp(_s.MinRadius + _s.RadiusPerLiter * liters, _s.MinRadius, _s.MaxRadius);

        public void Clear()
        {
            _puddles.Clear();
        }

        public void ResetStats()
        {
            FiresStarted = FiresPutOut = FiresBurnedOut = Spills = 0;
        }

        /// <summary>Fuel lands on the ground. It joins a puddle that is close enough (which grows and is wet again), else it is a new one; the oldest dry puddle makes room when there are too many.</summary>
        public Puddle Spill(Vector2 at, float liters)
        {
            if (liters <= 0f) { return null; }
            Spills++;
            foreach (Puddle p in _puddles)
            {
                if (Vector2.Distance(p.Position, at) > p.Radius + _s.MergeDistance) { continue; }
                p.Position = Vector2.Lerp(p.Position, at, liters / (p.Liters + liters));
                p.Liters += liters;
                p.Radius = RadiusFor(p.Liters);
                p.Age = 0f;
                return p;
            }
            if (_puddles.Count >= Math.Max(1, _s.MaxPuddles))
            {
                int oldest = -1;
                for (int i = 0; i < _puddles.Count; i++)
                {
                    if (!_puddles[i].Burning && (oldest < 0 || _puddles[i].Age > _puddles[oldest].Age)) { oldest = i; }
                }
                if (oldest < 0) { return null; }   // everything is on fire: one more puddle changes nothing
                _puddles.RemoveAt(oldest);
            }
            var made = new Puddle { Id = _nextId++, Position = at, Liters = liters, Radius = RadiusFor(liters) };
            _puddles.Add(made);
            return made;
        }

        private bool Ignite(Puddle p)
        {
            if (p.Burning) { return false; }
            p.Burning = true;
            p.BurnedFor = 0f;
            p.Fire = 1f;
            FiresStarted++;
            return true;
        }

        /// <summary>A spark at a place (a breaker bang, a plug popping out, a melting cable). True when a puddle caught fire.</summary>
        public bool Spark(Vector2 at)
        {
            bool any = false;
            foreach (Puddle p in _puddles)
            {
                if (Vector2.Distance(p.Position, at) <= p.Radius + _s.SparkRange) { any |= Ignite(p); }
            }
            return any;
        }

        /// <summary>Is there fire within this distance of a point (measured to the edge of the burning puddle)?</summary>
        public bool FireNear(Vector2 at, float range)
        {
            foreach (Puddle p in _puddles)
            {
                if (p.Burning && Vector2.Distance(p.Position, at) <= p.Radius + range) { return true; }
            }
            return false;
        }

        /// <summary>Degrees per second a fire adds to a generator standing at this place.</summary>
        public float GeneratorHeat(Vector2 generator)
        {
            float heat = 0f;
            foreach (Puddle p in _puddles)
            {
                if (p.Burning && Vector2.Distance(p.Position, generator) <= p.Radius + _s.GeneratorHeatRange) { heat += _s.GeneratorHeatPerSecond * p.Fire; }
            }
            return heat;
        }

        /// <summary>Spray at a place: every fire within range loses strength; a fire at zero is out and its puddle is gone under the foam. Returns true while there was something to spray.</summary>
        public bool Extinguish(Vector2 at, float range, float dt, out HazardEvent events)
        {
            events = HazardEvent.None;
            bool hit = false;
            for (int i = _puddles.Count - 1; i >= 0; i--)
            {
                Puddle p = _puddles[i];
                if (!p.Burning || Vector2.Distance(p.Position, at) > p.Radius + range) { continue; }
                hit = true;
                p.Fire -= dt / Mathf.Max(0.05f, _s.ExtinguishSeconds);
                if (p.Fire > 0f) { continue; }
                _puddles.RemoveAt(i);
                FiresPutOut++;
                events |= HazardEvent.PutOut;
            }
            return hit;
        }

        /// <summary>Advance by dt. The generator matters twice: nearly overheating it lights a puddle beside it, and puddles dry and fires burn down whether it runs or not.</summary>
        public HazardEvent Tick(float dt, Vector2 generator, float generatorHeat)
        {
            HazardEvent events = HazardEvent.None;
            for (int i = _puddles.Count - 1; i >= 0; i--)
            {
                Puddle p = _puddles[i];
                if (p.Burning)
                {
                    p.BurnedFor += dt;
                    if (p.BurnedFor >= _s.BurnSeconds)
                    {
                        _puddles.RemoveAt(i);
                        FiresBurnedOut++;
                        events |= HazardEvent.BurnedOut;
                    }
                    continue;
                }
                p.Age += dt;
                if (p.Age >= _s.EvaporateSeconds)
                {
                    _puddles.RemoveAt(i);
                    events |= HazardEvent.Evaporated;
                    continue;
                }
                if (generatorHeat > _s.GeneratorIgniteHeat && Vector2.Distance(p.Position, generator) <= p.Radius + _s.GeneratorIgniteRange && Ignite(p)) { events |= HazardEvent.Ignited; }
            }
            // fire walks from puddle to puddle
            foreach (Puddle burning in _puddles)
            {
                if (!burning.Burning || burning.BurnedFor < _s.SpreadDelay) { continue; }
                foreach (Puddle other in _puddles)
                {
                    if (other.Burning || Vector2.Distance(other.Position, burning.Position) > other.Radius + burning.Radius + _s.SpreadRange) { continue; }
                    if (Ignite(other)) { events |= HazardEvent.Spread; }
                }
            }
            return events;
        }
    }

    /// <summary>The extinguisher's charge (plain C#, unit tested): six seconds of spray, refilled at the crate.</summary>
    public class ExtinguisherCharge
    {
        public ExtinguisherCharge(float seconds) { Capacity = Math.Max(0.1f, seconds); Left = Capacity; }

        public float Capacity { get; }
        public float Left { get; private set; }
        public bool Empty => Left <= 0f;
        public float Fraction => Left / Capacity;

        /// <summary>Spray for dt. Returns the seconds that really came out.</summary>
        public float Spray(float dt)
        {
            float used = Math.Min(Left, Math.Max(0f, dt));
            Left -= used;
            return used;
        }

        public void Refill() => Left = Capacity;
    }
}
