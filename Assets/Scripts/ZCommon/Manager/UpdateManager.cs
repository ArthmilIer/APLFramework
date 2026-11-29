using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using APLFramework.Common.Interface;
using APLFramework.Common.Utils;
using UnityEngine;

namespace APLFramework.Common.Manager
{
    public class UpdateManager : MonoSingleton<UpdateManager>
    {
        #region Variable

        private sealed class ReferenceComparer : IEqualityComparer<IUpdatable>
        {
            #region Public Function
            public bool Equals(IUpdatable x, IUpdatable y)
            {
                return ReferenceEquals(x, y);
            }

            public int GetHashCode(IUpdatable obj)
            {
                return RuntimeHelpers.GetHashCode(obj);
            }
            #endregion
        }

        private readonly Dictionary<IUpdatable, long> updates = new(new ReferenceComparer());
        private readonly List<KeyValuePair<IUpdatable, long>> snapshot = new();
        private long registrationVersion;

        #endregion

        #region Private Function

        private static bool IsInvalid(IUpdatable script)
        {
            return ReferenceEquals(script, null) || (script is UnityEngine.Object obj && obj == null);
        }

        #endregion

        #region Lifecycle

        private void Update()
        {
            snapshot.Clear();
            snapshot.AddRange(updates);
            foreach (var entry in snapshot)
            {
                IUpdatable script = entry.Key;
                if (IsInvalid(script))
                {
                    updates.Remove(script);
                    continue;
                }
                // 注销立即生效，回调内重新注册得到新版本，下帧再参与更新。
                if (!updates.TryGetValue(script, out long version) || version != entry.Value)
                {
                    continue;
                }
                try
                {
                    if (!script.IsPaused())
                    {
                        script.OnUpdate();
                    }
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
            }
            snapshot.Clear();
        }

        #endregion

        #region Public Function

        public void Register(IUpdatable script)
        {
            if (IsInvalid(script) || updates.ContainsKey(script))
            {
                return;
            }
            long version = ++registrationVersion;
            updates.Add(script, version);
            try
            {
                script.OnRegister();
            }
            catch
            {
                if (updates.TryGetValue(script, out long current) && current == version)
                {
                    updates.Remove(script);
                }
                throw;
            }
        }

        public void Unregister(IUpdatable script)
        {
            if (ReferenceEquals(script, null) || !updates.Remove(script))
            {
                return;
            }
            script.OnUnregister();
        }

        public void Pause(IUpdatable script)
        {
            if (!IsInvalid(script) && updates.ContainsKey(script))
            {
                script.SetPaused(true);
            }
        }

        public void Resume(IUpdatable script)
        {
            if (!IsInvalid(script) && updates.ContainsKey(script))
            {
                script.SetPaused(false);
            }
        }

        #endregion
    }
}
