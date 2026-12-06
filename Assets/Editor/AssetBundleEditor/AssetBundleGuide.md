# AssetBundle 打包工具与资源加载系统

## 一、系统概览

项目采用自研的 AssetBundle 打包 + 资源加载体系，由两部分组成：

| 模块 | 位置 | 职责 |
|------|------|------|
| **打包工具** | `Assets/Editor/AssetBundleEditor/` | 配置打包条目、构建 AB 包、生成 Manifest、拷贝到 StreamingAssets |
| **资源加载系统** | `Assets/Scripts/ZCommon/` | 运行时加载资源，支持 AB 模式和编辑器本地模式双轨切换 |

---

## 二、打包工具

### 2.1 打开方式

菜单栏 **Tools → Assets Library** 打开编辑器窗口。

### 2.2 窗口功能

| 区域 | 说明 |
|------|------|
| 编辑器加载模式 | 切换 `LocalAssets`（本地模式）/ `AssetBundle`（AB 模式），持久化到 EditorPrefs |
| Output Path | AB 包的构建输出目录（项目外部路径） |
| Add Item | 添加一个新的打包条目 |
| SetUp / Normal / Low | 按优先级分组折叠展示所有条目 |
| Save Config | 保存配置到 `AssetsLibraryConfig.json` |
| Build | 执行 AB 打包 |
| Save and Build | 保存配置并打包 |
| Copy to StreamingAssets | 将输出目录中的 AB 文件拷贝到 `Assets/StreamingAssets/AssetsBundles/` |

### 2.3 打包条目配置

每个条目包含：

- **Asset**：拖入的资源或目录（通过 ObjectField 选择）
- **Path**：资源在项目中的路径（如 `Assets/Arts/Bundle/Prefabs/UIPrefab1`）
- **BundleName**：自动计算的 bundle 名称（`小写名_MD5前8位`）
- **Priority**：加载优先级（见下方说明）

### 2.4 加载优先级

| 优先级 | 枚举值 | 含义 | 运行时行为 |
|--------|--------|------|-----------|
| **SetUp** | `SetUpLevel` | 预加载 | `InitAsync()` 时**立即全部加载**，常驻内存 |
| **Normal** | `NormalLevel` | 常规 | 首次请求时**按需加载**，加载后保留在内存 |
| **Low** | `LowLevel` | 懒加载 | 首次请求时加载，用完后可调用 `Unload` 释放 |

> **注意**：如果 A bundle 中的资源引用了 B bundle 中的资源（如预制体引用贴图），B 的优先级应 **不低于** A，或确保 B 在 A 之前被加载。系统会自动处理依赖加载，但优先级配置合理可以避免不必要的运行时开销。

### 2.5 构建产物

执行 Build 后，输出目录下生成：

```
OutputPath/
├── AssetsBundles              ← Unity 主 manifest bundle（目录同名，无后缀）
├── AssetsBundles.manifest     ← 主 manifest 文本（调试用）
├── uiprefab1_99753caa.ab      ← 具体 AB 包
├── uiprefab1_99753caa.ab.manifest
├── img_2065b85b.ab
├── img_2065b85b.ab.manifest
├── ...
└── AssetsMainfest.json        ← 自定义 Manifest（记录条目、优先级、路径映射）
```

### 2.6 Bundle 命名规则

```
{小写文件/目录名}_{MD5(AssetPath)前8位}.ab
```

示例：`Assets/Arts/Bundle/Prefabs/UIPrefab1` → `uiprefab1_99753caa.ab`

### 2.7 目录型条目

当条目的 `AssetPath` 指向一个目录时，打包工具会自动递归展开目录下的所有资源文件作为该 bundle 的内容。展开逻辑位于 `AssetsLibraryBuilder.GetAllAssetsPathsInFolder`。

### 2.8 AssetsMainfest.json 格式

```json
{
    "Bundles": [
        {
            "BundleName": "uiprefab1",
            "FullBundleName": "uiprefab1_99753caa.ab",
            "Priority": "SetUpLevel",
            "AssetPath": "Assets/Arts/Bundle/Prefabs/UIPrefab1"
        }
    ]
}
```

| 字段 | 说明 |
|------|------|
| `BundleName` | 不含 MD5 的短名称 |
| `FullBundleName` | 含 MD5 和 `.ab` 后缀的完整文件名，运行时用此名加载 |
| `Priority` | 加载优先级枚举的字符串形式 |
| `AssetPath` | 打包时的原始资源路径，运行时作为查找 key |

---

## 三、资源加载系统

### 3.1 文件结构

