using System;
using System.Collections.Generic;

namespace CashEngine.Core
{
    /// <summary>
    /// Tiny service locator used only as a composition-root convenience.
    /// Systems themselves take dependencies through constructors, so this
    /// stays optional and testable.
    /// </summary>
    public sealed class ServiceRegistry
    {
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public void Register<T>(T instance) where T : class
        {
            if (instance == null) throw new ArgumentNullException(nameof(instance));
            _services[typeof(T)] = instance;
        }

        public bool TryGet<T>(out T service) where T : class
        {
            if (_services.TryGetValue(typeof(T), out var obj))
            {
                service = (T)obj;
                return true;
            }
            service = null;
            return false;
        }

        public T Get<T>() where T : class
        {
            if (TryGet<T>(out var s)) return s;
            throw new InvalidOperationException("Service not registered: " + typeof(T).FullName);
        }

        public bool Has<T>() where T : class => _services.ContainsKey(typeof(T));

        public void Clear() => _services.Clear();
    }
}
