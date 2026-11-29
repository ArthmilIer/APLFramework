using APLFramework.Common.Define;
using APLFramework.Common.Manager;
using UnityEngine;
using UnityEngine.UI;

namespace APLFramework.Common.UI
{
    public partial class BaseUI : MonoBehaviour
    {
        #region Variable

        public virtual EnumSettings.UILayerSetting UIlayer { get; set; }
        public uint layerSortting;
        [SerializeField] private bool requireOwnCanvas;
        public bool RequiresOwnCanvas => requireOwnCanvas;
        private Canvas panelCanvas;
        private EnumSettings.UILayerSetting? displayLayer;

        #endregion

        #region Public Function

        public void SetDisplayLayer(EnumSettings.UILayerSetting layer)
        {
            displayLayer = layer;
        }

        public void ApplySortingOrder(int order, bool forceOwnCanvas = false)
        {
            layerSortting = (uint)order;
            if (!requireOwnCanvas && !forceOwnCanvas)
            {
                if (panelCanvas != null)
                {
                    panelCanvas.overrideSorting = false;
                }
                return;
            }
            if (panelCanvas == null)
            {
                panelCanvas = GetComponent<Canvas>();
                if (panelCanvas == null)
                {
                    panelCanvas = gameObject.AddComponent<Canvas>();
                }
                if (GetComponent<GraphicRaycaster>() == null)
                {
                    gameObject.AddComponent<GraphicRaycaster>();
                }
            }
            // 同层出现独立 Canvas 时，整层采用统一排序保证交错置顶。
            panelCanvas.overrideSorting = true;
            panelCanvas.sortingOrder = order;
        }

        public virtual void Open()
        {
            UIManager.Instance.RegisterUI(this, displayLayer ?? UIlayer);
            gameObject.SetActive(true);
        }

        public virtual void Close()
        {
            UIManager.Instance.CancelOpen(GetType());
            UIManager.Instance.UnregisterUI(this, displayLayer ?? UIlayer);
            displayLayer = null;
            gameObject.SetActive(false);
        }

        public virtual void SetUILayer(EnumSettings.UILayerSetting layer)
        {
            SetDisplayLayer(layer);
        }

        public virtual void SetRequireOwnCanvas(bool required)
        {
            requireOwnCanvas = required;
        }

        #endregion
    }
}
