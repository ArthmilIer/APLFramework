namespace APLFramework.Common.Pool
{
    /// <summary>获取回调发生在激活前，归还回调发生在失活前。回调中不能再次操作同一个池。</summary>
    public interface IPoolable
    {
        #region Public Function

        void OnPoolGet();
        void OnPoolReturn();

        #endregion
    }
}
