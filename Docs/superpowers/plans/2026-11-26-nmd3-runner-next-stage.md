# NMD3 Runner Movement and Coin Route Implementation Plan

> For agentic workers: REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 在 0–168 米跑酷段加入《忍者必须死3》式的二段跳和金币弧线，让玩家用「跳 → 空中再按 Space → 吃高金币」完成一条可读、可练的路线，同时不破坏现有绳索、Boss 和飞行流程。

**Architecture:** 二段跳完全留在 `RunnerController` 的输入/物理状态机内，不新增组件；金币是独立的轻量 `Coin` 触发器，由 `RunnerCombat` 拾取，分值写入 `RailBossEncounter.PickupScore`，继续复用现有 HUD 和计分出口。金币弧线由 `GroundTrapBuilder` 在 120–144 米的现有 `CoinLine` 路段上运行时生成，不新增路段类型、不改对象池结构。

**Tech Stack:** Unity 6000.3.24f1 LTS（Universal 3D）、C#、Unity Input System、PlayMode Test Framework、现有运行时 primitive 构建器。

**Spec:** `Docs/superpowers/specs/2026-11-26-nmd3-runner-next-stage.md`

## Global Constraints

- 基线是 `runner-prototype` @ `6581ace`；开始前确认工作区干净、13 项 PlayMode 测试通过。
- 不改 Boss 的 `TriggerX=170`、`IntroDuration=1.4`、`FirstWarningDuration=1.8`、`BossDuration=12.6`、低扫/高扫轮次和飞行 6 秒。
- 不改绳索落绳规则：空中先 `S` 下坠，接近绳面再 `W` 吸附；单独 `W` 不抓绳。
- 不新增路段 kind；120–144 米仍是 `CoinLine`，电芯继续生成。
- 金币只加分，不做商店、货币、连击或存档。
- 所有玩家可见文本用中文；不引入新字体、新包或外部素材。
- Unity 场景文件只能精确 `edit`，禁止整文件 `write`；此前整文件覆盖导致过 Boss 的 `runner` 引用丢失。
- PlayMode 测试在 `Time.timeScale = 2` 下运行，`WaitFor` 是 10 秒真实时间超时；测试不能依赖绝对帧数。
- 批量测试工程是 `E:\RiftRailBatch`，Unity 是 `E:\Unity\Editors\Editor\Unity.exe`；PlayMode 测试命令使用 `-batchmode -nographics`，不要为了截图给测试加图形参数。
- 每次提交前跑完整 PlayMode 套件；只跑单个测试不算完成。

## Review Focus

- 二段跳是否只允许一次，落地、落绳、重置、飞行后是否正确恢复。
- 二段跳是否与绳索跳下、滑铲、Boss 低扫的 Space 输入冲突。
- 金币分是否进入总分、结算拆分、重开清零，且不会重复拾取。
- 120–144 米金币是否与 6 枚电芯在位置上互相遮挡或抢触发。
- 新增测试是否依赖帧数或场景加载顺序，导致批量跑偶发失败。

---

## Task 1: Double jump

**Files:**
- Modify: `Assets/RunnerPrototype/Scripts/RunnerController.cs`（`QueueJump` 约 120–131 行、`FixedUpdate` 约 203–280 行、`ResetRun` 约 176–201 行、`BeginFlight` 约 288–308 行、`TryGrabRope` 与 `LeaveRope`、`AnimateVisuals` 约 453–496 行）
- Modify: `Assets/Tests/PlayMode/RunnerEndlessTests.cs`

**Interfaces:**
- `public int AirJumpsRemaining { get; }`：返回 `Mathf.Max(0, maxAirJumps - airJumpsUsed)`。
- `[SerializeField, Min(0.1f)] private float airJumpSpeed = 8.5f;`
- `[SerializeField, Min(1)] private int maxAirJumps = 1;`
- `private int airJumpsUsed;`
- `private float airJumpDeadline = float.NegativeInfinity;`
- `private float airFlipRemaining;`
- `private const float AirFlipDuration = 0.28f;`

**Steps:**

