# APLFramework.Common

### 需要注意，相关工具链与Editor脚本等已上传部分，后续还在整理中，整理完成后会一并上传，不需要使用者自己额外编写相关工具

面向 Unity 项目的 C# 通用框架代码，提供资源与配置加载、UI 生命周期管理、集中式更新、事件分发、对象池和若干基础组件。

本仓库包含框架源码、使用说明及 MIT License。当前源码来自 `AIAgentDemo` 的 `Assets/Scripts/ZCommon`；它不是一份已经发布到 UPM 的独立 Unity Package，也不包含示例项目中的 `Assets/Editor` AssetBundle 构建器、游戏业务代码或完整配置生成工具。

## 功能概览

| 模块 | 提供的能力 | 主要入口 |
|---|---|---|
| 资源 | Editor 本地资源模式、AssetBundle 模式、同步/异步加载、目录批量加载、卸载与资源状态查询 | `AssetsManager`、`AssetsLoader` |
| 配置 | 从指定目录加载 Protocol Buffers `.bytes`，调用生成类型的 `Parser` 和可选 `BuildIndex`，完成后统一发布 | `ConfigManager` |
| UI | 按 `BaseUI` 类型打开/关闭、缓存普通面板、异步创建、层级排序、场景归属清理 | `UIManager`、`BaseUI` |
| 更新 | 管理 `IUpdatable` 生命周期、暂停/恢复；遍历快照支持更新回调中注册或注销 | `UpdateManager` |
| 事件 | 按消息类型或整数 ID 分发；支持同步发送、延迟到后续帧发送和可释放订阅 | `UniEvent` |
| 对象池 | 普通引用类型池、GameObject 池、池管理器和池化回调 | `BasePool<T>`、`GameObjectPool`、`PoolManager` |
| 辅助 | 单例基类、共享异步等待、日志、UI 工具、时间倍率数据对象 | `Singleton<T>`、`MonoSingleton<T>`、`SharedTask`、`ULogger`、`UIUtils`、`TimeService` |
| UI 基类 | 面板、Tips、列表项基类；UGUI 网格多方向描边组件 | `BaseUI`、`BaseTipsUI`、`UIBaseItem`、`TextRoundedOutline` |
| 编辑器日志窗 | Editor Play Mode 内的 IMGUI 日志查看器，快捷键 `Shift+F2` | `RuntimeLogConsole` |

## 适用范围与依赖

该源码在以下项目环境中集成、编译或使用；这不等于已验证所有 Unity 版本和平台：

- Unity `2022.3.62f3`
- UniTask（项目通过 `com.cysharp.unitask` 引用）
- Unity Input System `1.11.2`
- TextMeshPro `3.0.7`
- Unity UGUI `1.0.0`
- DOTween（`UIUtils` 的按钮缩放效果使用）
- Google.Protobuf（项目使用 `Google.Protobuf.dll`，配置加载器依赖 protobuf API）

不同项目应以自己的 Unity/Package Manager 版本和程序集配置为准。`APLFramework.Common.asmdef` 显式引用 UniTask、Input System 和 TextMeshPro；UGUI、DOTween 和 Google.Protobuf 还需要在目标项目中可被程序集解析。

Android AssetBundle 读取代码包含 UnityWebRequest 路径；真机冷启动、实机 jar 路径与各设备差异没有在所有目标设备上验证。发布前请在目标 Unity 版本和设备上自行构建、安装和测试。

## 接入

### 1. 加入源码

将框架源码目录整体复制到 Unity 项目的 `Assets/Scripts/ZCommon`，保留 `.meta` 文件及 `APLFramework.Common.asmdef`。安装包管理依赖，并确认 asmdef 引用在目标工程中解析正确。

`ZCommon` 的设计边界是不依赖具体游戏的 `ZGame` / `Config` 业务程序集。配置数据类型可以由游戏程序集提供，但应由业务层负责数据定义。

### 2. 调整项目路径

当前实现的默认路径定义在 `APLFramework.Common.Define.CommonDefine`：

```csharp
public static readonly string EditorLoaclAssetsPath = "Assets/Arts";
public static readonly string AssetBundlePath = "AssetsBundles";
public static readonly string AssetBundleKey = "Assets/Arts/Bundle/Prefabs";
public static readonly string ProtoByteAssetPath = "Assets/Arts/Bundle/ProtoBytes";
```

本地资源扫描目录、AssetBundle 输出/加载路径、UI 预制体搜索目录和配置 `.bytes` 目录都是实现中的默认值。接入其他项目时，应检查并按项目结构调整，而不是假设可以直接沿用。

### 3. 初始化

