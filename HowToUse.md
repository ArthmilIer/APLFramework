# APLFramework.Common 接入指南

本文介绍如何将本仓库中的 `Assets/Scripts/ZCommon` 接入 Unity 项目，以及如何调用主要模块。功能清单和当前实现边界见 [`README.md`](README.md)。

## 1. 环境与依赖

源码在以下环境中集成和验证：

- Unity 2022.3.62f3
- UniTask（`com.cysharp.unitask`）
- Unity Input System（验证版本 1.11.2）
- Unity UGUI（验证版本 1.0.0）
- TextMeshPro（验证版本 3.0.7）
- DOTween
- Google.Protobuf（原集成项目使用 3.31.1）

其中 `APLFramework.Common.asmdef` 引用 UniTask、Input System、TextMeshPro。UI 工具还使用 UGUI 和 DOTween；配置加载器依赖 Google.Protobuf。Google.Protobuf 及其运行时依赖没有随本仓库源码复制，若使用配置模块，需要由接入项目提供可用的 Protobuf 程序集。

其他 Unity 版本、平台和渲染管线应在目标项目中自行验证；本指南不代表已完成全平台兼容认证。

## 2. 导入源码

将 `Assets/Scripts/ZCommon` 复制到目标 Unity 工程的 `Assets/Scripts/ZCommon`，保留 `.meta` 文件和 `APLFramework.Common.asmdef`。不要只复制 `.cs` 而遗漏 `.asmdef` 或资源元数据。

确认以下内容：

1. Package Manager 中已安装所需依赖；
2. asmdef 中的依赖程序集能够解析；
3. 如果使用配置加载，Google.Protobuf DLL 和所需支持程序集已导入；
4. Unity Console 没有编译错误。

`ZCommon` 不应引用游戏的 `ZGame` 或 `Config` 业务程序集。游戏配置类型和业务逻辑由接入方提供。

## 3. 路径配置

`Assets/Scripts/ZCommon/Define/CommonDefine.cs` 包含当前示例项目默认路径：

```csharp
EditorLoaclAssetsPath = "Assets/Arts";
AssetBundlePath = "AssetsBundles";
AssetBundleKey = "Assets/Arts/Bundle/Prefabs";
ProtoByteAssetPath = "Assets/Arts/Bundle/ProtoBytes";
```

复制后应将这些路径调整为目标项目的目录结构。注意字段名 `EditorLoaclAssetsPath` 是源码中的现有拼写，引用时需保持一致。

默认 AssetBundle 运行时目录为：

```text
Application.streamingAssetsPath/AssetsBundles
```

资源加载依赖项目侧生成的 AssetBundle、Unity 主 Manifest 和业务 `AssetsMainfest.json`。本仓库不包含通用 AssetBundle 构建器。

业务 Manifest 的结构如下：

```json
{
  "Bundles": [
    {
      "BundleName": "ui",
      "FullBundleName": "ui_0123abcd.ab",
      "Priority": "SetUpLevel",
      "AssetPath": "Assets/Arts/Bundle/Prefabs"
    }
  ]
}
```

`Priority` 可为 `SetUpLevel`、`NormalLevel`、`LowLevel`。`SetUpLevel` 在资源系统初始化时预加载；其他优先级可按请求加载。字段值必须和实际打包结果一致。

## 4. 启动框架

场景启动对象上添加一个 `ScriptInitManager`。它会启动如下初始化流程：

```text
UpdateManager
    → UniEvent
    → AssetsManager
    → ConfigManager
```

在 `ScriptInitManager.InitializeAsync()` 完成之前，不要执行依赖资源或配置的业务初始化。

```csharp
using APLFramework.Common.Manager;
using Cysharp.Threading.Tasks;
using UnityEngine;

public sealed class GameBootstrap : MonoBehaviour
{
    private async void Start()
    {
        ScriptInitManager init = GetComponent<ScriptInitManager>();
        await init.InitializeAsync();

        // 在这里初始化依赖配置、资源的游戏系统。
    }
}
```

`ScriptInitManager.Awake` 也会开始初始化，`InitializeAsync` 可供其他启动逻辑等待同一个初始化操作。生产项目应按自己的异常处理规范管理异步启动，不建议在 `Start` 中忽略初始化异常。

## 5. 加载 Unity 资源

优先使用 `AssetsLoader`：

```csharp
using APLFramework.Common.Assets;
using Cysharp.Threading.Tasks;
using UnityEngine;

public sealed class PortraitLoader : MonoBehaviour
{
    public async UniTask<Sprite> LoadPortraitAsync(string path)
    {
        return await AssetsLoader.LoadAsync<Sprite>(path);
    }
}
```

同步加载适用于 Editor 本地资源模式或已经加载的 Bundle：

```csharp
Sprite sprite = AssetsLoader.Load<Sprite>("Assets/Arts/Img/portrait.png");
```

批量加载和卸载：

