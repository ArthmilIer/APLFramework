using System;
using System.Collections.Generic;
using APLFramework.Common.Define;
using APLFramework.Common.UI;
using APLFramework.Common.Utils;
#if UNITASK_2_0_OR_NEWER
using Cysharp.Threading.Tasks;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace APLFramework.Common.Manager
{
    public class UIManager : Singleton<UIManager>
    {
        #region Variable

#if UNITASK_2_0_OR_NEWER
        private sealed class PendingCreation
        {
            public long Version;
            public Scene Scene;
            public readonly SharedTask<BaseUI> Completion = new();
        }
#endif

        private readonly Dictionary<Type, BaseUI> instances = new();
        private readonly Dictionary<Type, long> requests = new();
#if UNITASK_2_0_OR_NEWER
        private readonly Dictionary<Type, PendingCreation> creations = new();
#endif
        private readonly Dictionary<BaseUI, int> owners = new();
        private readonly Dictionary<EnumSettings.UILayerSetting, List<BaseUI>> layers = new();
        private readonly Dictionary<EnumSettings.UILayerSetting, Canvas> canvases = new();
        private GameObject root;
        private Transform storage;
        private EventSystem ownedEventSystem;
        private long requestSequence;

        #endregion

        #region Private Function

        private void EnsureEventSystem()
        {
            if (root == null)
            {
                return;
            }

            foreach (var system in Object.FindObjectsOfType<EventSystem>())
            {
                if (system != ownedEventSystem && system.isActiveAndEnabled)
                {
                    if (ownedEventSystem != null)
                    {
                        ownedEventSystem.gameObject.SetActive(false);
                    }
                    return;
                }
            }
            if (ownedEventSystem != null)
            {
                ownedEventSystem.gameObject.SetActive(true);
                return;
            }
            if (EventSystem.current != null)
            {
                return;
            }
            var input = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            input.transform.SetParent(root.transform, false);
            ownedEventSystem = input.GetComponent<EventSystem>();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureEventSystem();
        }

        private void OnSceneUnloaded(Scene scene)
        {
            foreach (var pair in new Dictionary<BaseUI, int>(owners))
            {
                if (pair.Value != scene.handle)
                {
                    continue;
                }
                BaseUI ui = pair.Key;
                try
                {
                    if (ui != null && ui.gameObject.activeSelf)
                    {
                        ui.CloseImmediate();
                    }
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
                finally
                {
                    UnregisterUI(ui, default);
                    owners.Remove(ui);
                    foreach (var cached in new Dictionary<Type, BaseUI>(instances))
                    {
                        if (ReferenceEquals(cached.Value, ui))
                        {
                            instances.Remove(cached.Key);
                            if (ui != null)
                            {
                                Object.Destroy(ui.gameObject);
                            }
                        }
                    }
                }
            }
            EnsureEventSystem();
        }

        private void SortLayer(EnumSettings.UILayerSetting layer)
        {
            var list = layers[layer];
            list.RemoveAll(ui => ui == null);
            bool useOwnCanvas = list.Exists(ui => ui.RequiresOwnCanvas);
            for (int i = 0; i < list.Count; i++)
            {
                list[i].transform.SetAsLastSibling();
                list[i].ApplySortingOrder((int)layer * 4000 + i + 1, useOwnCanvas);
            }
        }

        private BaseUI GetCached(Type type)
        {
            if (instances.TryGetValue(type, out var ui))
            {
                if (ui != null)
                {
                    return ui;
                }
                UnregisterUI(ui, default);
                owners.Remove(ui);
                instances.Remove(type);
            }
            return null;
        }

        private GameObject Show(BaseUI ui, EnumSettings.UILayerSetting? layer, Scene scene)
        {
            owners[ui] = scene.handle;
            ui.SetDisplayLayer(layer ?? ui.UIlayer);
            try
            {
                ui.Open();
                return ui != null && ui.gameObject.activeSelf ? ui.gameObject : null;
            }
            catch
            {
                UnregisterUI(ui, default);
                if (ui != null)
                {
                    ui.gameObject.SetActive(false);
                }
                throw;
            }
        }

#if UNITASK_2_0_OR_NEWER
        private async UniTask<GameObject> OpenAsync<T>(EnumSettings.UILayerSetting? layer) where T : BaseUI
        {
            Init();
            Type type = typeof(T);
            long version = ++requestSequence;
            requests[type] = version;
            Scene scene = SceneManager.GetActiveScene();
            // 缓存命中也延迟到下一帧，让同帧关闭和后续打开可以使旧请求失效。
            await UniTask.Yield();
            if (!IsCurrentRequest(type, version, scene))
            {
                return null;
            }
            BaseUI ui = GetCached(type);
            if (ui == null)
            {
                if (!creations.TryGetValue(type, out var pending))
                {
                    pending = new PendingCreation { Version = version, Scene = scene };
                    creations[type] = pending;
                    CreateAsync(type, pending).Forget();
                }
                else
                {
                    pending.Version = version;
                    pending.Scene = scene;
                }

                ui = await pending.Completion.WaitAsync();
            }
            if (ui == null || !IsCurrentRequest(type, version, scene))
            {
                return null;
            }
            return Show(ui, layer, scene);
        }

        private async UniTaskVoid CreateAsync(Type type, PendingCreation pending)
        {
            GameObject instance = null;
            BaseUI ui = null;
            Exception error = null;
            try
            {
                var assets = AssetsManager.Instance;
                await assets.InitAsync();
                if (!IsCurrentCreation(type, pending))
                {
                    return;
                }

                GameObject prefab = await assets.LoadByFileNameAsync<GameObject>(CommonDefine.AssetBundleKey, type.Name + ".prefab");
                if (!IsCurrentCreation(type, pending))
                {
                    return;
                }

                if (prefab == null || prefab.GetComponent(type) == null)
                {
                    Debug.LogError($"UI prefab missing or invalid: {type.FullName}");
                    return;
                }
                // 父节点失活，实例化完成后仍不会提前触发 OnEnable。
                var operation = Object.InstantiateAsync(prefab, storage);
                await operation.ToUniTask();
                instance = operation.Result[0];
                instance.SetActive(false);
                if (!IsCurrentCreation(type, pending))
                {
                    Object.Destroy(instance);
                    return;
                }
                ui = (BaseUI)instance.GetComponent(type);
                instances[type] = ui;
                owners[ui] = pending.Scene.handle;
            }
            catch (Exception exception)
            {
                error = exception;
                if (instance != null)
                {
                    Object.Destroy(instance);
                }
            }
            finally
            {
                if (creations.TryGetValue(type, out var current) && ReferenceEquals(current, pending))
                {
                    creations.Remove(type);
                }
                if (error != null)
                {
                    pending.Completion.SetException(error);
                }
                else
                {
                    pending.Completion.SetResult(ui);
                }
            }
        }

        private bool IsCurrentCreation(Type type, PendingCreation pending) =>
            root != null && storage != null
            && creations.TryGetValue(type, out var current) && ReferenceEquals(current, pending)
            && IsCurrentRequest(type, pending.Version, pending.Scene);
#endif

        private bool IsCurrentRequest(Type type, long version, Scene scene) =>
            scene.isLoaded && requests.TryGetValue(type, out long current) && current == version;

        #endregion

        #region Public Function

        public void Init()
        {
            if (root != null)
            {
                return;
            }
            try
            {
                instances.Clear();
                owners.Clear();
                layers.Clear();
                canvases.Clear();
                requests.Clear();
                root = new GameObject("UICanvasRoot");
                Object.DontDestroyOnLoad(root);
                var cache = new GameObject("UIStorage");
                cache.transform.SetParent(root.transform, false);
                cache.SetActive(false);
                storage = cache.transform;
                var cameraObject = new GameObject("UICamera", typeof(Camera));
                cameraObject.transform.SetParent(root.transform, false);
                var camera = cameraObject.GetComponent<Camera>();
                camera.clearFlags = CameraClearFlags.Depth;
                camera.cullingMask = LayerMask.GetMask("UI");
                camera.orthographic = true;
                foreach (EnumSettings.UILayerSetting layer in Enum.GetValues(typeof(EnumSettings.UILayerSetting)))
                {
                    var canvasObject = new GameObject($"Canvas_{layer}", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    canvasObject.transform.SetParent(root.transform, false);
                    canvasObject.layer = LayerMask.NameToLayer("UI");
                    var canvas = canvasObject.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.sortingOrder = (int)layer * 4000;
                    var scaler = canvasObject.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1080, 1920);
                    scaler.matchWidthOrHeight = 1f;
                    canvases[layer] = canvas;
                    layers[layer] = new List<BaseUI>();
                }
#if UNITASK_2_0_OR_NEWER
                // 根节点和画布已就绪后再唤醒旧创建请求，避免等待者在 Init 中途重入。
                foreach (var pending in creations.Values)
                {
                    pending.Completion.SetResult(null);
                }
                creations.Clear();
#endif

                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                SceneManager.sceneUnloaded += OnSceneUnloaded;
                EnsureEventSystem();
            }
            catch
            {
#if UNITASK_2_0_OR_NEWER
                foreach (var pending in creations.Values)
                {
                    pending.Completion.SetResult(null);
                }
                creations.Clear();
#endif
                SceneManager.sceneLoaded -= OnSceneLoaded;
                SceneManager.sceneUnloaded -= OnSceneUnloaded;
                if (root != null)
                {
                    root.SetActive(false);
                    Object.Destroy(root);
                }
                root = null;
                storage = null;
                ownedEventSystem = null;
                throw;
            }
        }

        public Transform GetLayerRoot(EnumSettings.UILayerSetting layer)
        {
            return canvases.TryGetValue(layer, out var canvas) && canvas != null ? canvas.transform : null;
        }

        public void RegisterUI(BaseUI ui, EnumSettings.UILayerSetting layer)
        {
            Init();
            if (!layers.ContainsKey(layer))
            {
                throw new ArgumentOutOfRangeException(nameof(layer));
            }
            UnregisterUI(ui, layer);
            if (!owners.ContainsKey(ui))
            {
                owners[ui] = SceneManager.GetActiveScene().handle;
            }
            ui.transform.SetParent(GetLayerRoot(layer), false);
            layers[layer].Add(ui);
            SortLayer(layer);
        }

        public void UnregisterUI(BaseUI ui, EnumSettings.UILayerSetting layer)
        {
            foreach (var pair in layers)
            {
                if (pair.Value.Remove(ui))
                {
                    SortLayer(pair.Key);
                }
            }
            // 普通缓存保留场景归属；池化提示关闭后可在另一个场景重新借出。
            if (!instances.ContainsValue(ui))
            {
                owners.Remove(ui);
            }
        }

        public void OpenUI<T>() where T : BaseUI
        {
#if UNITASK_2_0_OR_NEWER
            OpenAsync<T>(null).Forget();
#else
            Debug.LogWarning("[APLFramework] 打开 UI 需要安装 UniTask。");
#endif
        }

        public void OpenUI<T>(EnumSettings.UILayerSetting uiLayer) where T : BaseUI
        {
#if UNITASK_2_0_OR_NEWER
            OpenAsync<T>(uiLayer).Forget();
#else
            Debug.LogWarning("[APLFramework] 打开 UI 需要安装 UniTask。");
#endif
        }

#if UNITASK_2_0_OR_NEWER
        public UniTask<GameObject> AsyncOpenUI<T>() where T : BaseUI
        {
            return OpenAsync<T>(null);
        }

        public UniTask<GameObject> AsyncOpenUI<T>(EnumSettings.UILayerSetting uiLayer) where T : BaseUI
        {
            return OpenAsync<T>(uiLayer);
        }
#endif

        public T GetUI<T>() where T : BaseUI
        {
            return GetCached(typeof(T)) as T;
        }

        public void CloseUI<T>() where T : BaseUI
        {
            requests[typeof(T)] = ++requestSequence;
            var ui = GetCached(typeof(T));
            if (ui != null && ui.gameObject.activeSelf && !ui.IsClosing)
            {
                ui.Close();
            }
        }

        public void CancelOpen(Type type)
        {
            requests[type] = ++requestSequence;
        }

        #endregion
    }
}
