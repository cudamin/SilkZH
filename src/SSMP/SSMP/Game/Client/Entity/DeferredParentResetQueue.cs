using System;
using System.Collections.Generic;

namespace SSMP.Game.Client.Entity;

/// <summary>
/// Pure-logic queue for deferring parent changes made while the mod deactivates an object until Unity
/// finishes activating or deactivating hierarchies.
/// </summary>
internal sealed class DeferredParentResetQueue {
    private const int MaxFlushPasses = 64;

    private readonly struct PendingReset {
        public PendingReset(Func<bool> canRun, System.Action run) {
            CanRun = canRun;
            Run = run;
        }

        public Func<bool> CanRun { get; }
        public System.Action Run { get; }
    }

    private readonly List<PendingReset> _pending = [];
    private int _deferDepth;

    /// <summary>Whether execution is currently inside a tracked <c>OnDisable</c> scope.</summary>
    public bool IsDeferring => _deferDepth > 0;

    /// <summary>Number of queued reset callbacks waiting for flush.</summary>
    public int PendingCount => _pending.Count;

    /// <summary>Enters a scope that defers nested reset work until <see cref="Flush"/>.</summary>
    public Scope DeferOnDisable() {
        _deferDepth++;
        return new Scope(this);
    }

    /// <summary>Queues a deferred reset callback guarded by <paramref name="canRun"/>.</summary>
    public void Enqueue(Func<bool> canRun, System.Action run) {
        _pending.Add(new PendingReset(canRun, run));
    }

    /// <summary>
    /// Runs queued resets once no <c>OnDisable</c> scope is active, draining cascading callbacks in order.
    /// </summary>
    public int Flush(Action<Exception>? onError = null) {
        if (_deferDepth > 0 || _pending.Count == 0) {
            return 0;
        }

        var executed = 0;
        var passes = 0;
        while (_pending.Count > 0 && passes < MaxFlushPasses) {
            passes++;
            var batch = _pending.ToArray();
            _pending.Clear();

            foreach (var item in batch) {
                try {
                    if (!item.CanRun()) {
                        continue;
                    }

                    item.Run();
                    executed++;
                } catch (Exception ex) {
                    onError?.Invoke(ex);
                }
            }
        }

        return executed;
    }

    /// <summary>Clears all queued work and resets scope nesting.</summary>
    public void Clear() {
        _pending.Clear();
        _deferDepth = 0;
    }

    internal readonly struct Scope : IDisposable {
        private readonly DeferredParentResetQueue _queue;

        public Scope(DeferredParentResetQueue queue) {
            _queue = queue;
        }

        public void Dispose() {
            if (_queue._deferDepth > 0) {
                _queue._deferDepth--;
            }
        }
    }
}