- [ ] 先写失败测试 `DoubleJumpRaisesApexAboveSingleJump`：
  - 开头取 `Component controller = runner.GetComponent("RunnerController");`，测试程序集不能直接引用 `RiftRail`，用现有 `CombatValue<int>(controller, "AirJumpsRemaining")`。
  - `StartAt(2f)`，`Reach(8f)`，`Tap(Key.Space)`。
  - 采样 1.2 游戏秒内的最高 `runner.position.y`，断言单跳最高点 `< 2.8f`。
  - `Tap(Key.R)` 回到 Ready，再 `StartAt(2f)`、`Reach(8f)`、`Tap(Key.Space)`。
  - `WaitFor(() => runner.position.y > 2.1f)` 后第二次 `Tap(Key.Space)`。
  - `WaitFor(() => runner.position.y > 3.2f)`，断言 `CombatValue<int>(controller, "AirJumpsRemaining") == 0`。
  - 运行该测试，确认在实现前失败；记录失败输出。
- [ ] 在 `QueueJump` 中区分地面跳和空中跳：
  - 绳索分支保持现状：设置 `jumpFromRopeRequested` 后返回。
  - 如果 `TryGetSupport(out _)` 为真：设置 `jumpDeadline = Time.time + 0.10f`，清空 `airJumpDeadline`，返回。
  - 否则如果 `airJumpsUsed < maxAirJumps`：清空 `jumpDeadline`，设置 `airJumpDeadline = Time.time + 0.12f`。
- [ ] 在 `FixedUpdate` 中增加落地重置和二段跳消费，放在 `TryGrabRope` 之后、滑铲判断之前：
  - `bool grounded = TryGetSupport(out _);`
  - `if (grounded) airJumpsUsed = 0;`
  - 地面跳分支：`wantsJump && grounded` 时 `velocity.y = jumpSpeed`，`airJumpsUsed = 0`，`airJumpDeadline = float.NegativeInfinity`。
  - 空中跳分支：`else if (Time.time <= airJumpDeadline && !grounded && airJumpsUsed < maxAirJumps)` 时清空 `airJumpDeadline`、`airJumpsUsed++`、`velocity.y = airJumpSpeed`、`airFlipRemaining = AirFlipDuration`、`RunnerFeedback.Jump()`。
  - 顺序必须是「先地面、后空中」，避免同帧双重起跳。
- [ ] 在所有重置路径清空新状态：
  - `ResetRun`、`BeginFlight`：`airJumpsUsed = 0; airJumpDeadline = float.NegativeInfinity; airFlipRemaining = 0f;`
  - `TryGrabRope` 成功吸附时：`airJumpsUsed = 0; airJumpDeadline = float.NegativeInfinity; airFlipRemaining = 0f;`
  - `LeaveRope`：`airJumpsUsed = 0; airJumpDeadline = float.NegativeInfinity; airFlipRemaining = 0f;`
- [ ] 在 `AnimateVisuals` 加短促翻转：
  - 方法开头、`IsFlying`/滑铲分支之前递减 `airFlipRemaining`。
  - 普通跑动分支计算 `float spin = airFlipRemaining > 0f ? -360f * (1f - airFlipRemaining / AirFlipDuration) : 0f;`
  - 最终旋转改为 `Quaternion.Euler(0f, 0f, lean + spin)`。
  - 不改变滑铲和飞行的视觉分支。
- [ ] 跑 `DoubleJumpRaisesApexAboveSingleJump`，确认通过；如果最高点不到 3.2f，优先调 `airJumpSpeed`，不要改金币高度。
- [ ] 跑完整 14 项套件（原有 13 项 + 新二段跳），确认原有 13 项不回归。

**Commit:** `Add a second jump to the runner`

---

## Task 2: Coin pickup, score, and arc

