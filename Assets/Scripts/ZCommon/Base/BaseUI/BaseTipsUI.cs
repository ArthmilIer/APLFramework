using APLFramework.Common.Define;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace APLFramework.Common.UI
{
    public class BaseTipsUI : BaseUI
    {
        #region variable

        protected BaseTipsDataDefine tipsData;
        public override EnumSettings.UILayerSetting UIlayer => EnumSettings.UILayerSetting.TipsUI;

        #endregion

        #region public

        public override void Open()
        {
            base.Open();
        }

        public virtual void SetData(BaseTipsDataDefine data)
        {
            tipsData = data ?? new BaseTipsDataDefine();
        }

        public virtual void SetData(string title, string description, Action onComplete = null, Action onCancel = null)
        {
            SetData(new BaseTipsDataDefine
            {
                title = title,
                description = description,
                onComplete = onComplete,
                onCancel = onCancel
            });
        }

        public virtual void SetData(string title, string description, string confirmText, string cancelText,
            Action onComplete = null, Action onCancel = null, bool showCancel = true)
        {
            SetData(new BaseTipsDataDefine
            {
                title = title,
                description = description,
                confirmText = confirmText,
                cancelText = cancelText,
                showCancel = showCancel,
                onComplete = onComplete,
                onCancel = onCancel
            });
        }

        public virtual void OnCompleteClick()
        {
            tipsData?.onComplete?.Invoke();
            if (tipsData == null || tipsData.closeOnConfirm)
            {
                Close();
            }
        }

        public virtual void OnCancelClick()
        {
            tipsData.onCancel?.Invoke();
            if (tipsData == null || tipsData.closeOnCancel)
            {
                Close();
            }
        }

        public virtual void OnMaskClick()
        {
            if (tipsData != null && tipsData.maskAsCancel)
            {
                OnCancelClick();
                return;
            }
            base.Close();
        }

        #endregion

        #region private

        protected virtual void RefreshView()
        {

        }

        protected virtual void ClearData()
        {
            tipsData = null;
        }

        #endregion
    }
}