```
Assets/Scripts/ZCommon/
├── Assets/
│   └── AssetsLoader.cs                        ← 静态门面 API（对外调用入口）
├── Define/
│   └── AssetsDefine.cs                        ← AssetsLoadMode、BundleLoadPriority、Manifest 数据类
├── Manager/
│   ├── AssetsManager.cs                       ← 核心管理器（partial 主体：初始化、公共接口）
│   ├── AssetsManagerAssetsBundleMode.cs        ← partial：AB 模式加载逻辑
│   ├── AssetsManagerLocalPathMode.cs           ← partial：编辑器本地模式加载逻辑
│   └── AssetsManagerUtility.cs                ← partial：MD5 计算等工具方法
```

### 3.2 双模式架构

```
              ┌─ LocalAssets 模式（编辑器）── AssetDatabase.LoadAssetAtPath
AssetsLoader ─┤
              └─ AssetBundle 模式 ────────── AssetBundle.LoadAsset
```

- **编辑器下**：通过 `EditorPrefs` 存储的开关决定使用哪种模式，默认 `LocalAssets`
- **打包版本**：始终使用 `AssetBundle` 模式（编译时条件 `#if UNITY_EDITOR` 控制）

### 3.3 初始化

**必须**在所有业务逻辑之前调用：

```csharp
await AssetsManager.Instance.InitAsync();
```

初始化流程：

**AB 模式：**
1. 加载 Unity 生成的主 manifest bundle → 获取 `AssetBundleManifest`（用于依赖查询）
2. 读取 `AssetsMainfest.json` → 解析为 `BundleManifestData`
3. 构建 `AssetPath → Entry` 索引和优先级分组
4. **预加载所有 `SetUpLevel` bundle**（含自动加载依赖）

**本地模式：**
1. 使用 `AssetDatabase.FindAssets` 扫描 `Assets/Arts` 目录
2. 建立资源名 → 完整路径的映射缓存

### 3.4 API 一览

所有对外调用统一通过 `AssetsLoader` 静态类：

```csharp
// 同步加载单个资源（仅 SetUp 级或已加载的 bundle 可用）
T asset = AssetsLoader.Load<T>(assetPath);

// 异步加载单个资源（所有优先级均可，推荐用法）
T asset = await AssetsLoader.LoadAsync<T>(assetPath);

// 同步加载目录下所有指定类型资源
T[] assets = AssetsLoader.LoadAll<T>(directoryPath);

// 异步加载目录下所有指定类型资源
T[] assets = await AssetsLoader.LoadAllAsync<T>(directoryPath);

// 判断资源是否已可同步加载
bool ready = AssetsLoader.IsReady(assetPath);

// 卸载指定资源的 bundle
AssetsLoader.Unload(assetPath);

// 卸载所有 bundle
AssetsLoader.UnloadAll();
```

### 3.5 路径参数支持的格式

`Load` / `LoadAsync` 的 `assetPath` 参数支持多种格式，按以下优先级依次匹配：

| 优先级 | 格式 | 示例 | 说明 |
|--------|------|------|------|
| 1 | Manifest 精确路径 | `"Assets/Arts/Bundle/Prefabs/UIPrefab1"` | 直接命中 Manifest 条目 |
| 2 | 已发现的完整资源路径 | `"assets/arts/bundle/prefabs/uiprefab1/mainviewui.prefab"` | bundle 加载后自动发现的路径（全小写） |
| 3 | 前缀匹配 | `"Assets/Arts/Bundle/Prefabs/UIPrefab1/MainViewUI.prefab"` | 请求路径以某个 Manifest 条目为前缀 |
| 4 | 短名称 | `"MainViewUI"` | 按文件名在已发现资源中查找（不区分大小写） |

> **注意**：短名称查找（第 4 级）依赖 `discoveredAssetToBundle`，只有 bundle 已加载后才能命中。SetUp 级 bundle 在初始化时已加载，其中的资源支持短名称查找；Normal/Low 级首次必须用完整路径或 Manifest 路径触发加载。

`LoadAll` / `LoadAllAsync` 的 `directoryPath` 参数是**资源路径前缀**（不是物理文件路径），用于和 Manifest 中的 `AssetPath` 做 `StartsWith` 匹配：

```csharp
// 加载所有 UI 预制体（匹配 UIPrefab1 和 UIItem 两个条目）
var prefabs = AssetsLoader.LoadAll<GameObject>("Assets/Arts/Bundle/Prefabs");

// 仅加载 UIItem 下的预制体
var items = AssetsLoader.LoadAll<GameObject>("Assets/Arts/Bundle/Prefabs/UIItem");
```