`ScriptInitManager` 初始化顺序为：`UpdateManager` → `UniEvent` → `AssetsManager` → `ConfigManager`。初始化完成前，不要调用依赖资源或配置的接口。

```csharp
using APLFramework.Common.Manager;
using Cysharp.Threading.Tasks;
using UnityEngine;

public sealed class FrameworkBootstrap : MonoBehaviour
{
    private async void Start()
    {
        ScriptInitManager manager = gameObject.AddComponent<ScriptInitManager>();
        await manager.InitializeAsync();

        // 框架资源与配置初始化完成后，再初始化游戏业务。
    }
}
```

`ScriptInitManager.Awake` 本身也会开始初始化；调用 `InitializeAsync` 可等待同一个初始化操作。初始化失败会回滚资源管理器状态，允许调用方再次尝试。生产项目应自行处理 `async void Start` 的异常，或将它改为项目所用的异步生命周期模式。

`UIManager` 在打开 UI 时会初始化自身。若要在显式启动阶段初始化，可在资源系统 ready 后调用：

```csharp
UIManager.Instance.Init();
```

> 如果项目已有初始化入口，建议在那里编排顺序，而不是重复创建多个 Bootstrap 或多个同类管理器。

## 资源加载

`AssetsLoader` 是业务代码使用的静态外观；底层由 `AssetsManager` 处理本地或 AssetBundle 加载。

```csharp
using APLFramework.Common.Assets;
using Cysharp.Threading.Tasks;
using UnityEngine;

public sealed class IconView : MonoBehaviour
{
    public async UniTask LoadAsync()
    {
        Sprite icon = await AssetsLoader.LoadAsync<Sprite>(
            "Assets/Arts/Img/Icons/energy.png");

        if (icon != null)
        {
            GetComponent<UnityEngine.UI.Image>().sprite = icon;
        }
    }
}
```

常用入口：

```csharp
T asset = AssetsLoader.Load<T>(assetPath);
T assetAsync = await AssetsLoader.LoadAsync<T>(assetPath);
T[] assets = AssetsLoader.LoadAll<T>(directoryPath);
T[] assetsAsync = await AssetsLoader.LoadAllAsync<T>(directoryPath);
bool ready = AssetsLoader.IsReady(assetPath);

AssetsLoader.Unload(assetPath, unloadAllLoadedObjects: false);
AssetsLoader.UnloadAll(unloadAllLoadedObjects: true);
```

### Editor 模式与 AssetBundle 模式

- Editor 默认使用本地资源模式，通过 `AssetDatabase` 在 `CommonDefine.EditorLoaclAssetsPath` 下查找资源。此模式受 `#if UNITY_EDITOR` 限制，不会在 Player 中回退到 AssetDatabase。
- Player 使用 AssetBundle 模式，从 `Application.streamingAssetsPath/AssetsBundles` 读取资源；也可通过 `AssetsManager.InitAsync(overrideBundlePath)` 覆盖目录。
- Editor 可通过 `AssetsManager.SetLoadMode(AssetsLoadMode.LocalAssets / AssetBundle)` 和 `SetEditorBundlePath` 选择验证模式。
- 同步加载适合本地模式及已加载的 `SetUpLevel` Bundle；需要按需读取 `NormalLevel` / `LowLevel` Bundle 时使用异步接口。
- Bundle 按完整 Bundle 名缓存；并发请求共享同一包的在途加载。卸载单个 Bundle 不应使其他无关 Bundle 的在途加载失效；`UnloadAll` 会整体失效当前加载代次。
- 资源请求按路径映射到业务 Manifest，再使用 Unity 生成的 `AssetBundleManifest` 加载依赖。具体 AssetBundle 的打包与 Manifest 生成由项目侧工具负责，不包含在此 `ZCommon` 目录中。

资源 Manifest 的序列化结构为：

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

当前实现识别的优先级名称为 `SetUpLevel`、`NormalLevel`、`LowLevel`。`SetUpLevel` 会在 AssetBundle 初始化时预加载；另两级可在资源请求时加载。上面的 Manifest 只是格式示意，Bundle 名、内容及优先级必须和实际构建结果一致。

资源请求使用路径和类型时，显式扩展名会参与匹配；以完整目录路径请求时会限制在该目录匹配。若资源路径不存在或类型不匹配，加载接口可能返回 `null`，应在业务侧检查返回值并查看日志。

## 配置加载

`ConfigManager.Init()` 扫描 `CommonDefine.ProtoByteAssetPath` 下的 `TextAsset`，将 `文件名.bytes` 对应到名为 `文件名Config` 的 protobuf 消息类型，调用其静态 `Parser` 解析；如果配置类型定义了无参 `BuildIndex()`，也会在发布前调用。

