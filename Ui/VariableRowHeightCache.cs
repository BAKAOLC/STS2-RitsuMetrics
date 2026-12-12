// SPDX-License-Identifier: MPL-2.0

using STS2RitsuLib.Ui.Virtualization;

namespace STS2RitsuMetrics.Ui
{
    internal sealed class VariableRowHeightCache
    {
        private const int MaximumSamples = 3;
        private const float StableTolerance = 0.5f;
        private const float WidthBucketSize = 8f;
        private readonly RitsuVariableHeightCache<CacheKey> _heights = new();
        private readonly Dictionary<CacheKey, SampleState> _samples = [];

        internal static int WidthBucket(float width)
        {
            return Math.Max(1, (int)MathF.Round(Math.Max(1f, width) / WidthBucketSize));
        }

        internal float Resolve(string key, string fingerprint, int widthBucket, float estimatedHeight)
        {
            var cacheKey = new CacheKey(key, fingerprint, widthBucket);
            var fallback = _samples.TryGetValue(cacheKey, out var sample) ? sample.Height : estimatedHeight;
            return _heights.GetHeightOrEstimate(cacheKey, fallback);
        }

        internal bool NeedsMeasurement(string key, string fingerprint, int widthBucket)
        {
            return !_samples.TryGetValue(new(key, fingerprint, widthBucket), out var state) || !state.IsFinal;
        }

        internal bool Record(string key, string fingerprint, int widthBucket, float height)
        {
            var cacheKey = new CacheKey(key, fingerprint, widthBucket);
            if (!_samples.TryGetValue(cacheKey, out var previous))
            {
                _heights.RecordHeight(cacheKey, height);
                _samples.Add(cacheKey, new(height, 1, false));
                return true;
            }

            if (previous.IsFinal)
                return false;

            var stable = MathF.Abs(previous.Height - height) <= StableTolerance;
            var sampleCount = previous.SampleCount + 1;
            var isFinal = stable || sampleCount >= MaximumSamples;
            _heights.RecordHeight(cacheKey, height);
            _samples[cacheKey] = new(height, sampleCount, isFinal);
            return !stable;
        }

        internal void Retain(IReadOnlySet<(string Key, string Fingerprint)> rows)
        {
            foreach (var stale in _samples.Keys
                         .Where(key => !rows.Contains((key.Key, key.Fingerprint))).ToArray())
                _samples.Remove(stale);
            if (_samples.Count == 0)
                _heights.Clear();
        }

        private readonly record struct CacheKey(string Key, string Fingerprint, int WidthGroup);

        private readonly record struct SampleState(float Height, int SampleCount, bool IsFinal);
    }
}
