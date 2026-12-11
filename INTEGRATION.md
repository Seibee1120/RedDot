# RedDotFramework 集成指南

目标环境：Unity 2022.3 + uGUI + TextMeshPro，本地存档使用 PlayerPrefs 或本地文件。

这份指南按“先跑通邮件红点，再接背包逐物品红点”的顺序编写。

## 1. 拷贝文件

推荐放到：

```text
Assets/ThirdParty/RedDot/
  Runtime/Core/
  Unity/
  Editor/        （可选，需要编辑器工具时再拷）
```

必须拷贝：

- `Assets/Runtime/Core/` 全部 `.cs`
- `Assets/Runtime/Core/RedDotFramework.Runtime.asmdef`
- `Assets/Unity/` 全部 `.cs`
- `Assets/Unity/RedDotFramework.Unity.asmdef`

按需拷贝：

- `Assets/Editor/` 全部 `.cs`
- `Assets/Editor/RedDotFramework.Editor.asmdef`

先不要拷贝：

- `Assets/Demo/`
- `Assets/Tests/EditMode/`
- `Tools/RedDotHarness/`

## 2. 修正 asmdef

### 2.1 Editor 依赖 Demo

`RedDotFramework.Editor.asmdef` 目前引用了 `RedDotFramework.Demo`，这是给 Demo 场景创建工具用的。

如果不拷贝 Demo：

- 从 `RedDotFramework.Editor.asmdef` 的 `references` 中删除 `"RedDotFramework.Demo"`
- 删除 `Assets/Editor/RedDotDemoSceneCreator.cs`

### 2.2 autoReferenced

`RedDotFramework.Runtime` 和 `RedDotFramework.Unity` 默认 `autoReferenced: false`。

如果游戏代码在 `Assembly-CSharp`：

- 把这两个 asmdef 的 `autoReferenced` 改成 `true`

如果游戏代码使用 asmdef：

- 给游戏代码的 asmdef 添加引用：
  - `RedDotFramework.Runtime`
  - `RedDotFramework.Unity`
- 如果直接使用自带的 `RedDotBinder` / `RedDotContentBinder`，游戏 asmdef 可能还需要引用：
  - `UnityEngine.UI`
  - `Unity.TextMeshPro`

## 3. 最小启动

先创建一个启动脚本，放在启动场景里：

```csharp
using RedDotFramework;
using RedDotFramework.Unity;
using UnityEngine;

public sealed class RedDotBootstrap : MonoBehaviour
{
    [SerializeField] private RedDotConfigAsset configAsset;
    [SerializeField] private int maxNodesPerFlush = 2048;
    [SerializeField] private bool markInitialCountsAsNew;

    private void Awake()
    {
        DontDestroyOnLoad(gameObject);

        RedDotUnityHost host = RedDotUnityHost.Create();
        host.Initialize(
            () => configAsset != null ? configAsset.BuildConfig() : BuildConfig(),
            new PlayerPrefsRedDotSeenStore("rrt." + PlayerAccount.Id + ".node."),
            maxNodesPerFlush,
            markInitialCountsAsNew);
    }

    private static RedDotConfig BuildConfig()
    {
        return new RedDotConfig()
            .Add(new RedDotNodeDefinition(1).WithName("Root").WithAggregation(RedDotAggregation.Any))
            .Add(new RedDotNodeDefinition(2).WithName("Mail").WithParents(1))
            .Add(new RedDotNodeDefinition(3).WithName("Backpack").WithParents(1));
    }
}
```

说明：

- `PlayerAccount.Id` 换成你的账号 ID；按账号隔离 PlayerPrefs。
- 如果使用场景中的 `RedDotUnityHost` 组件，可以直接给组件指定 `RedDotConfigAsset`，不需要 `Create()`。
- `markInitialCountsAsNew` 默认 false：第一次 Flush 之前的数据作为初始基线，不重新标 New。需要登录首帧就显示 New 时再打开。
- Host 在 `LateUpdate` 自动 Flush，不需要每帧手动调用。

## 4. 邮件红点最小闭环

### 4.1 配置

临时用代码配置即可。后续再换成 `RedDotConfigAsset`。

```text
Root (Any)
  Mail (Sum)
  Backpack (Sum)
```

### 4.2 UI

给邮件入口加 `RedDotBinder`：

- `nodeId` = 2
- `target` = 小红点 GameObject
- `countText` = TMP 数量文本（可选）

### 4.3 业务

```csharp
RedDotSystem system = RedDotUnityHost.System;

// 未读邮件数量变化
system.SetCount(2, unreadMailCount);

// 打开邮件并全部已读
system.SetCount(2, 0);
system.SetSeen(2, true);
```

注意：

- `RedDotBinder` 默认用 `Has`（Count > 0）控制显隐。
- `SetSeen` 只清 New，不清 Count；要让红点消失必须清 Count。
- 父节点 Root 会自动聚合 Mail 的红点。

## 5. 背包逐物品红点

### 5.1 配置

```csharp
.Add(new RedDotNodeDefinition(3).WithName("Backpack").WithParents(1))
```

### 5.2 登录时初始化

