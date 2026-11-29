using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace APLFramework.Common.Define
{
    public class BaseTipsDataDefine
    {
        #region variable

        public string title = "使用道具";
        public string description = "使用道具";
        public string confirmText = "确认";
        public string cancelText = "取消";
        public bool showCancel = true;
        public bool closeOnConfirm = true;
        public bool closeOnCancel = true;
        public bool maskAsCancel = true;
        public Action onComplete;
        public Action onCancel;

        #endregion
    }
}
