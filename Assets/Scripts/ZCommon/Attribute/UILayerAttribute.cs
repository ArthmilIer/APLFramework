using APLFramework.Common.Define;
using UnityEngine;

namespace APLFramework.Common.Attribute
{
    public class UILayerAttribute : PropertyAttribute
    {
        public EnumSettings.UILayerSetting Layer { get; }
        public UILayerAttribute(EnumSettings.UILayerSetting layer)
        {
            Layer = layer;
        }
    }
}
