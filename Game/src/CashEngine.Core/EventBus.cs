using System;
using System.Collections.Generic;

namespace CashEngine.Core
{
    /// <summary>
    /// Minimal, generic publish/subscribe bus. No Unity dependencies.
    /// Handlers are keyed by payload type. Publishing is synchronous and
    /// order-stable (registration order), so it stays deterministic.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Delegate>> _handlers = new Dictionary<Type, List<Delegate>>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            if (!_handlers.TryGetValue(typeof(T), out var list))
            {
                list = new List<Delegate>();
                _handlers[typeof(T)] = list;
            }
            list.Add(handler);
        }

        public bool Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return false;
            return _handlers.TryGetValue(typeof(T), out var list) && list.Remove(handler);
        }

        public void Publish<T>(T payload)
        {
            if (!_handlers.TryGetValue(typeof(T), out var list) || list.Count == 0) return;
            // Iterate over a copy so handlers may unsubscribe during dispatch.
            var snapshot = list.ToArray();
            foreach (var d in snapshot)
            {
                if (d is Action<T> action)
                {
                    try
                    {
                        action(payload);
                    }
                    catch (Exception ex)
                    {
                        Logger.Error(typeof(EventBus), "Handler for " + typeof(T).Name + " threw: " + ex.Message);
                    }
                }
            }
        }

        public void Clear() => _handlers.Clear();
    }
}