### 3.6 依赖自动加载

加载任意 bundle 前，系统会自动通过 Unity 的 `AssetBundleManifest.GetAllDependencies` 查询并**先加载所有依赖 bundle**。

典型场景：预制体 bundle 引用了贴图 bundle，加载预制体时贴图 bundle 会被自动加载，预制体上的材质/贴图引用自动生效。

```
请求加载 uiprefab1_99753caa.ab
  │
  ├─ GetAllDependencies → ["img_2065b85b.ab"]
  ├─ 自动加载 img_2065b85b.ab（贴图）
  └─ 加载 uiprefab1_99753caa.ab（预制体）
      └─ 贴图引用自动关联 ✓
```

### 3.7 卸载策略

| 方法 | 用途 |
|------|------|
| `Unload(assetPath)` | 卸载指定资源所在的 bundle，主要用于 `LowLevel` 资源释放 |
| `UnloadAll()` | 卸载所有已加载的 bundle，通常在大场景切换时调用 |

> `Unload` 的 `unloadAllLoadedObjects` 参数决定是否同时销毁已从该 bundle 中实例化的对象。默认 `false`（不销毁），设为 `true` 则已实例化的对象引用会变为 missing。

---

## 四、典型工作流

### 4.1 新增资源到 AB 系统

1. 将资源放入 `Assets/Arts/` 对应目录
2. 打开 **Tools → Assets Library**
3. 点击 **Add Item**，拖入资源或目录
4. 设置合适的 **Priority**
5. 点击 **Save and Build**
6. 点击 **Copy to StreamingAssets**

### 4.2 编辑器快速迭代

1. 窗口顶部将加载模式切换为 **LocalAssets**
2. 直接修改 `Assets/Arts/` 下的资源
3. 运行即可看到效果，无需重新打包

### 4.3 校验 AB 包正确性

1. 将加载模式切换为 **AssetBundle**
2. 确保已执行过 Build 和 Copy to StreamingAssets
3. 运行游戏，此时走 AB 加载路径
4. 检查资源是否正确加载、贴图是否正常显示

### 4.4 打正式包

1. 确保加载模式为 **AssetBundle**（打包后始终走 AB，此项影响编辑器测试）
2. 执行 **Save and Build** 确保 AB 包是最新的
3. 执行 **Copy to StreamingAssets** 将 AB 文件同步到项目内
4. 正常 Build 出包，`StreamingAssets/AssetsBundles/` 会被自动打入包体

---

## 五、注意事项

### 5.1 依赖关系

- 如果预制体引用了其他 bundle 中的资源（贴图、材质等），被引用的 bundle 必须可被正确加载
- 系统会自动处理依赖，但要确保 `AssetsMainfest.json` 和 Unity 主 manifest 都存在于 `StreamingAssets/AssetsBundles/` 中
- **修改资源后必须重新 Build + Copy to StreamingAssets**，否则 AB 包内容过期

### 5.2 路径大小写

- Unity AssetBundle 内部的资源路径全部为**小写**
- `discoveredAssetToBundle` 中存储的路径也是小写
- 短名称查找已做 `ToLower()` 处理，不区分大小写
- Manifest 中的 `AssetPath` 保持原始大小写

### 5.3 同步加载限制

`AssetsLoader.Load<T>`（同步）只能加载**已在内存中的 bundle** 里的资源：
- `SetUpLevel` 的 bundle 在初始化时已加载，可安全同步调用
- `NormalLevel` / `LowLevel` 的 bundle 首次加载时会触发同步 `LoadFromFile`，可能造成卡顿
- **推荐统一使用 `LoadAsync<T>` 异步加载**

### 5.4 编辑器与打包的差异

| 行为 | 编辑器 LocalAssets | 编辑器 AssetBundle | 打包版本 |
|------|-------------------|-------------------|---------|
| 初始化 | 扫描 Assets/Arts 目录 | 读取 StreamingAssets 下的 AB | 读取 StreamingAssets 下的 AB |
| 加载方式 | AssetDatabase.LoadAssetAtPath | AssetBundle.LoadAsset | AssetBundle.LoadAsset |
| 是否需要 Build | 否 | 是 | 是 |
| 热更新资源 | 直接修改即生效 | 需重新 Build + Copy | 需重新打包 |

### 5.5 Manifest 文件不要手动编辑

`AssetsMainfest.json` 和 `AssetsLibraryConfig.json` 由工具自动生成和管理，手动修改可能导致字段不匹配或打包异常。