```csharp
private RedDotEntityBadgeGroup backpack;

public void InitBackpack(IReadOnlyList<long> itemUids)
{
    // 小状态量用 PlayerPrefs；状态量大用 FileRedDotEntitySeenStore
    IRedDotEntitySeenStore store =
        new PlayerPrefsRedDotEntitySeenStore("rrt." + PlayerAccount.Id + ".entity.");

    RedDotEntitySeenTracker tracker =
        new RedDotEntitySeenTracker(
            "backpack",
            store,
            RedDotMissingSeenPolicy.HideNew);

    backpack = new RedDotEntityBadgeGroup(
        RedDotUnityHost.System,
        3,
        tracker);

    backpack.Initialize(itemUids);
}
```

要求：

- 物品 UID 必须稳定、唯一、每个物品实例一个。
- 不要用物品配置 ID。
- `Initialize` 只能调用一次，传完整当前列表；之后列表变化用 `Refresh`。

### 5.3 物品行绑定

```csharp
long uid = item.Uid;

contentBinder.Bind(backpack.ContentGroup, () =>
{
    bool isNew = backpack.IsNew(uid);
    return new RedDotValue(isNew ? 1 : 0, isNew);
});
```

### 5.4 获得新物品

```csharp
backpack.Refresh(GetBackpackItemUids());
```

### 5.5 查看

```csharp
// 单个物品已读
backpack.MarkSeen(uid, GetBackpackItemUids());

// 整个背包已读
backpack.MarkAllSeen(GetBackpackItemUids());
```

### 5.6 本地文件存储

如果背包状态较大，改用：

```csharp
IRedDotEntitySeenStore store = new FileRedDotEntitySeenStore();
```

默认写到 `Application.persistentDataPath/RedDot`，不依赖服务器。

### 5.7 存进游戏存档

如果项目已经有本地存档系统：

```csharp
// 保存
save.BackpackSeen = backpack.Tracker.ExportState().Serialize();

// 读取
backpack.Tracker.ImportState(
    RedDotEntitySeenState.Deserialize(save.BackpackSeen));

backpack.Initialize(GetBackpackItemUids());
```

## 6. 账号切换

按账号隔离存储，例如：

```csharp
"rrt." + accountId + ".node."
"rrt." + accountId + ".entity."
```

或者切换账号时：

- 重新创建 Store、Tracker、BadgeGroup
- 或清空旧账号的存储

不要在账号切换后继续复用旧 Tracker。

## 7. 配置资产和 ID 常量

运行逻辑跑通后，再改用 `RedDotConfigAsset`：

1. `Tools -> Red Dot -> Create Config Asset`
2. 在 Inspector 里添加节点
3. `Tools -> Red Dot -> Validate Config Assets`
4. `Tools -> Red Dot -> Generate ID Constants`

生成文件默认在：

```text
Assets/Generated/RedDotIds.g.cs
```

注意：

- 如果游戏代码使用 asmdef，生成文件所在目录也要被游戏 asmdef 包含，或者修改生成路径。
- 多个配置资产时，生成器使用当前选中的资产；多模块项目需要按模块生成。

## 8. 构建校验

如果拷贝了 Editor 工具，`RedDotBuildValidator` 会在构建前校验所有 `RedDotConfigAsset`：

- error 会阻止构建
- warning 只打日志

如果不拷贝 Editor 工具，可以自己做类似校验，或者在 CI 里跑 `RedDotValidatorMenu` 的逻辑。

## 9. 跨设备和“默认显示/隐藏”

框架不依赖服务器，同设备跨登录完全本地。

新设备无本地状态时：

- `RedDotMissingSeenPolicy.ShowNew`：当前物品全部显示红点
- `RedDotMissingSeenPolicy.HideNew`：当前物品全部视为已读，后续新物品才显示

如果需要跨设备精确记忆，需要某种共享存储：

- 平台云存档
- 游戏自己的备份文件
- 可选服务器

这不是红点框架的服务器依赖；没有共享存储时，只能使用默认策略。

## 10. 验收清单

- [ ] 邮件 +1，邮件亮，Root 亮
- [ ] 重启游戏，未读邮件仍然亮
- [ ] 邮件清零 + Seen，红点消失
- [ ] 背包获得新物品，物品亮，背包亮
- [ ] 重启游戏，新物品仍然亮
- [ ] 打开单个物品，只消该物品红点
- [ ] 打开整个背包，全部消红点，背包归零
- [ ] 打开背包后再获得新物品，新物品亮
- [ ] 切换账号，红点不串
- [ ] 新设备默认策略符合预期
- [ ] 无效配置能阻止构建
- [ ] 批量更新不卡主线程

## 11. 常见坑

1. `autoReferenced: false` 导致游戏代码看不到命名空间。
2. Editor asmdef 依赖 Demo 导致编译失败。
3. `SetSeen` 不会清 Count，红点仍可能亮。
4. 第一次 Flush 的 New 语义与预期不一致时，检查 `markInitialCountsAsNew`。
5. 物品 UID 不稳定或不唯一，导致跨登录状态错乱。
6. 没有 `Initialize` 就调用 `Refresh`，会抛 `RedDotException`。
7. 长列表每个物品都绑定 ContentBinder，`MarkDirty` 会刷新所有绑定行；配合虚拟列表/对象池。
8. PlayerPrefs / 文件存储要按账号隔离。