**Files:**
- Create: `Assets/RunnerPrototype/Scripts/Coin.cs`
- Modify: `Assets/RunnerPrototype/Scripts/RunnerCombat.cs`（`OnTriggerEnter` 约 182–193 行）
- Modify: `Assets/RunnerPrototype/Scripts/RailBossEncounter.cs`（分数属性约 63–67 行、`OnRunnerPhase` 约 79–88 行）
- Modify: `Assets/RunnerPrototype/Scripts/GroundTrapBuilder.cs`（`AddEnergyCells` 约 74–90 行，新增 `AddCoinArc` 和 `coinMaterial`）
- Modify: `Assets/RunnerPrototype/Scripts/EndlessTrack.cs`（`CoinLine` 的 `CreateSegment` 分支）
- Modify: `Assets/RunnerPrototype/Scripts/RunnerHud.cs`（`UpdateBreakdown` 约 228–245 行）
- Modify: `Assets/Tests/PlayMode/RunnerEndlessTests.cs`

**Interfaces:**
- `public sealed class Coin : MonoBehaviour`
  - `public int Value { get; }`
  - `public void Configure(int value)`
  - `public void SetVisual(Transform visual)`
  - `public bool TryCollect()`：第一次返回 true，关闭 collider 并隐藏 visual；之后返回 false。不要对金币自身 `gameObject.SetActive(false)`：父路段回收时不会自动重新激活被自禁用的子物体，`OnEnable` 就不会再跑。
  - `OnEnable()` 必须重置 `collected`、`Collider.enabled = true`，并把 visual 重新激活；路段池会复用同一批金币，不能只在第一次经过时有金币。
- `RailBossEncounter`
  - `public int PickupScore { get; private set; }`
  - `public void AddPickupScore(int value)`：只接受正数，累加。
  - `Score => runner.Distance + DamageScore + KillScore + TimeScore + FlightScore + PickupScore;`
  - `OnRunnerPhase(Ready)` 中 `PickupScore = 0;`
- `RunnerCombat.OnTriggerEnter` 先处理 `EnergyCell`，再处理 `Coin`；金币不消耗能量、不触发武器冷却。
- `public static void AddCoinArc(GameObject segment)`
  - 8 枚金币，局部坐标 `x = 4f + i * 2f`，`i = 0..7`。
  - `t = i / 7f`，`y = 1.15f + Mathf.Sin(t * Mathf.PI) * 2.65f`，最高约 3.8 米。
  - `z = 0.35f`，与电芯的 `z = 0` 错开，避免视觉重叠。
  - 每枚挂 `SphereCollider`（`isTrigger = true`，`radius = 0.65f`）和 `Coin`，分值 10。
  - 触发半径 0.32 的实测结果是单跳 30、二段跳 30：二段跳只是用 x=128 的高币换掉 x=126 的肩币，无法证明路线差异。0.65 的实测结果是 40/50，15/15 通过；这是为保证「单跳明显更少、二段跳至少 50 分」而放宽的拾取容差，不改金币高度和测试阈值。
  - 视觉用 `CreateVisual(..., PrimitiveType.Cylinder, ..., new Vector3(0.34f, 0.06f, 0.34f), coinMaterial, Quaternion.Euler(90f, 0f, 0f))`。
- `EndlessTrack` 的 `CoinLine` 分支同时调用 `AddEnergyCells(instance)` 和 `AddCoinArc(instance)`；不新增 kind，不改 `KindNames`。

**Steps:**

- [ ] 先写失败测试 `CoinArcRewardsDoubleJumpAndAddsScore`：
  - 开头取 `Component boss = GetBoss();`，用现有 `CombatValue<int>(boss, "PickupScore")` 读分。
  - `StartAt(112f)`，`Reach(118f)`。
  - 第一次单跳：`Reach(123f)`，`Tap(Key.Space)`，`Reach(140f)`，记录 `CombatValue<int>(boss, "PickupScore")`。
  - `Tap(Key.R)`，`StartAt(112f)`，`Reach(123f)`，`Tap(Key.Space)`，`WaitFor(() => runner.position.y > 2.1f)`，`Tap(Key.Space)`，`Reach(140f)`，记录第二次 `CombatValue<int>(boss, "PickupScore")`。
  - 断言第二次 `> 第一次`，且第二次 `>= 50`；这证明二段跳至少多拿到几枚高处金币。
  - 在实现前运行，确认失败；如果编译失败是因为 `PickupScore` 不存在，也算预期的红。
