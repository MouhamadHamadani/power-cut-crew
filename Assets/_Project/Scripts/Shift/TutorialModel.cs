using System;

namespace PowerCutCrew.Shift
{
    /// <summary>The guided first-shift steps (Prompt 13 E1). They advance by themselves when the replicated game state shows they are done.</summary>
    public enum TutorialStep : byte
    {
        StartShift = 0, Flashlight = 1, WalkToGenerator = 2, Fuel = 3, PullCord = 4, TakePlug = 5, PlugIn = 6, Watch = 7, Done = 8,
    }

    /// <summary>The contextual one-time tips, one bit each in the saved "seen" set.</summary>
    public enum TutorialTip : byte { Sputter = 0, Belt = 1, Breaker = 2, Fire = 3, Angry = 4, CableHot = 5, NewBuilding = 6, Shop = 7 }

    /// <summary>What this player's machine sees right now (filled from replicated state, never from the player's own clicks).</summary>
    public struct TutorialInputs
    {
        /// <summary>The shift is past the lobby (countdown, running, summary).</summary>
        public bool ShiftStarted;
        /// <summary>The shift is running.</summary>
        public bool ShiftRunning;
        public bool FlashlightOn;
        /// <summary>Metres from this player to the generator.</summary>
        public float DistanceToGenerator;
        public float TankFuelFraction;
        public bool GeneratorRunning;
        /// <summary>This player holds a cable plug, or one is plugged in.</summary>
        public bool PlugHeldOrPlugged;
        /// <summary>A building is powered through a socket.</summary>
        public bool AnyBuildingPowered;
        // the contextual tips
        public bool SputterActive, BeltActive, BreakerActive, FireActive, AngryBuilding, CableHot, BuildingJoined, ShopOpen;
    }

    /// <summary>The numbers of the tutorial (filled from <c>TutorialTuning</c>, or by tests).</summary>
    public struct TutorialSettings
    {
        /// <summary>The walk step is done within this many metres of the generator.</summary>
        public float NearGeneratorMeters;
        /// <summary>The tank counts as fuelled above this share.</summary>
        public float FuelledFraction;
        /// <summary>The last step stays this long once a building is powered (s).</summary>
        public float WatchSeconds;

        public static TutorialSettings Defaults => new TutorialSettings { NearGeneratorMeters = 4f, FuelledFraction = 0.05f, WatchSeconds = 6f };
    }

    /// <summary>
    /// The tutorial's step machine (plain C#, unit tested; the UI is local to each player and never blocks the shift). The current step is always the first one that is not done
    /// yet, and it never goes back: a step that is already done (a teammate started the generator) is skipped, and a player who joins late jumps to the right step. After the
    /// steps come contextual tips: the first time each thing happens, once, remembered in a saved set.
    /// </summary>
    public class TutorialModel
    {
        private readonly TutorialSettings _s;
        private bool _flashlightUsed, _nearGenerator;
        private float _watching;
        private int _seen;

        public TutorialModel(TutorialSettings settings, int seenTips = 0)
        {
            _s = settings;
            _seen = seenTips;
            Step = TutorialStep.StartShift;
        }

        public TutorialStep Step { get; private set; }
        public bool Skipped { get; private set; }

        /// <summary>The steps are over (done, or skipped).</summary>
        public bool Finished => Skipped || Step == TutorialStep.Done;

        /// <summary>The tips that were shown, as a bit set (save it).</summary>
        public int SeenTips => _seen;

        public bool HasSeen(TutorialTip tip) => (_seen & (1 << (int)tip)) != 0;

        /// <summary>The steps are not wanted here (already seen): straight to the contextual tips.</summary>
        public void FinishSteps() { Step = TutorialStep.Done; }

        /// <summary>Development tool (doc screenshots): put the tutorial on a step directly.</summary>
        public void ForceStep(TutorialStep step) { Step = step; }

        /// <summary>The player skipped the tutorial (one key, shown on screen): nothing more is shown, tips included.</summary>
        public void Skip() { Skipped = true; }

        public void MarkSeen(TutorialTip tip) => _seen |= 1 << (int)tip;

        /// <summary>The step is already done by the state (so it is skipped, or finished by itself).</summary>
        private bool IsDone(TutorialStep step, in TutorialInputs i)
        {
            switch (step)
            {
                case TutorialStep.StartShift: return i.ShiftStarted;
                case TutorialStep.Flashlight: return _flashlightUsed || i.GeneratorRunning;   // nobody needs the light once the street is working
                case TutorialStep.WalkToGenerator: return _nearGenerator || i.GeneratorRunning;
                case TutorialStep.Fuel: return i.TankFuelFraction >= _s.FuelledFraction || i.GeneratorRunning;
                case TutorialStep.PullCord: return i.GeneratorRunning;
                case TutorialStep.TakePlug: return i.PlugHeldOrPlugged || i.AnyBuildingPowered;
                case TutorialStep.PlugIn: return i.AnyBuildingPowered;
                case TutorialStep.Watch: return _watching >= _s.WatchSeconds;
                default: return true;
            }
        }

        /// <summary>Advance by dt. True when the step changed.</summary>
        public bool Tick(float dt, in TutorialInputs i)
        {
            if (Finished) { return false; }
            if (i.FlashlightOn) { _flashlightUsed = true; }
            if (i.DistanceToGenerator <= _s.NearGeneratorMeters) { _nearGenerator = true; }
            if (i.AnyBuildingPowered && i.ShiftRunning) { _watching += dt; }
            TutorialStep before = Step;
            while (Step != TutorialStep.Done && IsDone(Step, i)) { Step++; }
            return Step != before;
        }

        /// <summary>
        /// The contextual tip to show now, or null. Only after the steps are over, only while the shift runs, only the first time each thing happens; showing it is up to the
        /// caller, which then calls <see cref="MarkSeen"/>.
        /// </summary>
        public TutorialTip? NextTip(in TutorialInputs i)
        {
            if (Skipped || Step != TutorialStep.Done || !i.ShiftRunning && !i.ShopOpen) { return null; }
            if (i.FireActive && !HasSeen(TutorialTip.Fire)) { return TutorialTip.Fire; }
            if (i.SputterActive && !HasSeen(TutorialTip.Sputter)) { return TutorialTip.Sputter; }
            if (i.BeltActive && !HasSeen(TutorialTip.Belt)) { return TutorialTip.Belt; }
            if (i.BreakerActive && !HasSeen(TutorialTip.Breaker)) { return TutorialTip.Breaker; }
            if (i.AngryBuilding && !HasSeen(TutorialTip.Angry)) { return TutorialTip.Angry; }
            if (i.CableHot && !HasSeen(TutorialTip.CableHot)) { return TutorialTip.CableHot; }
            if (i.BuildingJoined && !HasSeen(TutorialTip.NewBuilding)) { return TutorialTip.NewBuilding; }
            if (i.ShopOpen && !HasSeen(TutorialTip.Shop)) { return TutorialTip.Shop; }
            return null;
        }

        public static string StepKey(TutorialStep step) => "tut.step." + (int)step;
        public static string TipKey(TutorialTip tip) => "tut.tip." + tip.ToString().ToLowerInvariant();
    }
}
