namespace APLFramework.Common.Buff
{
    public abstract class BaseBuff
    {
        #region Public Function

        public void Init()
        {
            OnInit();
        }

        public void Load()
        {
            OnLoad();
        }

        public void Unload()
        {
            OnUnload();
        }

        public void Tick(float deltaTime)
        {
            OnTick(deltaTime);
        }

        public virtual float GetFloatValue(string key)
        {
            return 0f;
        }

        public virtual uint GetUIntValue(string key)
        {
            return 0;
        }

        public virtual int GetIntValue(string key)
        {
            return (int)GetUIntValue(key);
        }

        public virtual bool GetBoolValue(string key)
        {
            return false;
        }

        #endregion

        #region Protect

        protected virtual void OnInit() { }
        protected virtual void OnLoad() { }
        protected virtual void OnUnload() { }
        protected virtual void OnTick(float deltaTime) { }

        #endregion
    }
}
