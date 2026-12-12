// SPDX-License-Identifier: MPL-2.0

using STS2RitsuLib.Ui.Virtualization;

namespace STS2RitsuMetrics.Ui
{
    internal readonly record struct VirtualListRange(int Start, int End)
    {
        internal int Count => End - Start;

        internal static VirtualListRange Calculate(
            int itemCount,
            double scrollOffset,
            double viewportHeight,
            double itemExtent,
            int overscan = 6)
        {
            if (itemCount <= 0 || itemExtent <= 0d)
                return new(0, 0);

            var effectiveViewport = viewportHeight > 0d ? viewportHeight : itemExtent * 12d;
            var clampedScroll = Math.Clamp(Math.Max(0d, scrollOffset), 0d, Math.Max(0d, (itemCount - 1) * itemExtent));
            var range = RitsuVirtualRange.Compute(
                itemCount,
                (float)clampedScroll,
                (float)effectiveViewport,
                (float)itemExtent,
                spacing: 0f,
                overscan: overscan);
            return new(range.StartIndex, range.EndIndexExclusive);
        }
    }
}
