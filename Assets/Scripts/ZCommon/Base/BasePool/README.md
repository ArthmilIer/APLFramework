# 对象池

命名空间：`APLFramework.Common.Pool`，管理器：`APLFramework.Common.Manager.PoolManager`。
仅依赖 C# 标准库与 Unity，不引用游戏业务、配置、LeanPool 或资源加载实现。

## 预制体池

先由调用方通过已有 AssetsLoader 加载预制体，再注册到池：

```csharp
var manager = PoolManager.EnsureRuntime();
manager.CreatePool("DamageText", prefab, prewarm: 8, maxInactive: 32);
GameObject item = manager.Get("DamageText", parent);
// 使用结束后归还。也可以通过 manager.Return(item) 自动查找归属池。
manager.Return("DamageText", item);
```

- `maxInactive` 只限制空闲缓存，达到上限后归还的对象被销毁；0 表示归还即销毁。
- 已归还对象、其他池的对象：Return 返回 false，不重复调用生命周期，不销毁外部对象。
- Get 在激活前重置父节点、本地位置为零、旋转为 identity、缩放为预制体缩放。
- UI 的锚点、尺寸、文本、动画、粒子、物理速度等状态由业务组件自行重置。池不猜测这些状态。
- 实现 `IPoolable.OnPoolGet/OnPoolReturn` 可以重置实例，子节点组件也会收到回调。
- `OnPoolGet` 在激活前执行，`OnPoolReturn` 在失活前执行。回调里不要再次获取、归还或清理同一个池。
- 首次获取时 OnPoolGet 可能早于 Awake，应通过字段初始化或幂等初始化准备回调需要的引用。
- 在 inactive 根节点下实例化，预热不触发 OnEnable；不要在 OnPoolGet 中自行激活实例。
- 回调抛异常时实例会被丢弃，防止损坏实例进入缓存。异常交给调用方处理。
- Unity 原生 Awake/OnEnable/OnDisable 的执行规则仍由 Unity 控制；不要在这些回调中同步归还正在激活或失活的实例。
- 借出实例按传入 parent 所在场景管理；空闲缓存跟随 PoolManager。切场景销毁的借出实例可通过 Prune 清理统计。
- `GameObjectPool.Clear()` 只销毁空闲缓存，保留借出对象。
- `RemovePool`、`ClearAll`、`Dispose` 会销毁借出对象在内的全部实例，调用方必须停止使用这些引用。
- GameObjectPool/PoolManager 只允许 Unity 主线程调用；没有 Update、定时任务或自动清理。
- PoolManager 不卸载预制体资源。先销毁池和实例，再由资源管理调用方决定何时卸载资源。
- 可直接 new GameObjectPool(prefab, storageParent)，也可在场景挂载 PoolManager；挂载时 global=true 才跨场景保留。
- 同名池禁止重复注册；变更预制体或容量请先 RemovePool，再重新 CreatePool。

## 普通 C# 对象

```csharp
var pool = new BasePool<StringBuilder>(
    () => new StringBuilder(),
    maxInactive: 32,
    onReturn: value => value.Clear());
var buffer = pool.Get();
pool.Return(buffer);
pool.Dispose();
```

`BasePool<T>` 使用引用相等判断归属，不受 T 重写 Equals 的影响。工厂必须每次创建独立实例。
可传入 isValid 检查外部失效对象。Get 会丢弃失效缓存；Prune 清理所有失效引用并更新统计。
预热会直接调用工厂，不执行 onGet/onReturn；工厂应当返回已经适合存储的对象。
Dispose 可重复调用，销毁回调异常时仍尝试清理其他对象，最后抛出 AggregateException。
普通对象池也不保证线程安全；不要在回调中重入同一个池。
