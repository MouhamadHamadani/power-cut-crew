using System;

namespace PowerCutCrew.Shift
{
    /// <summary>The one thing that can happen during a shift. Proposed in Prompt 10.</summary>
    public enum ShiftEventKind : byte { None = 0, Heatwave = 1, Football = 2, Sabotage = 3 }

    /// <summary>The numbers of the shift events (filled from <c>ShiftTuning</c>, or by tests).</summary>
    public struct ShiftEventSettings
    {
        public float HeatwaveSeconds, HeatwaveDemand, HeatwaveCooling;
        public float FootballSeconds, FootballAnger, FootballBonus, FootballUptime;
        public float SabotageDelay;
        public float StartMinShare, StartMaxShare;

        public static ShiftEventSettings Defaults => new ShiftEventSettings
        {
            HeatwaveSeconds = 90f, HeatwaveDemand = 1.35f, HeatwaveCooling = 0.8f,
            FootballSeconds = 60f, FootballAnger = 2f, FootballBonus = 1.5f, FootballUptime = 90f,
            SabotageDelay = 8f,
            StartMinShare = 0.2f, StartMaxShare = 0.5f,
        };
    }

    /// <summary>What an event did in one tick.</summary>
    public struct EventStep
    {
        public bool Started, Ended;
        /// <summary>Sabotage: the moment the cable is cut or the breaker tripped.</summary>
        public bool Strike;
        /// <summary>Football final: extra money for keeping the street lit through it (0 when the uptime was too low).</summary>
        public float Bonus;
    }

    /// <summary>
    /// The shift's event (plain C#, host only, unit tested): at most one per shift, none on the first shift of a run, never the same one twice in a row, picked and timed by a
    /// seeded random generator. A heatwave makes every building draw more and the generator cool worse; a football final makes everybody ask for power at once, doubles how fast
    /// they lose patience and pays a bonus when the street stayed lit; a rival crew warns, then cuts a cable or trips the breaker.
    /// </summary>
    public class ShiftEventDirector
    {
        private readonly ShiftEventSettings _s;
        private readonly Random _rng;
        private float _clock, _requesting, _powered, _earned;
        private bool _struck;

        public ShiftEventDirector(ShiftEventSettings settings, int seed)
        {
            _s = settings;
            _rng = new Random(seed);
        }

        public ShiftEventKind Kind { get; private set; }
        public bool Active { get; private set; }
        public bool Over { get; private set; }
        public float StartsAt { get; private set; }
        public float TimeLeft { get; private set; }

        public float DemandScale => Active && Kind == ShiftEventKind.Heatwave ? _s.HeatwaveDemand : 1f;
        public float CoolingScale => Active && Kind == ShiftEventKind.Heatwave ? _s.HeatwaveCooling : 1f;
        public float AngerScale => Active && Kind == ShiftEventKind.Football ? _s.FootballAnger : 1f;
        public bool EverybodyAsks => Active && Kind == ShiftEventKind.Football;

        /// <summary>The uptime (percent) of the event so far: powered seconds over wanted seconds (100 when nobody wanted anything).</summary>
        public float EventUptime => _requesting <= 0f ? 100f : _powered / _requesting * 100f;

        public float Duration(ShiftEventKind kind)
        {
            switch (kind)
            {
                case ShiftEventKind.Heatwave: return _s.HeatwaveSeconds;
                case ShiftEventKind.Football: return _s.FootballSeconds;
                case ShiftEventKind.Sabotage: return _s.SabotageDelay;
                default: return 0f;
            }
        }

        public static ShiftEventKind Parse(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "heatwave": return ShiftEventKind.Heatwave;
                case "football": return ShiftEventKind.Football;
                case "sabotage": return ShiftEventKind.Sabotage;
                default: return ShiftEventKind.None;
            }
        }

        public static string Name(ShiftEventKind kind) => kind.ToString().ToLowerInvariant();

        /// <summary>The event of a shift: none on the first shift of a run, otherwise one of the three, never the one of the shift before. A forced kind (the -event argument) always wins.</summary>
        public ShiftEventKind Pick(int shiftInRun, ShiftEventKind previous, ShiftEventKind forced = ShiftEventKind.None)
        {
            if (forced != ShiftEventKind.None) { return forced; }
            if (shiftInRun <= 1) { return ShiftEventKind.None; }
            ShiftEventKind pick;
            do { pick = (ShiftEventKind)(1 + _rng.Next(3)); } while (pick == previous);
            return pick;
        }