- [ ] 实现 `Coin`：`Configure` 保存分值，`SetVisual` 保存旋转用的 Transform，`OnEnable` 重置拾取状态与 collider，`Update` 每帧让 visual 绕自身 Y 轴旋转 `180 * Time.deltaTime`。拾取后只关 collider 和 visual，不要自禁用 GameObject，否则父路段对象池复用时金币不会回来。
- [ ] 实现 `RailBossEncounter` 的 `PickupScore` 和 `AddPickupScore`，接入 `Score` 与 Ready 重置。
- [ ] 修改 `RunnerCombat.OnTriggerEnter`：
  - 保留现有 `if (!IsRunning) return;` 语义。
  - 先把 `EnergyCell` 分支抽成独立块，处理完 `return`。
  - 再 `other.TryGetComponent(out Coin coin)`；`coin.TryCollect()` 成功后 `encounter?.AddPickupScore(coin.Value)`，并调用 `RunnerFeedback.Pickup(coin.transform.position)`。
- [ ] 在 `GroundTrapBuilder` 加 `coinMaterial` 缓存和 `AddCoinArc`；材质用金色，和现有 `MakeMaterial` 风格一致。
- [ ] 在 `EndlessTrack.CreateSegment` 的 `CoinLine` 分支接入 `AddCoinArc`。
- [ ] 修改 `RunnerHud.UpdateBreakdown`：
  - 把 `bossScore` 拆成 `bossScore` 和 `pickupScore`。
  - `show` 条件加上 `pickupScore > 0`。
  - 失败行追加 `金币 {pickupScore}`；完成行追加 `金币 {pickupScore}`（为 0 时不显示）。
- [ ] 运行 `CoinArcRewardsDoubleJumpAndAddsScore`，确认单跳与二段跳的分差来自高处金币；如果单跳也能拿满，调触发半径或弧线，不要改测试阈值来掩盖。
- [ ] 跑完整 15 项套件，确认 `GroundOpeningFollowsRavensNestLayout`、`RunsBeyond300`、`ChargedPulse...` 都不回归；如果 `ChargedPulse` 因金币/电芯触发顺序失败，修触发顺序，不删金币。

**Commit:** `Add coin pickups and a coin arc over the charge lane`

---

## Task 3: Teach double jump and document the route

**Files:**
- Modify: `Assets/RunnerPrototype/Scripts/RunnerHud.cs`（教程约 127–143 行）
- Modify: `Assets/Scenes/RunnerEndless.unity:3666`（只改 `m_Text` 一行）
- Modify: `Assets/Tests/PlayMode/RunnerEndlessTests.cs`（在 `DoubleJumpRaisesApexAboveSingleJump` 开头加 HUD 断言）
- Modify: `README.md`

**Steps:**

- [ ] 更新 HUD：
  - 距离 `< 16` 且未在绳索/Boss/飞行时，显示 `"二段跳   /   空中再按 空格"`。
  - 120–136 米改为 `"金币/电芯   /   二段跳吃高金币"`；保留电芯仍可拾取的语义。
  - 不覆盖绳索、Boss、飞行的优先级。
- [ ] 在 `DoubleJumpRaisesApexAboveSingleJump` 的 `StartAt(2f)` 后加 `yield return null;`，取 `GameObject.Find("Encounter Hint").GetComponent<Text>()`，断言文本包含 `"二段跳"`。
- [ ] 只改场景控制行 `Assets/Scenes/RunnerEndless.unity:3666`：
  - 旧：`空格 跳跃   S 滑铲/下坠   W 落绳   J 回旋刃   K 脉冲   R 重开`
  - 新：`空格 跳跃/二段跳   S 滑铲/下坠   W 落绳   J 回旋刃   K 脉冲   R 重开`
  - 用 `edit` 精确替换，不重写场景。
- [ ] 更新 README：
  - 开头一段加入二段跳和金币路线。
  - 操作表 Space 行加「空中再按一次二段跳」。
  - 2.1 跑酷段加金币弧线、120–144 米、二段跳吃高线。
  - 2.4 计分表加「金币 每枚 +10」。
  - 测试节改为 15 项，结果文件写 `results-nmd3-1.xml`，耗时以实际输出为准。
  - 第 3 节课内内容「动画」加二段跳翻转，「UI」加金币分。