```csharp
GameObject[] prefabs = AssetsLoader.LoadAll<GameObject>(
    "Assets/Arts/Bundle/Prefabs/UI");

AssetsLoader.Unload("Assets/Arts/Bundle/Prefabs/UI/InventoryUI.prefab");
```

Editor 下可在本地资源和 AssetBundle 模式间切换：

```csharp
using APLFramework.Common.Define;
using APLFramework.Common.Manager;

#if UNITY_EDITOR
AssetsManager.Instance.SetLoadMode(AssetsLoadMode.LocalAssets);
// 或
AssetsManager.Instance.SetLoadMode(AssetsLoadMode.AssetBundle);
AssetsManager.Instance.SetEditorBundlePath("D:/Build/MyBundles");
#endif
```

注意：

- `LocalAssets` 只在 Editor 下通过 `AssetDatabase` 工作；Player 不会使用此模式加载本地工程资源。
- Player 使用 AssetBundle 模式。
- 资源找不到或类型不符时，加载方法会记录错误并可能返回 `null`。
- 调用 `Unload(path, true)` 或 `UnloadAll(true)` 前，确认业务不再持有被卸载对象的引用。

## 6. 加载 protobuf 配置

配置文件须以 `TextAsset` `.bytes` 放在 `CommonDefine.ProtoByteAssetPath` 指向的目录，并有同名 protobuf 配置类型：

```text
Items.bytes → ItemsConfig
```

配置类型要实现 `Google.Protobuf.IMessage` 并提供静态 `Parser`。如果定义公开无参 `BuildIndex()`，`ConfigManager` 会在解析后调用它。

```csharp
using APLFramework.Common.Manager;

ItemConfig config = ConfigManager.Get<ItemConfig>();
ItemItem item = config?.Get(1001);
```

生成配置类是否带索引查询方法取决于项目代码生成和 partial 扩展。配置表 schema、Excel 导出器和 protobuf 代码生成器不属于本框架。

## 7. 创建和管理 UI

### 定义 UI 类型

```csharp
using APLFramework.Common.Define;
using APLFramework.Common.UI;

public sealed class InventoryUI : BaseUI
{
    public override EnumSettings.UILayerSetting UIlayer
        => EnumSettings.UILayerSetting.MainUI;
}
```

创建对应的 `InventoryUI` 预制体，并把 `InventoryUI` 组件挂到根物体上。UIManager 按组件类型名查找预制体，因此预制体名称应为 `InventoryUI`，且预制体应位于 `CommonDefine.AssetBundleKey` 指向的资源范围。

### 打开、查询、关闭

```csharp
using APLFramework.Common.Manager;
using Cysharp.Threading.Tasks;
using UnityEngine;

public sealed class InventoryEntry : MonoBehaviour
{
    public async UniTask OpenInventoryAsync()
    {
        GameObject opened = await UIManager.Instance.AsyncOpenUI<InventoryUI>();
        if (opened == null)
        {
            Debug.LogWarning("InventoryUI 打开失败。");
        }
    }

    public void CloseInventory()
    {
        UIManager.Instance.CloseUI<InventoryUI>();
    }
}
```

同步方式和已缓存实例查询：

```csharp
UIManager.Instance.OpenUI<InventoryUI>();
InventoryUI cached = UIManager.Instance.GetUI<InventoryUI>();
```

UIManager 会建立分层 Canvas、UICamera 和 UIStorage，普通面板实例关闭后通常保留缓存供重用。场景卸载时，归属于该场景的打开面板会被关闭并清理。目标工程还需要名为 `UI` 的 Unity Layer，并安装 Input System UI 模块所需依赖。

如果面板需要独立 Canvas 排序，可在 `BaseUI` 组件上启用 `Require Own Canvas`（或调用 `SetRequireOwnCanvas(true)`）。层级枚举位于 `EnumSettings.UILayerSetting`。

## 8. 使用 UpdateManager

不要让大量业务组件各自实现原生 `Update`；实现 `IUpdatable` 并显式注册。组件要在生命周期中成对注册和注销：

```csharp
using APLFramework.Common.Interface;
using APLFramework.Common.Manager;
using UnityEngine;

public sealed class TimerTask : MonoBehaviour, IUpdatable
{
    private bool paused;
    private float elapsed;

    private void OnEnable()
    {
        UpdateManager.Instance.Register(this);
    }

    private void OnDisable()
    {
        UpdateManager.Instance.Unregister(this);
    }

    public void OnRegister() { }
    public void OnUnregister() { }
    public void SetPaused(bool value) => paused = value;
    public bool IsPaused() => paused;

    public void OnUpdate()
    {
        elapsed += Time.deltaTime;
    }
}
```

也可直接调用 `Pause` / `Resume`。注册同一实例不会重复添加；回调抛出异常会被记录，不会中断同帧其他更新对象。

## 9. 使用 UniEvent

定义消息：

```csharp
using APLFramework.Common.Event;

public sealed class GoldChanged : IEventMessage
{
    public int Amount;
}
```

订阅、发送并释放订阅：

