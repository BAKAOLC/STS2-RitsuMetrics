// SPDX-License-Identifier: MPL-2.0

using STS2RitsuLib.Ui.Layout;

namespace STS2RitsuMetrics.Ui
{
    internal sealed class ScrollFollowState
    {
        private readonly RitsuScrollFollowState _inner = new(initiallyFollowing: false);

        internal bool Enabled { get; private set; }
        internal bool Following => _inner.IsFollowingTail;

        internal void Configure(bool enabled, bool reset)
        {
            if (reset || enabled != Enabled)
                _inner.SetFollowingTail(enabled);
            Enabled = enabled;
        }

        internal void UserScrolled(bool atEnd)
        {
            _inner.SetFollowingTail(Enabled && atEnd);
        }

        internal void Resume()
        {
            _inner.SetFollowingTail(Enabled);
        }
    }
}
