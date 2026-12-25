using APLFramework.Common.Define;
using APLFramework.Common.Manager;
using APLFramework.Common.Utils;
#if DOTWEEN
using DG.Tweening;
#endif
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
        public bool IsClosing => isClosing;
        private Canvas panelCanvas;
        private EnumSettings.UILayerSetting? displayLayer;
#if DOTWEEN
        private Tween transitionTween;
#endif
        private Transform transitionTarget;
        private bool isClosing;

        protected virtual bool EnableOpenCloseTransition => true;

        #endregion

        #region Protected Function

        protected virtual Transform GetTransitionTarget()
        {
            Transform panel = transform.Find("img_Panel");
            if (panel != null)
            {
                return panel;
            }

            panel = transform.Find("Panel");
            return panel != null ? panel : transform;
        }

        protected void StopTransition(bool resetScale = true)
        {
#if DOTWEEN
            if (transitionTween != null)
            {
                Tween active = transitionTween;
                transitionTween = null;
                active.Kill(false);
            }
#endif

            if (resetScale && transitionTarget != null)
            {
                transitionTarget.localScale = Vector3.one;
            }
        }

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
            bool wasClosing = isClosing;
            isClosing = false;
            StopTransition(resetScale: true);
            if (wasClosing && gameObject.activeSelf)
            {
                // Ensure interrupted close completes OnDisable before the new Open triggers OnEnable.
                gameObject.SetActive(false);
            }

            UIManager.Instance.RegisterUI(this, displayLayer ?? UIlayer);
            gameObject.SetActive(true);

            if (EnableOpenCloseTransition && gameObject.activeInHierarchy)
            {
                transitionTarget = GetTransitionTarget();
#if DOTWEEN
                Tween created = UIUtils.PlayUIOpenBounce(transitionTarget);
                if (created != null)
                {
                    transitionTween = created;
                    created.OnKill(() =>
                    {
                        if (transitionTween == created)
                        {
                            transitionTween = null;
                        }
                    });
                }
#else
                UIUtils.PlayUIOpenBounce(transitionTarget);
#endif
            }
        }

        public virtual void Close()
        {
            if (isClosing)
            {
                return;
            }

            UIManager.Instance.CancelOpen(GetType());

#if DOTWEEN
            if (!EnableOpenCloseTransition || !gameObject.activeInHierarchy || !Application.isPlaying)
            {
                CompleteCloseImmediate();
                return;
            }

            isClosing = true;
            StopTransition(resetScale: false);
            transitionTarget = GetTransitionTarget();
            Tween created = UIUtils.PlayUICloseShrink(transitionTarget, onComplete: () =>
            {
                if (isClosing)
                {
                    CompleteCloseImmediate();
                }
            });

            if (created != null)
            {
                transitionTween = created;
                created.OnKill(() =>
                {
                    if (transitionTween == created)
                    {
                        transitionTween = null;
                    }
                });
            }
            else if (isClosing)
            {
                CompleteCloseImmediate();
            }
#else
            if (EnableOpenCloseTransition && gameObject.activeInHierarchy && Application.isPlaying)
            {
                transitionTarget = GetTransitionTarget();
                UIUtils.PlayUICloseShrink(transitionTarget, onComplete: CompleteCloseImmediate);
                return;
            }

            CompleteCloseImmediate();
#endif
        }

        public void CloseImmediate()
        {
            UIManager.Instance.CancelOpen(GetType());
            CompleteCloseImmediate();
        }

        private void CompleteCloseImmediate()
        {
            isClosing = false;
            StopTransition(resetScale: true);
            UIManager.Instance.UnregisterUI(this, displayLayer ?? UIlayer);
            displayLayer = null;
            if (gameObject.activeSelf)
            {
                gameObject.SetActive(false);
            }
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