```csharp
using APLFramework.Common.Manager;

var abilityConfig = ConfigManager.Get<AbilityConfig>();
var ability = abilityConfig?.Get(1001);
```

配置类通常由项目的 protobuf schema / 导表工具生成，框架不负责设计表格 schema、生成 `.proto` 或编写 Excel 导表器。使用 protobuf 配置时，目标程序集还需引用 Google.Protobuf，生成的配置类型需要实现 `IMessage` 并提供 `Parser`。

初始化时先解析到临时集合，随后统一发布，避免解析中途失败时出现一半新、一半旧的配置。`ConfigManager.Get<T>()` 在配置尚未加载或未找到时返回 `null`。

## UI 管理

面板继承 `BaseUI`，通过 `UIManager` 按类型打开。UI 预制体须包含对应的 `BaseUI` 派生组件，预制体名称与组件类型名一致，并位于当前 `CommonDefine.AssetBundleKey` 指定的搜索目录。

```csharp
using APLFramework.Common.Manager;
using APLFramework.Common.UI;
using Cysharp.Threading.Tasks;
using UnityEngine;

public sealed class InventoryUI : BaseUI
{
    public override APLFramework.Common.Define.EnumSettings.UILayerSetting UIlayer
        => APLFramework.Common.Define.EnumSettings.UILayerSetting.MainUI;
}

public sealed class OpenInventory : MonoBehaviour
{
    public async UniTask OpenAsync()
    {
        GameObject instance = await UIManager.Instance.AsyncOpenUI<InventoryUI>();
        if (instance == null)
        {
            Debug.LogWarning("InventoryUI 未能打开。");
        }
    }

    public void Close()
    {
        UIManager.Instance.CloseUI<InventoryUI>();
    }
}
```

核心 API：

```csharp
UIManager.Instance.OpenUI<InventoryUI>();
GameObject opened = await UIManager.Instance.AsyncOpenUI<InventoryUI>();
InventoryUI cached = UIManager.Instance.GetUI<InventoryUI>();
UIManager.Instance.CloseUI<InventoryUI>();
```

普通 UI 实例会缓存复用；场景卸载时，归属于该场景的打开 UI 会关闭并清理缓存。异步打开支持同类型首次创建期间多个调用者等待，并在过期请求或场景卸载时避免继续显示旧请求。Tips 是否池化由项目侧调用方式决定；`BaseTipsUI` 只提供数据与确认/取消回调生命周期基类，本身不是弹窗业务实现。

UI 管理器会创建相机、分层 Canvas、CanvasScaler 与 GraphicRaycaster；工程需有名为 `UI` 的 Layer，并启用与项目输入方案兼容的 UI EventSystem/Input Module。`UIManager` 当前使用 `InputSystemUIInputModule`，因此需安装 Input System。

## 集中式更新

实现 `IUpdatable`，显式注册到 `UpdateManager`。请在业务组件生命周期中配对注册与注销。

```csharp
using APLFramework.Common.Interface;
using APLFramework.Common.Manager;
using UnityEngine;

public sealed class RepeatingTask : MonoBehaviour, IUpdatable
{
    private bool paused;

    private void OnEnable() => UpdateManager.Instance.Register(this);
    private void OnDisable() => UpdateManager.Instance.Unregister(this);

    public void OnRegister() { }
    public void OnUnregister() { }
    public void SetPaused(bool value) => paused = value;
    public bool IsPaused() => paused;

    public void OnUpdate()
    {
        // 每帧逻辑
    }
}
```

`UpdateManager` 使用注册版本快照处理遍历期间的增删；同一帧回调里注销会阻止后续执行，注销后重新注册会从下一帧开始参与。单个 `OnUpdate` 异常会被捕获并记录，不会阻止本帧其他对象更新。

## 事件总线

事件消息实现 `IEventMessage`。同步事件使用 `SendMessage`，需要排到后续帧时使用 `PostMessage`。

```csharp
using APLFramework.Common.Event;

public sealed class HealthChanged : IEventMessage
{
    public int Current;
}

// 订阅：Dispose 可解除订阅
IDisposable subscription = UniEvent.Subscribe<HealthChanged>(
    message => UnityEngine.Debug.Log(message.Current));

// 同步发送
UniEvent.SendMessage(new HealthChanged { Current = 80 });

// 取消订阅
subscription.Dispose();
```

也可按整数 ID 注册和发送：

```csharp
UniEvent.AddListener(1001, OnLegacyEvent);
UniEvent.SendMessage(1001, message);
UniEvent.RemoveListener(1001, OnLegacyEvent);
```

