using UnityEngine;

namespace APLFramework.Common.Utils
{
    public static class Extensions
    {
        public static void _SetActive(this GameObject gameObject, bool active)
        {
            if (gameObject == null) return;
            if (gameObject.activeSelf != active)
            {
                gameObject.SetActive(active);
            }
        }

        public static void _SetActive<T>(this T obj, bool active) where T : Component
        {
            if (obj == null) return;
            _SetActive(obj.gameObject, active);
        }

        public static void AddMissingComponent<T>(this GameObject gameObject) where T : Component
        {
            if (gameObject == null || gameObject.TryGetComponent(out T _)) return;
            gameObject.AddComponent<T>();
        }

        public static T AddMissingComponentBack<T>(this GameObject gameObject) where T : Component
        {
            if (gameObject.GetComponent<T>() != null)
            {
                ULogger.Instance?.LogWarning($"gameObject: {gameObject.name} already has this component"); 
                return gameObject.GetComponent<T>();
            }
            else
            {
                return gameObject.AddComponent<T>();
            }
        }

        public static void _Reset(this Transform transform)
        {
            if (transform == null) return;
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }

        public static void _ResetWorld(this Transform transform)
        {
            if (transform == null) return;
            transform.position = Vector3.zero;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;
        }
    }
}