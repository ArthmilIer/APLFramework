using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace APLFramework.Common.Interface
{

    public interface IUpdatable
    {
        /// <summary>
        /// 注册
        /// </summary>
        void OnRegister();
        /// <summary>
        /// 更新
        /// </summary>
        void OnUpdate();
        /// <summary>
        /// 设置暂停
        /// </summary>
        /// <param name="pause">暂停状态</param>
        void SetPaused(bool pause);
        /// <summary>
        /// 获取暂停状态
        /// </summary>
        /// <returns>暂停状态</returns>
        bool IsPaused();
        /// <summary>
        /// 取消注册
        /// </summary>
        void OnUnregister();
    }

}
