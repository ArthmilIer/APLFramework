using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace APLFramework.Common.Ability
{
    public partial class BaseAbility
    {
        public Transform targetTrans;
        public GameObject targetGameObject;

        public BaseAbility(Transform targetTrans, GameObject targetGameObject)
        {
            this.targetTrans = targetTrans;
            this.targetGameObject = targetGameObject;
        }

        public void AbilityInit()
        {

        }

        public void AddAbility()
        {

        }

        public void RemoveAbility()
        {

        }

        public void RemoveAllAbility()
        {

        }
    }
}