`UniEvent` 是主线程事件总线，不是跨线程队列。`PostMessage` 的递送由框架内部 Driver 在后续帧执行。普通订阅建议保留 `IDisposable` 并在对象退出时释放；旧式 `AddListener` 则须显式配对 `RemoveListener`。

## 对象池

普通 C# 引用类型：

```csharp
using APLFramework.Common.Pool;
using System.Text;

var pool = new BasePool<StringBuilder>(
    factory: () => new StringBuilder(),
    maxInactive: 32,
    onReturn: value => value.Clear());

StringBuilder builder = pool.Get();
try
{
    builder.Append("hello");
}
finally
{
    pool.Return(builder);
}

pool.Dispose();
```

GameObject 预制体池：

```csharp
using APLFramework.Common.Manager;
using UnityEngine;

PoolManager manager = PoolManager.EnsureRuntime();
manager.CreatePool("DamageText", prefab, prewarm: 8, maxInactive: 32);

GameObject instance = manager.Get("DamageText", parent);
// 使用结束
manager.Return("DamageText", instance);
// 也可以通过 manager.Return(instance) 自动查找池
```

如果实例需要清理状态，可实现 `IPoolable.OnPoolGet/OnPoolReturn`。获取回调在激活前执行，归还回调在失活前执行。位置、旋转、本地缩放会按 GameObjectPool 规则重置；文本、动画、粒子、物理速度等业务状态需要组件自行重置。

**重要生命周期规则：**

- `maxInactive` 只限制空闲缓存数，不限制同时借出的数量；达到上限时归还对象会被销毁。
- 回调中不可重入同一个池；池为 Unity 主线程 API，不保证线程安全。
- `Clear()` 只清空空闲对象；`RemovePool`、`ClearAll`、`Dispose` 会销毁借出的对象，调用方不得继续使用这些引用。
- 池不负责加载或卸载预制体资源。
- `OnPoolGet` 可能早于 `Awake`，应确保所需状态已准备好。

对象池完整合同另见 [`Assets/Scripts/ZCommon/Base/BasePool/README.md`](Assets/Scripts/ZCommon/Base/BasePool/README.md)。

## 其他基础类型

- `Singleton<T>`：普通 C# 惰性单例。
- `MonoSingleton<T>`：MonoBehaviour 单例基类。`Instance` 查找已有组件，不会自动创建；需挂在场景对象上。`global = true` 时使用 `DontDestroyOnLoad` 并执行唯一性检查。
- `SharedTask` / `SharedTask<T>`：允许多个调用者等待同一个异步操作完成，不等同于取消令牌或通用任务缓存。
- `BaseBuff`：提供 Init/Load/Unload/Tick 生命周期回调基类；不包含 Buff 叠加、持续时间、属性结算等完整业务系统。
- `BaseAbility`：当前只提供目标引用和空的生命周期方法，属于扩展骨架；不是现成的技能执行系统。
- `TimeService`：保存若干 `TimeLayer` 的倍率并以 `Time.deltaTime * scale` 返回时间增量；不修改 Unity 全局时间，也不自动驱动各子系统。
- `TextRoundedOutline`：UGUI `BaseMeshEffect`，通过多个方向复制网格形成近似圆润描边，不替换 Text 的材质。方向数越多，网格与 Overdraw 开销越高。
- `RuntimeLogConsole`：只在 `UNITY_EDITOR` 编译，使用 IMGUI 显示 Play Mode 日志，`Shift+F2` 控制；不是 Player 运行时日志 UI。

## 当前边界与注意事项

1. 资源系统要求项目提供符合该实现约定的 AssetBundle 构建结果、Unity manifest 与业务 `AssetsMainfest.json`；本仓库说明不代表提供通用打包器。
2. `CommonDefine` 中的资源目录是原集成项目默认值。项目目录布局不同，需修改路径并验证本地模式、AssetBundle 模式与 Player。
3. 同步 AssetBundle 加载仅适用于本地模式或资源已准备好的场景；按需加载优先使用 `LoadAsync`。
4. `ConfigManager` 面向 protobuf `.bytes`，不是通用 JSON/CSV/Excel 配置框架。
5. `BaseAbility` 是空实现骨架；`BaseBuff` 只管理回调，不提供完整游戏机制。
6. `TextRoundedOutline` 属于质量/性能折中方案；大字号、小屏幕与高方向数需要在目标设备上评估。
7. 本文档基于当前源码 API 编写；跨 Unity 版本、平台、渲染管线的兼容性及性能指标没有作未经验证的承诺。

## 许可证

MIT License，见 [`LICENSE`](LICENSE)。
