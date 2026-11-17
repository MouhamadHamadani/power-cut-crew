using System;

namespace PowerCutCrew.Audio
{
    /// <summary>Picks a variation at random and never the same one twice in a row (plain C#, unit tested).</summary>
    public class ClipPicker
    {
        private readonly System.Random _rng;
        private int _last = -1;

        public ClipPicker(int seed) { _rng = new System.Random(seed); }

        public int Next(int count)
        {
            if (count <= 0) { return -1; }
            if (count == 1) { _last = 0; return 0; }
            int i = _last < 0 || _last >= count ? _rng.Next(count) : _rng.Next(count - 1);
            if (_last >= 0 && _last < count && i >= _last) { i++; }
            _last = i;
            return i;
        }
    }

    /// <summary>
    /// Who gets to make a sound (plain C#, unit tested): never more than the maximum number of voices at once, and a cue cannot repeat faster than its minimum interval.
    /// When every voice is busy the one that ends soonest is taken over.
    /// </summary>
    public class VoiceLimiter
    {
        private readonly float[] _endsAt;
        private readonly System.Collections.Generic.Dictionary<int, float> _lastPlayed = new System.Collections.Generic.Dictionary<int, float>();

        public VoiceLimiter(int maxVoices) { _endsAt = new float[Math.Max(1, maxVoices)]; }

        public int MaxVoices => _endsAt.Length;
        public int Stolen { get; private set; }
        public int Throttled { get; private set; }

        public int Active(float now)
        {
            int n = 0;
            foreach (float end in _endsAt) { if (end > now) { n++; } }
            return n;
        }

        /// <summary>The voice to play on, or -1 when the cue was played too recently.</summary>
        public int TryAcquire(int cue, float now, float seconds, float minInterval)
        {
            if (_lastPlayed.TryGetValue(cue, out float last) && now - last < minInterval) { Throttled++; return -1; }
            int best = 0;
            for (int i = 0; i < _endsAt.Length; i++)
            {
                if (_endsAt[i] <= now) { best = i; break; }
                if (_endsAt[i] < _endsAt[best]) { best = i; }
            }
            if (_endsAt[best] > now) { Stolen++; }
            _endsAt[best] = now + Math.Max(0.01f, seconds);
            _lastPlayed[cue] = now;
            return best;
        }
    }
}
