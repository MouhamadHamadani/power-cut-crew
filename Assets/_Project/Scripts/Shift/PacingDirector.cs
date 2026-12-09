using System;

namespace PowerCutCrew.Shift
{
    /// <summary>The minor problem the pacing director picks when the crew has nothing to do.</summary>
    public enum PacingAction : byte { None = 0, DemandBump = 1, Leak = 2, EarlyWindow = 3, EarlyBreakdown = 4 }

    /// <summary>The numbers of the pacing director (filled from <c>PacingTuning</c>, or by tests).</summary>
    public struct PacingSettings
    {
        public float QuietSecondsShiftOne, QuietSecondsLater, MinGapSeconds, GraceSeconds;

        public static PacingSettings Defaults => new PacingSettings { QuietSecondsShiftOne = 35f, QuietSecondsLater = 22f, MinGapSeconds = 15f, GraceSeconds = 20f };
    }

    /// <summary>What the pacing director looks at each step. The host fills it from the shift, the buildings, the breakdowns and the hazards.</summary>
    public struct PacingInputs
    {
        /// <summary>The shift is running (not the countdown, not the summary).</summary>
        public bool Running;
        public float ShiftSeconds;
        /// <summary>1 for the first shift of a run.</summary>
        public int ShiftInRun;
        // what makes a moment not quiet
        public bool BreakdownActive, HazardActive, UnmetRequest, AngryBuilding;
        // what the director may do right now
        public bool CanBump, CanLeak, CanOpenWindow, CanBreakdown;
    }

    /// <summary>
    /// No long silent moments (plain C#, host only, unit tested). A moment is quiet when nothing is broken, nothing burns or leaks, no building waits for power and none is Angry.
    /// When the quiet lasts <see cref="PacingSettings.QuietSecondsShiftOne"/> (shift 1) or <see cref="PacingSettings.QuietSecondsLater"/> seconds, it picks ONE minor problem with a
    /// seeded random generator, among the ones that are possible right now. Never during the grace period, never twice within the minimum gap. It never decides how a problem
    /// is applied: the host does, through the other directors' own rules.
    /// </summary>
    public class PacingDirector
    {
        private readonly PacingSettings _s;
        private readonly Random _rng;
        private float _quiet, _lastEvent = float.NegativeInfinity;

        public PacingDirector(PacingSettings settings, int seed)
        {
            _s = settings;
            _rng = new Random(seed);
        }

        /// <summary>Seconds of quiet so far (since the last problem of any kind).</summary>
        public float Quiet => _quiet;

        /// <summary>The longest quiet stretch of this shift (s), also counting the one that is still going.</summary>
        public float LongestQuiet { get; private set; }

        public int Events { get; private set; }

        /// <summary>-pacing off: the quiet is still measured, but nothing is ever picked.</summary>
        public bool Muted { get; set; }

        /// <summary>Scales the quiet time before the first event (the gentle first shift of the tutorial waits longer).</summary>
        public float FirstEventScale { get; set; } = 1f;

        public void Reset()
        {
            _quiet = 0f;
            _lastEvent = float.NegativeInfinity;
            LongestQuiet = 0f;
            Events = 0;
        }

        public float QuietNeeded(int shiftInRun) => (shiftInRun <= 1 ? _s.QuietSecondsShiftOne : _s.QuietSecondsLater) * (Events == 0 ? FirstEventScale : 1f);

        public PacingAction Tick(float dt, in PacingInputs i)
        {
            if (!i.Running) { return PacingAction.None; }
            bool busy = i.BreakdownActive || i.HazardActive || i.UnmetRequest || i.AngryBuilding;
            if (busy) { _quiet = 0f; return PacingAction.None; }
            _quiet += dt;
            if (_quiet > LongestQuiet) { LongestQuiet = _quiet; }
            if (Muted || i.ShiftSeconds < _s.GraceSeconds) { return PacingAction.None; }
            if (i.ShiftSeconds - _lastEvent < _s.MinGapSeconds) { return PacingAction.None; }
            if (_quiet < QuietNeeded(i.ShiftInRun)) { return PacingAction.None; }

            var options = new PacingAction[4];
            int n = 0;
            if (i.CanBump) { options[n++] = PacingAction.DemandBump; }
            if (i.CanLeak) { options[n++] = PacingAction.Leak; }
            if (i.CanOpenWindow) { options[n++] = PacingAction.EarlyWindow; }
            if (i.CanBreakdown) { options[n++] = PacingAction.EarlyBreakdown; }
            if (n == 0) { return PacingAction.None; }
            PacingAction pick = options[_rng.Next(n)];
            _lastEvent = i.ShiftSeconds;
            _quiet = 0f;
            Events++;
            return pick;
        }
    }
}
