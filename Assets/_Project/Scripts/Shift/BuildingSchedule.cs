using System;
using System.Collections.Generic;
using System.Globalization;

namespace PowerCutCrew.Shift
{
    /// <summary>The numbers of the growing street (filled from <c>ShiftTuning</c>, or by tests).</summary>
    public struct ScheduleSettings
    {
        /// <summary>How many buildings each shift of a run has (index 0 = shift 1).</summary>
        public int[] BuildingsPerShift;
        /// <summary>The amps of the buildings the street starts with (the first shift keeps them as built).</summary>
        public float[] StartAmps;
        /// <summary>New buildings roll 5 A or 10 A with these weights.</summary>
        public float Weight5A, Weight10A;
        public float SmallAmps, BigAmps;
        /// <summary>At most this many of the buildings that join in one shift may be a big one.</summary>
        public int MaxBigPerShift;

        public static ScheduleSettings Defaults => new ScheduleSettings
        {
            BuildingsPerShift = new[] { 4, 5, 6, 6, 7 },
            StartAmps = new[] { 5f, 5f, 5f, 10f },
            Weight5A = 75f, Weight10A = 25f, SmallAmps = 5f, BigAmps = 10f, MaxBigPerShift = 1,
        };
    }

    /// <summary>One line of the "Next shift" panel.</summary>
    public struct PreviewRow
    {
        public int Building;
        public float CurrentAmps, NextAmps;
        /// <summary>The building asks for more than it did.</summary>
        public bool Grows;
        /// <summary>The building is new in the next shift.</summary>
        public bool IsNew;
    }

    /// <summary>
    /// The street grows every shift (plain C#, host only, unit tested): a fixed number of buildings per shift, the amps of each new one rolled from a weighted list with a seeded
    /// random generator, at most one big (10 A) newcomer per shift. The first shift keeps the four buildings as built. The whole run is rolled at once, so the next shift is known
    /// when the summary opens (the preview) and every machine can be told the same thing.
    /// </summary>
    public class BuildingSchedule
    {
        private readonly ScheduleSettings _s;
        private readonly List<float> _amps = new List<float>();   // by building index
        private readonly int[] _count;

        public BuildingSchedule(ScheduleSettings settings, int seed, int slots)
        {
            _s = settings;
            int shifts = Math.Max(1, _s.BuildingsPerShift.Length);
            _count = new int[shifts];
            for (int i = 0; i < shifts; i++) { _count[i] = Math.Min(Math.Max(1, _s.BuildingsPerShift[i]), Math.Max(1, slots)); }
            foreach (float a in _s.StartAmps) { if (_amps.Count < _count[0]) { _amps.Add(a); } }
            while (_amps.Count < _count[0]) { _amps.Add(_s.SmallAmps); }
            var rng = new Random(seed);
            for (int shift = 1; shift < shifts; shift++)
            {
                int bigLeft = _s.MaxBigPerShift;
                while (_amps.Count < _count[shift])
                {
                    double roll = rng.NextDouble() * (_s.Weight5A + _s.Weight10A);
                    bool big = roll >= _s.Weight5A && bigLeft > 0;
                    if (big) { bigLeft--; }
                    _amps.Add(big ? _s.BigAmps : _s.SmallAmps);
                }
            }
        }

        public int Shifts => _count.Length;

        /// <summary>Buildings in a shift (1-based; a shift past the end of the run has the last count).</summary>
        public int CountFor(int shiftInRun) => _count[Math.Min(Math.Max(1, shiftInRun), _count.Length) - 1];

        /// <summary>The subscribed amps of a building (the same in every shift it is open).</summary>
        public float AmpsOf(int building) => _amps[building];

        /// <summary>Is this building open in the shift?</summary>
        public bool IsActive(int building, int shiftInRun) => building >= 0 && building < CountFor(shiftInRun);

        /// <summary>The buildings that join in this shift (none in the first).</summary>
        public IEnumerable<int> NewIn(int shiftInRun)
        {
            int from = shiftInRun <= 1 ? CountFor(1) : CountFor(shiftInRun - 1);
            for (int i = from; i < CountFor(shiftInRun); i++) { yield return i; }
        }

        public float TotalAmps(int shiftInRun, float demandScale)
        {
            float sum = 0f;
            for (int i = 0; i < CountFor(shiftInRun); i++) { sum += _amps[i] * demandScale; }
            return sum;
        }

        /// <summary>
        /// The preview of the shift after <paramref name="shiftJustPlayed"/>: for every building open in it, what it asked for (0 for a newcomer) and what it will ask for.
        /// <paramref name="demandNow"/> and <paramref name="demandNext"/> are the demand factors of the two shifts.
        /// </summary>
        public List<PreviewRow> Preview(int shiftJustPlayed, float demandNow, float demandNext)
        {
            var rows = new List<PreviewRow>();
            int now = CountFor(shiftJustPlayed), next = CountFor(shiftJustPlayed + 1);
            for (int i = 0; i < next; i++)
            {
                bool isNew = i >= now;
                float current = isNew ? 0f : _amps[i] * demandNow;
                float coming = _amps[i] * demandNext;
                rows.Add(new PreviewRow { Building = i, CurrentAmps = current, NextAmps = coming, IsNew = isNew, Grows = !isNew && coming > current + 1e-4f });
            }
            return rows;
        }

        /// <summary>Amps as the panel and the markers show them: one decimal, a dot (the Arabic digits are made by the text component).</summary>
        public static string FormatAmps(float amps) => amps.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
