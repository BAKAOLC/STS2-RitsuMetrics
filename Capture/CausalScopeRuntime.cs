// SPDX-License-Identifier: MPL-2.0

using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using STS2RitsuLib.Utils.Speculation;
using STS2RitsuMetrics.Api;
using STS2RitsuMetrics.Core;

namespace STS2RitsuMetrics.Capture
{
    internal sealed record EffectScopeCapture(
        string EventId,
        string? ParentEventId,
        string HookName,
        AbstractModel Model,
        SourceDescriptor Source,
        DateTimeOffset OccurredAtUtc);

    internal sealed record CausalScopeSnapshot(
        string EventId,
        string? ParentEventId,
        AbstractModel? Model,
        SourceDescriptor? Source,
        string ActionId,
        string OriginEventId,
        AbstractModel? OriginModel,
        SourceDescriptor? OriginSource)
    {
        internal IReadOnlyList<CausalAncestor> Ancestors { get; init; } = [];
    }

    internal sealed record CausalAncestor(AbstractModel? Model, SourceDescriptor Source, string EventId);

    internal static class CaptureBridge
    {
        internal static Action<EffectScopeCapture>? EffectMaterialized { get; set; }
        internal static Action<DamageRequestCapture, IReadOnlyList<DamageResult>>? DamageRequestCompleted { get; set; }
        internal static Func<string?>? FallbackParentResolver { get; set; }
        internal static Func<bool>? IsCombatActive { get; set; }

        internal static bool IsSpeculative => SpeculativeExecutionSession.Current != null;

        internal static bool Active =>
            IsCombatActive?.Invoke() == true &&
            !IsSpeculative;

        internal static void DispatchLifecycle<TEvent>(Action<TEvent> handler, TEvent evt)
        {
            if (!IsSpeculative)
                handler(evt);
        }
    }

    internal static class CausalScopeRuntime
    {
        private static readonly AsyncLocal<ScopeFrame?> CurrentFrame = new();
        private static long _scopeSequence;

        internal static ScopeState? EnterModel(AbstractModel model, string hookName)
        {
            return EnterModel(model, hookName, null);
        }

        internal static ScopeState? EnterModel(AbstractModel model, string hookName, SourceDescriptor? explicitSource)
        {
            if (!CaptureBridge.Active)
                return null;
            var previous = CurrentFrame.Value;
            if (IsReentrantModelHook(previous, model, hookName))
                return null;
            var source = explicitSource ?? GameDescriptorFactory.Model(model);
            var frame = new ScopeFrame(
                $"effect:{Interlocked.Increment(ref _scopeSequence)}",
                previous,
                null,
                model,
                source,
                hookName,
                false);
            CurrentFrame.Value = frame;
            return new(frame, previous);
        }

        private static bool IsReentrantModelHook(ScopeFrame? frame, AbstractModel model, string hookName)
        {
            for (var current = frame; current != null; current = current.Parent)
                if (ReferenceEquals(current.Model, model) &&
                    string.Equals(current.ActionId, hookName, StringComparison.Ordinal))
                    return true;
            return false;
        }

        internal static ScopeState EnterExplicit(string eventId, AbstractModel? model, SourceDescriptor? source,
            string actionId)
        {
            var previous = CurrentFrame.Value;
            var frame = new ScopeFrame(eventId, previous, null, model, source, actionId, true);
            CurrentFrame.Value = frame;
            return new(frame, previous);
        }

        internal static void Restore(ScopeState? state)
        {
            if (state == null)
                return;
            var current = CurrentFrame.Value;
            if (current == null)
                return;
            var restored = Remove(current, state.Frame.EventId);
            if (!ReferenceEquals(restored, current))
                CurrentFrame.Value = restored;
        }

        private static ScopeFrame? Remove(ScopeFrame frame, string eventId)
        {
            if (string.Equals(frame.EventId, eventId, StringComparison.Ordinal))
                return frame.Parent;
            if (frame.Parent == null)
                return frame;
            var parent = Remove(frame.Parent, eventId);
            return ReferenceEquals(parent, frame.Parent) ? frame : frame.WithParent(parent);
        }

        internal static string? ResolveParentEventId()
        {
            var fallback = CaptureBridge.FallbackParentResolver?.Invoke();
            var frame = CurrentFrame.Value;
            if (frame == null)
                return fallback;
            Materialize(frame, fallback);
            return frame.EventId;
        }

        internal static CausalScopeSnapshot? Snapshot()
        {
            var fallback = CaptureBridge.FallbackParentResolver?.Invoke();
            var frame = CurrentFrame.Value;
            if (frame == null)
                return null;
            Materialize(frame, fallback);
            var origin = frame;
            var ancestors = new List<CausalAncestor>();
            for (var parentFrame = frame.Parent; parentFrame != null; parentFrame = parentFrame.Parent)
                if (parentFrame.Source != null)
                    ancestors.Add(new(parentFrame.Model, parentFrame.Source, parentFrame.EventId));
            while (origin.Parent is { Model: not null, Source: not null } parent)
                origin = parent;
            return new(frame.EventId, ParentId(frame, fallback), frame.Model, frame.Source,
                frame.ActionId, origin.EventId, origin.Model, origin.Source) { Ancestors = ancestors };
        }

        private static void Materialize(ScopeFrame frame, string? fallback)
        {
            if (frame.Materialized)
                return;
            if (frame.Parent != null)
                Materialize(frame.Parent, fallback);
            var parentId = ParentId(frame, fallback);
            frame.Materialized = true;
            if (frame.Model == null || frame.Source == null)
                return;
            CaptureBridge.EffectMaterialized?.Invoke(new(
                frame.EventId,
                parentId,
                frame.ActionId,
                frame.Model,
                frame.Source,
                DateTimeOffset.UtcNow));
        }

        private static string? ParentId(ScopeFrame frame, string? fallback)
        {
            return frame.Parent?.EventId ?? frame.ExplicitParentEventId ?? fallback;
        }

        internal sealed class ScopeState(ScopeFrame frame, ScopeFrame? previous)
        {
            internal ScopeFrame Frame { get; } = frame;
            internal ScopeFrame? Previous { get; } = previous;
        }

        internal sealed class ScopeFrame(
            string eventId,
            ScopeFrame? parent,
            string? explicitParentEventId,
            AbstractModel? model,
            SourceDescriptor? source,
            string actionId,
            bool materialized)
        {
            internal string EventId { get; } = eventId;
            internal ScopeFrame? Parent { get; } = parent;
            internal string? ExplicitParentEventId { get; } = explicitParentEventId;
            internal AbstractModel? Model { get; } = model;
            internal SourceDescriptor? Source { get; } = source;
            internal string ActionId { get; } = actionId;
            internal bool Materialized { get; set; } = materialized;

            internal ScopeFrame WithParent(ScopeFrame? parent)
            {
                return new(EventId, parent, ExplicitParentEventId, Model, Source, ActionId, Materialized);
            }
        }
    }
}
