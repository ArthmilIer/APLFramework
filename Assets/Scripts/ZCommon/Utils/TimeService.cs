using System.Collections.Generic;
using UnityEngine;

namespace APLFramework.Common.Utils
{
    public enum TimeLayer
    {
        GameLogic,
        Cinematic,          // 过场动画等
        NativeTimeLine,     // 原生TimeLine
        UI
    }


    public class TimeService
    {
        private readonly Dictionary<TimeLayer, float> scales = new()
        {
            { TimeLayer.GameLogic, 1f },
            { TimeLayer.Cinematic, 1f },
            { TimeLayer.NativeTimeLine, 1f },
            { TimeLayer.UI, 1f },
        };


        /// <summary>
        /// 获取倍率下的deltaTime
        /// </summary>
        /// <param name="layer"></param>
        /// <returns></returns>
        public float GetDelta(TimeLayer layer)
        {
            return Time.deltaTime * scales[layer];
        }


        /// <summary>
        /// 设置时间倍率
        /// </summary>
        /// <param name="layer"></param>
        /// <param name="scale"></param>
        public void SetScale(TimeLayer layer, float scale)
        {
            scales[layer] = scale;
        }
    }
}