```csharp
using System;
using APLFramework.Common.Event;

IDisposable subscription =
    UniEvent.Subscribe<GoldChanged>(message =>
    {
        UnityEngine.Debug.Log($"Gold: {message.Amount}");
    });

UniEvent.SendMessage(new GoldChanged { Amount = 250 });

// 在接收方 OnDisable/Dispose 时调用
subscription.Dispose();
```

整数事件 ID 可用于旧式事件或消息路由：

```csharp
UniEvent.AddListener(1001, OnEvent);
UniEvent.SendMessage(1001, message);
UniEvent.RemoveListener(1001, OnEvent);
```

`SendMessage` 同步派发；`PostMessage` 由框架内部 Driver 在后续帧派发。事件总线是主线程 API，不应从工作线程直接调用 Unity 事件订阅/派发。

## 10. 使用对象池

### 普通引用类型

```csharp
using APLFramework.Common.Pool;
using System.Text;

var pool = new BasePool<StringBuilder>(
    factory: () => new StringBuilder(),
    maxInactive: 32,
    onReturn: builder => builder.Clear());

StringBuilder builder = pool.Get();
try
{
    builder.Append("temporary text");
}
finally
{
    pool.Return(builder);
}

pool.Dispose();
```

### GameObject 预制体

```csharp
using APLFramework.Common.Manager;
using UnityEngine;

PoolManager pools = PoolManager.EnsureRuntime();
pools.CreatePool("FloatingText", floatingTextPrefab, prewarm: 8, maxInactive: 32);

GameObject item = pools.Get("FloatingText", parent);
// 配置并显示 item

pools.Return("FloatingText", item);
```

需要回收自定义状态时，实现 `IPoolable`：

```csharp
using APLFramework.Common.Pool;
using UnityEngine;

public sealed class PooledView : MonoBehaviour, IPoolable
{
    public void OnPoolGet()
    {
        // 清空上次使用状态；该回调在激活前执行。
    }

    public void OnPoolReturn()
    {
        // 停止 Tween/粒子并清理临时引用；该回调在失活前执行。
    }
}
```

池为 Unity 主线程使用。回调中不可重入同一个池；`Clear` 只清空闲对象，`RemovePool` / `ClearAll` / `Dispose` 会销毁借出对象，调用前要确认业务不会再访问这些引用。完整说明见 [`Assets/Scripts/ZCommon/Base/BasePool/README.md`](Assets/Scripts/ZCommon/Base/BasePool/README.md)。

## 11. 日志和小工具

```csharp
using APLFramework.Common.Utils;

ULogger.Instance?.LogInfo("初始化完成");
ULogger.Instance?.LogWarning("资源未配置");
ULogger.Instance?.LogError("加载失败");
```

`ULogger` 将消息映射到 Unity Console 的普通、Warning 和 Error 日志。其他工具包括 `Extensions` 的 GameObject/Transform 扩展，以及 `UIUtils` 中面向 UGUI/TMP 的辅助方法。

`RuntimeLogConsole` 仅在 Editor 编译，在 Play Mode 以 IMGUI 显示日志，快捷键为 `Shift+F2`。它不是打包后的 Player 日志界面。

## 12. 常见问题

### 资源加载返回 null

- 确认框架初始化完成；
- 确认路径位于 `CommonDefine` 配置的资源范围；
- AssetBundle 模式确认 Unity 主 Manifest、业务 `AssetsMainfest.json` 和目标 Bundle 完整且一致；
- 确认请求的 Unity 类型与资源实际类型一致；
- 同步加载前检查 `AssetsLoader.IsReady(path)`，或改用 `LoadAsync`。

### 配置类型找不到

- 文件需是 `*.bytes` TextAsset；
- `foo.bytes` 对应类型名为 `fooConfig`（大小写按生成代码保持一致）；
- 类型必须实现 `IMessage` 并有静态 `Parser`；
- 确认配置目录和 Google.Protobuf 程序集已配置；
- 如果在初始化时建索引，确认索引方法为公开无参 `BuildIndex()`。

### UI 打不开

- 预制体需包含对应的 `BaseUI` 派生组件；
- 预制体名与 UI C# 类型名一致；
- 预制体位于 `CommonDefine.AssetBundleKey` 搜索路径；
- 确认 UI Layer、EventSystem/Input Module 和资源初始化正常。

### 对象池状态异常

- 不要在 `IPoolable` 回调里重入当前池；
- `OnPoolGet` 中不要假设 `Awake` 已执行；
- 业务组件需自行重置文本、Tween、粒子、物理状态和回调引用；
- 不要在对象仍被业务使用时调用 `RemovePool`、`ClearAll` 或 `Dispose`。

## 13. 许可证

框架使用 MIT License，见 [`LICENSE`](LICENSE)。Unity、UniTask、DOTween、TextMeshPro、Input System、Google.Protobuf 等第三方依赖按各自许可证和分发条款使用；接入方需自行确认依赖版本与许可证要求。
