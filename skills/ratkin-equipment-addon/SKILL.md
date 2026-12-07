---
name: ratkin-equipment-addon
description: 为已有 Ratkin 3D 建模装备制作附属 Mod 的挂载槽、持用姿态或装填显示回调，并验证旧调用方与回退。适用于独立作者兼容包及相关问题排查。
---

# Ratkin 3D 装备附属 Mod

先用 [三大系统共用流程](../ratkin-apparel-addon/SKILL.md) 判断模型槽位；本旧入口仍可直接用于下方原有挂载、持用姿态、装填工作。

在仓库中优先查 `docs/modding-guide.md` 的装备与构建章节（如有），并对照目标构建的导出、已有装备声明及作者样例。

## 输入与选路

取得作者 Mod 根、包 ID、目标产品 DLL 和匹配宿主引用、实际 ThingDef、该版本的已加载模型或衣物挂点、目标姿态、实机允许的行为以及可用旧调用方二进制。确实要改挂载时再取已声明槽、规则和几何。查不到模型或目标部件就明确指出缺件。此版本的武器姿态接口服务于本体已建模 Def。

- **改变收纳挂点。** 先读武器的既有声明。`EquipmentMountSlotExtension59.stowedMountSlot` 可引用已注册槽，生产入口查当前解析结果用 `WeaponEquipment59.TryGetStowedMountSlot(Pawn, Thing, out string)`。精确作者模型已有槽时优先，用替代模型时看当前物件的声明。只有现有槽没有所需的落点、并存行为或避让空间时，独立包才需要自有槽。此时先注册规则，再 `EquipmentMountSlots59.RegisterSlot`，ID 采用包名前缀，保留现有装备许可。新规则接收身体空间锚点/边界，避免按 Def 名枚举布局。衣物占用槽与武器挂载槽各自登记。`heldSlots` 和 `stowedSlots` 是手持衣物的零基子网格筛选，省略或 null 表示全部，空数组表示该状态一个也不绘制。
- **调整已建模武器姿态。** 在作者 DLL 初始化调用 `WeaponAnimations59.Register(string, Animator)`。委托接收 `IsoRim.FigureFrame`、`Verse.Thing`、`WeaponPose59`。先检查实际阶段和部件。仅编辑该物件的局部视觉姿态。持用衣物先有本包的 `equipmentMount`，再用 `HeldApparelAnimations.Register`，委托接收 `FigureFrame`、`RimWorld.Apparel`、`ref HeldApparelPose`；握点保持物件局部坐标。保留全局握点解析器的所有权。
- **显示装填。** 对有 `reloadPart` 的模型用 `WeaponReloadAnimations59.Register(defName, owner, provider)`。返回 `null` 让原生路线处理，`Idle` 表示提供方负责但未在装填。活动状态的进度有限且在 0–1；弹药来自当前实际携带物。阶段名可空。只提供视觉输入，游戏动作和物品由原系统负责。

三类回调按 Def 每进程注册一次。查到内建或其他作者拥有该入口时报告冲突。回调依据当次传入参数，避免捕获旧存档的 Pawn 或物品。生成原子小改动和作者自己的 DLL，仅以引用方式使用核心、游戏、Unity 和 IsoRim 程序集。

## 验收与产出

编译并运行已有生产机械回归时，明确记录目标程序集身份和实际入口。若仓库有 `PolaroidRelease/PublicApi/Test-PublicApi.ps1`，传入自己的兼容宿主、实际候选、旧示例和预先确认的 SHA。保留从支持基线编好的同一调用方，在候选上直接跑，验证旧注册和持用/收纳差。另测重复注册、空回调、无效锚点或槽，以及无状态或故障时的既有回退。

用测试档看真实持、放、收纳、同物件双绘和正常退场。装填另看中断与回原姿势。新规则需一个作用例和一个旧行为对照。交文件清单、签名/所引用字段、构建与复跑命令、实际观察和未验范围。无宿主时保留离线结果，避免据此签已实载。