        /// <summary>Plan the event for a shift of this length. It starts between the two shares of the shift and always has room to finish.</summary>
        public void Begin(ShiftEventKind kind, float shiftSeconds, float forcedAt = -1f)
        {
            Kind = kind;
            Active = false;
            Over = kind == ShiftEventKind.None;
            _struck = false;
            _clock = _requesting = _powered = _earned = 0f;
            TimeLeft = 0f;
            float share = _s.StartMinShare + (_s.StartMaxShare - _s.StartMinShare) * (float)_rng.NextDouble();
            float latest = Math.Max(1f, shiftSeconds - Duration(kind) - 5f);
            StartsAt = forcedAt >= 0f ? forcedAt : Math.Min(latest, Math.Max(1f, shiftSeconds * share));
        }

        /// <summary>Advance by dt with what the street did in this tick: seconds of wanted power, seconds of it delivered, and the money earned.</summary>
        public EventStep Tick(float dt, float requestingSeconds, float poweredSeconds, float earned)
        {
            var step = new EventStep();
            if (Over) { return step; }
            _clock += dt;
            if (!Active)
            {
                if (_clock < StartsAt) { return step; }
                Active = true;
                TimeLeft = Duration(Kind);
                step.Started = true;
                return step;
            }
            _requesting += requestingSeconds;
            _powered += poweredSeconds;
            _earned += earned;
            TimeLeft -= dt;
            if (Kind == ShiftEventKind.Sabotage && !_struck && TimeLeft <= 0f)
            {
                _struck = true;
                step.Strike = true;
            }
            if (TimeLeft > 0f) { return step; }
            TimeLeft = 0f;
            if (Kind == ShiftEventKind.Football && EventUptime >= _s.FootballUptime) { step.Bonus = _earned * (_s.FootballBonus - 1f); }
            Active = false;
            Over = true;
            step.Ended = true;
            return step;
        }

        /// <summary>The shift ended or the street was reset: nothing is active any more.</summary>
        public void Stop()
        {
            Active = false;
            Over = true;
            TimeLeft = 0f;
        }
    }

    /// <summary>The numbers of a run (filled from <c>ShiftTuning</c>, or by tests).</summary>
    public struct RunSettings
    {
        public int Shifts;
        public float DemandPerShift;
        public int ExtraRequestEvery;

        public static RunSettings Defaults => new RunSettings { Shifts = 5, DemandPerShift = 0.04f, ExtraRequestEvery = 2 };
    }

    /// <summary>What the end-of-run screen shows.</summary>
    public struct RunTotals
    {
        public int Shifts, TotalMoney, BreakdownsFixed, CablesMelted, FiresPutOut;
        public float AverageUptime;
        public int BestShift, WorstShift;
        public float BestUptime, WorstUptime;
    }

    /// <summary>
    /// A run: five shifts that get harder (plain C#, host only, unit tested). Every shift the buildings draw 4 % more than in the shift before (compounding), and every second shift one more
    /// building may ask for power at the same time. The run adds up what the shifts did for the end-of-run screen.
    /// </summary>
    public class RunModel
    {
        private readonly RunSettings _s;
        private float _uptimeSum;

        public RunModel(RunSettings settings)
        {
            _s = settings;
            _s.Shifts = Math.Max(1, _s.Shifts);
            Reset();
        }

        public int Length => _s.Shifts;
        public int Completed { get; private set; }
        public bool Finished => Completed >= _s.Shifts;

        /// <summary>The shift that is being played, or will be next: 1 to <see cref="Length"/>.</summary>
        public int ShiftInRun => Math.Min(_s.Shifts, Completed + 1);

        public RunTotals Totals { get; private set; }

        public float DemandScale(int shiftInRun) => (float)Math.Pow(1.0 + _s.DemandPerShift, Math.Max(0, shiftInRun - 1));

        public int ExtraRequests(int shiftInRun) => _s.ExtraRequestEvery <= 0 ? 0 : Math.Max(0, shiftInRun - 1) / _s.ExtraRequestEvery;

        public void Reset()
        {
            Completed = 0;
            _uptimeSum = 0f;
            Totals = new RunTotals { BestShift = 0, WorstShift = 0, BestUptime = -1f, WorstUptime = 101f };
        }

        /// <summary>A shift of the run is over. True when it was the last one.</summary>
        public bool Add(float uptimePercent, int money, int breakdownsFixed, int cablesMelted, int firesPutOut)
        {
            if (Finished) { Reset(); }
            Completed++;
            _uptimeSum += uptimePercent;
            RunTotals t = Totals;
            t.Shifts = Completed;
            t.TotalMoney += money;
            t.BreakdownsFixed += breakdownsFixed;
            t.CablesMelted += cablesMelted;
            t.FiresPutOut += firesPutOut;
            t.AverageUptime = _uptimeSum / Completed;
            if (uptimePercent > t.BestUptime) { t.BestUptime = uptimePercent; t.BestShift = Completed; }
            if (uptimePercent < t.WorstUptime) { t.WorstUptime = uptimePercent; t.WorstShift = Completed; }
            Totals = t;
            return Finished;
        }
    }
}