- [ ] 跑完整 15 项套件，确认 HUD 断言和原有 13 项都通过。

**Commit:** `Teach double jump and document the coin route`

---

## Task 4: End-to-end verification and handoff

**Files:**
- No production changes expected.
- Update `README.md` test numbers only if the final run differs.

**Steps:**

- [ ] 把以下文件同步到 `E:\RiftRailBatch`：`RunnerController.cs`、`Coin.cs`、`RunnerCombat.cs`、`RailBossEncounter.cs`、`GroundTrapBuilder.cs`、`EndlessTrack.cs`、`RunnerHud.cs`、`RunnerEndlessTests.cs`、`RunnerEndless.unity`。
- [ ] 运行完整 PlayMode：
  `& E:\Unity\Editors\Editor\Unity.exe -batchmode -nographics -projectPath E:\RiftRailBatch -runTests -testPlatform PlayMode -testResults E:\RiftRailBatch\results-nmd3-1.xml -logFile E:\RiftRailBatch\unity-nmd3-1.log`
- [ ] 轮询 `results-nmd3-1.xml` 直到出现 `test-run`；确认 `testcasecount=15 passed=15 failed=0`，记录 duration。
- [ ] 在正常编辑器里从 0 米跑到 Boss 前：确认 0–16 米能读到二段跳提示；在 120–144 米单跳只吃低金币、二段跳吃到高金币；确认绳索落绳、Boss 低扫/高扫仍按原样工作。
- [ ] 如果测试通过但实际手感不对，优先调 `airJumpSpeed`、金币弧线峰值和 HUD 文案；不要新增第三段跳或新的陷阱类型。
- [ ] 确认 `git status` 只包含预期文件；提交并推送：
  `git add Assets README.md Docs` → `git commit -m "Add NMD3 double jump and coin route"` → `git push`。
- [ ] 用 `git rev-parse HEAD` 和 `git ls-remote --heads origin runner-prototype` 确认远端 hash 一致。

---

## Self-Review

- **输入冲突**：Space 同时用于跳跃、二段跳、绳索跳下、飞行上升。`QueueJump` 先判断 `rope != null`，再判断地面/空中；飞行分支在 `FixedUpdate` 提前 return。Task 1 必须验证这四条路径，不只验证地面二段跳。
- **重复起跳**：`QueueJump` 在地面时清空 `airJumpDeadline`，在空中时清空 `jumpDeadline`；`FixedUpdate` 用 `grounded` 和 `airJumpsUsed` 双重限制，第三次 Space 不产生速度。
- **落绳兼容**：`TryGrabRope` 成功时清空二段跳状态；`LeaveRope` 允许一次新的空中跳。Task 1 完成后必须重跑 `RopeNeedsDownThenUpAndCarriesRunnerOverSpikes`。
- **金币重复拾取**：`Coin.TryCollect()` 用 `collected` 布尔值兜底；拾取后关闭 collider 和 visual，父路段对象池重新激活时会触发 `OnEnable` 恢复。
- **分数泄漏**：`PickupScore` 在 Ready 清零；失败/完成结算都读同一个 `encounter.Score`；重开后 HUD 的 `shownScore` 会因分数变化刷新。
- **场景安全**：只改 3666 行的 `m_Text`；不碰 `Runner` 的 fileID 和 `Boss Encounter` 的序列化引用。
- **测试稳定性**：金币测试用 `StartAt(112)`，确保 120 段在窗口内；不直接传送到 120 后立刻读分。二段跳测试在 8 米处起跳，落点仍在前 24 米直轨内，不会掉进断轨。

## Execution Handoff

Plan complete and saved to `Docs/superpowers/plans/2026-11-26-nmd3-runner-next-stage.md`. Two execution options:

1. **Subagent-Driven（推荐）**：每个 Task 由一个子代理实现，我在每个 Task 后审查 diff 和测试结果，适合这种测试链较长的改动。
2. **Native（当前会话）**：我在这个会话里按 Task 顺序直接改、直接跑测试，适合你想边看边调整手感。

选哪个？
