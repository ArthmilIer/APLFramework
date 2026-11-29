using System;
using System.Collections.Generic;

namespace APLFramework.Common.Event
{
    public class EventGroup
    {
        #region Variable

        private readonly Dictionary<(Type, Delegate), UniEvent.Registration> owned = new();

        #endregion

        #region Public Function

        public void AddListener<TEvent>(Action<IEventMessage> listener) where TEvent : IEventMessage
        {
            var key = (typeof(TEvent), (Delegate)listener);
            if (!owned.TryGetValue(key, out var registration) || registration.Owner == null)
            {
                owned[key] = UniEvent.SubscribeOwned(typeof(TEvent), listener);
            }
        }

        public void RemoveAllListener()
        {
            foreach (var registration in owned.Values)
            {
                registration.Dispose();
            }
            owned.Clear();
        }

        #endregion
    }
}
