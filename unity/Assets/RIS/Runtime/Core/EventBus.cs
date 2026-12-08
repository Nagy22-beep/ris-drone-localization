using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace RIS.Runtime
{
    /// <summary>Typed publish / subscribe bus between runtime services and the UI.</summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();
        private readonly ConcurrentQueue<Action> _posted = new ConcurrentQueue<Action>();
        private readonly object _gate = new object();

        /// <summary>Receives handler exceptions (default: UnityEngine.Debug.LogException).</summary>
        public Action<Exception> HandlerError { get; set; } = UnityEngine.Debug.LogException;

        /// <summary>Events posted and not yet drained.</summary>
        public int PendingCount => _posted.Count;

        /// <summary>Subscribe to events of type T; dispose the result to unsubscribe.</summary>
        public IDisposable Subscribe<T>(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            lock (_gate)
            {
                if (!_handlers.TryGetValue(typeof(T), out var list))
                    _handlers[typeof(T)] = list = new List<Delegate>();
                list.Add(handler);
            }
            return new Subscription(() => Unsubscribe(handler));
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            lock (_gate)
            {
                if (_handlers.TryGetValue(typeof(T), out var list)) list.Remove(handler);
            }
        }

        /// <summary>Number of handlers registered for T.</summary>
        public int HandlerCount<T>()
        {
            lock (_gate) return _handlers.TryGetValue(typeof(T), out var list) ? list.Count : 0;
        }

        /// <summary>Deliver now, on this thread, to the handlers registered for exactly type T.</summary>
        public void Publish<T>(T evt)
        {
            Delegate[] snapshot;
            lock (_gate)
            {
                if (!_handlers.TryGetValue(typeof(T), out var list) || list.Count == 0) return;
                snapshot = list.ToArray();
            }
            foreach (var d in snapshot)
            {
                try { ((Action<T>)d)(evt); }
                catch (Exception ex) { HandlerError?.Invoke(ex); }
            }
        }

        /// <summary>Queue for delivery on the next <see cref="Drain"/> (any thread, keeps order).</summary>
        public void Post<T>(T evt) => _posted.Enqueue(() => Publish(evt));

        /// <summary>Deliver queued events (main thread).</summary>
        public int Drain(int maxEvents = int.MaxValue)
        {
            int n = 0, budget = Math.Min(maxEvents, _posted.Count);
            while (n < budget && _posted.TryDequeue(out var a)) { a(); n++; }
            return n;
        }

        /// <summary>Drop all handlers and queued events (scene reset).</summary>
        public void Clear()
        {
            lock (_gate) _handlers.Clear();
            while (_posted.TryDequeue(out _)) { }
        }

        private sealed class Subscription : IDisposable
        {
            private Action _dispose;
            public Subscription(Action dispose) { _dispose = dispose; }
            public void Dispose() { _dispose?.Invoke(); _dispose = null; }
        }
    }
}
