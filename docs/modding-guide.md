# Ratkin 3D Modder 开发指南

本指南以生产基线 `ed750e14` 的实际实现为准。该基线主程序集的程序集版本为 `1.0.0.0`。示例分为已用生产实现验证的路径、已过 CLR 的接口，以及仍待游戏实测的部分。安装后用实际发行版本的资源、导出和依赖复核，尤其是作者模型和注册名。

| 想做什么 | 当前入口 | 已证范围 |
| --- | --- | --- |
| 给衣物、头饰添加 3D 或显隐 | `ClothingAssets59/registry.json`、`slots.json`、`apparel-visual-rules.json` | 独立数据包已在较早原生基线穿脱、重穿和冷读；整套多体型自动适配仍按实际搭配验。 |
| 调整已建模武器、持用衣物及装填显示 | `WeaponAnimations59`、`HeldApparelAnimations`、`WeaponReloadAnimations59`；武器挂载用 `EquipmentMountSlots59` | 生产规则通过 CLR；未重编的旧武器插件已在 1.7 进地图后注册并执行持握回调。新的独立包仍须在游戏验证。 |
| 为自己的设置书页提供预览 | `SettingsPresentation.BookView` 和 `BookPreviewProvider` | 1.7 第三方书页实测选中后绘制两帧、隐藏后两帧均释放，会话已销毁。Ratkin 官方设置页的公开调用是 `SettingsEntryRoute.TryOpen()`。 |
| 新增完整第三方表情、双手动作或武器网格 | 尚无本版稳定作者入口 | 表情和动作设计、候选 SDK 与离线夹具有各自范围；在本版不要用内部触发器、Harmony hook 或实验清单冒充公开接口。 |

## 添加内容

### 1. 建立独立 Mod

选择专属包 ID，依赖 Ratkin 3D，并将作者包排在它之后。用实际发行包的 `About/About.xml` 核对依赖 ID、支持版本和排序。保留发行方声明的原生依赖；本项目的原生 3D 验证同时实载 IsoRim 和 IsoRimZ。新增物件通过普通 RimWorld `Defs/` 定义，给已有物件扩展时按需要用 `Patches/`。下树中的网格、贴图和程序集由作者提供，示例名可以替换。

```text
MyRatkinAddon/
├─ About/About.xml
├─ Defs/Apparel/MyJacket.xml               # 已有 ThingDef 时可省略
├─ ClothingAssets59/
│  ├─ registry.json
│  ├─ slots.json                         # 仅在声明新槽时需要
│  ├─ apparel-visual-rules.json           # 仅在声明显示规则时需要
│  └─ my-jacket.bin
├─ Textures/MyAuthor/Apparel/MyJacket.png
├─ Source/                               # C# 扩展才需要
└─ Assemblies/MyRatkinAddon.dll           # 只分发作者自己的 DLL
```

**可复制提示**

```text
为我建立一个独立 Ratkin 3D 附属 Mod。输入是 <作者 Mod 根>、<包 ID>、
<已安装 Ratkin 3D 根与版本>、<目标 Def 或源 XML>、<我有权使用的模型/贴图清单>。
从实际 About.xml 核依赖和顺序。只在作者根创建必要的 About、Defs 或 Patch 及资源声明。
给我逐文件清单、实际引用的 Def 和路径、缺件、离线检查命令，保存原文件和正式档。
```

### 2. 服装、头饰、槽位和显示规则

**槽位和字段一样，能复用就不新建。** 在目标版本中先查已加载的槽位声明和作者实例，按实际身体区域、层级、独占/并存和挂载行为选用现有 ID，不能按物品名或装备数量一物一槽。分类按用途区分装备器具（持用/收纳）、服装（穿着覆盖）、饰品（装饰/附着）；这是选用现有规则的依据，不是硬编码的限制类型。只有现有槽语义确实不符、且能提供可复验的冲突或贴合对照时，才新增一个可供其他物件复用的槽。

多槽衣物可在 `occupies` 里声明全部实际占用，但占用、互斥和层级不是解算完成的证据；当前已核生产服装路径会取一个服装层级，默认基座只接受躯干锚点。兜帽衫等横跨头和身的衣物，应在目标包分别查头/颈/肩/躯干是否实际参与接触，并查整件只提交一次、不因调换槽列表顺序漏算。没有逐区证据就标记未验证，不加专属槽或按 Def 名补洞。这里的占用槽不是 `surfaces` 的材质子网格。

#### 普通躯干衣物

这是最小声明示意。先在游戏内容中有 `MyAuthor_LightJacket` apparel ThingDef。`my-jacket.bin` 必须是真实 FPL1 模型、单子网格并已对齐 Thin 参考体。PNG 放在 `Textures/MyAuthor/Apparel/MyJacket.png`，按该材质的兼容资产确定贴图和控制图；有多个子网格就补实际 `surfaces`。

```json
[
  {
    "defName": "MyAuthor_LightJacket",
    "anchor": "body",
    "texture": "MyAuthor/Apparel/MyJacket",
    "baseModel": "my-jacket.bin",
    "type": "cloth",
    "occupies": ["my.author.jacket.outer"]
  }
]
```

把下面放在同包的 `ClothingAssets59/slots.json`。目标版已有合适槽时使用实际 ID，省下这份文件。相同 ID 的槽不能重复注册。

```json
[
  {"id": "my.author.jacket.outer", "exclusive": true, "layer": 15.5}
]
```

- `baseModel` 是同目录文件名；该入口使用 `anchor: "body"`，并且不同时声明 `equipmentMount`。`type` 的 `cloth` 或 `rigid` 选择适配方式。`occupies` 需要互异的非空已注册槽 ID。不能通过声明把 RimWorld 原生拒绝的组合改成合法。
- `exclusive` 决定同一占用槽是否互斥。较小的 `layer` 靠内，较大的靠外，支持有限小数。多槽取声明中的最大值；全未声明、显式 `null` 或旧两参注册时，沿原生最高 `drawOrder`。C# 可调用 `EquipmentMountSlots59.RegisterOccupancySlot(string, bool)`，或三参重载加 `double? layer`。同一个 ID 选一种注册入口。
- `texture` 与按体型覆盖的 `textures` 使用游戏内容路径，省略 `Textures/` 和扩展名。用作者前缀避免内容路径冲突。网格文件由登记它的包提供。同一 `defName` 由后一个成功注册的条目提供资产。
- 先查作者实际单穿资产及当前身体键。`fits` 可显式映射 `Thin`、`HulkChest`、`FatChest`、`Child` 等实际支持的键。`downedFits` 以已有站姿 fit 为前提。`wornBodies` 引用该件所需的已验证穿衣身体代理。目标版仍可能读取旧 `layerFits`。它只用于解释或迁移旧版本；新增内容使用单件体型基座与通用规则，禁止新增或扩展指定穿搭选模登记。迁移时记录旧条目原身份、体型与源哈希。多体型和多包覆默认基座的后续设计没有在此基线开放新声明。缺专配与缺所有可用资产是两种状态。

现有占用槽及武器挂载 API 继续使用上述 Ratkin 入口。统一槽位迁移通过旧 ID 归一化衔接现行声明与求解规则。扩展槽位类型、替换规则与旧 ID 的具体映射待候选验证后提供。

#### 头饰与多材质

头饰入口使用 `"anchor": "head"` 和作者实际导出的 `"fits": {"Thin":"my-hat-thin.bin"}`。按目标发型、耳型和需要的角度、高度、覆盖范围选择已有 `headwearFit` 示例，保留配置中的实物哈希和相对路径。没有适配资产时省略该项。省略该项不等于通用头部形变已经覆盖：按现有入口提交可验证的头部模型，实际换头模、体型和叠穿验证后再报告支持。多子网格用 `surfaces` 按子网格次序逐槽提供 `material`、`texture` 和该材质要求的 `control`，需要时提供 `outline`。顶层与槽级可用材质不同；用已有同材质生产资产和导出器核对，勿把单贴图样例套给多槽网格。

FPL1 是小端二进制。三项 int32 头为 `0x46504C31`、顶点数、子网格数，随后为独立数组的 float32 位置 XYZ、法线 XYZ、UV、每顶点描边权重。各子网格依次是 int32 材质 ID、索引数、三角索引。生产读入交换每个三角形最后两个索引；以已验证项目导出器和同锚点 FPL1 保持绕序。`OBJ` 或 `FBX` 可作输入，须导出后才填 `baseModel` 或 `fits`。

#### 显隐和装备合法性

可在 `ClothingAssets59/apparel-visual-rules.json` 声明以下同包作者规则，假设两件均是游戏实际可穿的 ThingDef。

```json
[
  {"defName":"MyAuthor_Pack","displayTags":["my.author.back.soft"]},
  {"defName":"MyAuthor_LightJacket","hidesTags":["my.author.back.soft"],"priority":10}
]
```

优先级较高的可见物件以 `hidesTags` 匹配低位物件的 `displayTags`，同优先级按穿戴顺序。已隐藏条目不会再隐藏别件。后加载包对同 Def 整条替换。文件 `[]` 不改旧规则；用同一个 Def 的 `"hidesTags":[]` 清该件标签，需要保留的其它字段随整条重写。省略标签默认空数组，显式 `null` 被拒绝。显示标签不决定谁占槽。验缺模型、适配拒绝和原版穿戴规则时分别观察，避免把单穿着衣正确当作叠穿可见正确。

**可复制提示**

```text
使用 $ratkin-apparel-addon。输入是 <作者 Mod 根和包 ID>、<目标产品版本>、
<已有 apparel ThingDef>、<已获权且已套在角色上的源模型及参考体>、
<准备好的 FPL1/贴图/材质槽>、<目标体型和姿态>、<实际槽位与原生合法搭配对照>。
核对该体型作者原模和默认基座，只生成匹配的最小声明差分。交文件清单、
有效路径与模型身份、合法性/3D 检查结果、故障分类和待实测场景。
```

### 3. 装备挂载、持用姿态和装填显示

**挂载设计目标。** 先按层解完服装与饰品，再用该次求解后的实际外形与同区已摆放器具解收纳装备。贴身只作软目标：有限避让，不强贴、不悬空；拥挤可允许轻微嵌入，但不能明显穿出或颠倒层级。盾与背包或收背武器同区时，盾在外。不要为此加专用槽、固定距离或按物件特判。现有 API 和实机覆盖以目标版为准。详见[三类槽位的衔尾解算](design/architecture.md#三类槽位的衔尾解算)。

- **武器挂载槽。** 武器的 `DefModExtension` 类型为 `RatkinFacePlaybackTest.EquipmentMountSlotExtension59`。如下片段加入目标 ThingDef 的 `modExtensions` 列表，已有列表时保留其他项。`ratkin.back` 是生产注册的挂载槽示例。加载前确认目标已建模且允许该挂载。精确作者模型自身槽声明优先；当模型是替代件时，读取当前武器的扩展。作者额外布局可通过 `RegisterRule`、`RegisterSlot`、`RegisterClearance`、`RegisterComposition` 接入，`TryGetSlot` 查槽，`Place` 用几何与占位求布局。只有显式互斥挂点排斥其他挂载。实际收纳结果用 `WeaponEquipment59.TryGetStowedMountSlot(Pawn, Thing, out string)` 查询。
- **持用衣物。** 衣物登记 `equipmentMount` 指向同包挂点 JSON，含 `heldPosition`、`heldRotation`、`stowedPosition`、`stowedRotation`；可选 `left`／`right` 为 `contact`、`palm`、`radiusOffset`。`heldSlots`／`stowedSlots` 是零基子网格索引，缺省或 `null` 表示全部，`[]` 表示一个也不提交。`HeldApparelAnimations.Register(string, Animator)` 的委托为 `void(FigureFrame, RimWorld.Apparel, ref HeldApparelPose)`，手持时读取挂点，收纳走作者声明。保留全局 `EquipmentHands.Resolve` 的现有所有权。
- **武器姿态与装填。** `WeaponAnimations59.Register(string, Animator)` 的委托为 `void(FigureFrame, Thing, WeaponPose59)`。`WeaponReloadAnimations59.Register(string, string, Provider)` 的委托为 `WeaponReloadState59?(Pawn, Thing)`。只为有 `reloadPart` 的模型供应装填视觉；`null` 让原生尝试接管，`Idle` 继续占有权威。阶段 `Idle`、`Started`、`Active`、`Completed`、`Cancelled`，进度须有限且在 0–1；`Stage` 可空。三类回调每个 Def、每进程只注册一次，调用方只使用当前参数。回调负责姿态/显示，游戏保持物品、装填和战斗状态所有权。

```xml
<li Class="RatkinFacePlaybackTest.EquipmentMountSlotExtension59">
  <stowedMountSlot>ratkin.back</stowedMountSlot>
</li>
```

以下是现有作者示例的最小姿态路径。使用前确认该 Def 和可见 `sword` 部件在目标版实际存在，且同一个回调族仍空闲。安装后比较同一角色、同武器的有无附属包状态。静止持剑区别为局部 4°，瞄准、攻击和收纳保持各自行为。

```csharp
using IsoRim;
using RatkinFacePlaybackTest;
using UnityEngine;
using Verse;

[StaticConstructorOnStartup]
public static class MyPoseExample
{
    static MyPoseExample() => WeaponAnimations59.Register("RK_OneHanded", Adjust);

    private static void Adjust(FigureFrame figure, Thing weapon, WeaponPose59 pose)
    {
        if (!pose.Held || pose.Aiming || pose.AttackAgeTicks >= 0 ||
            !pose.Parts.TryGetValue("sword", out var sword) || !sword.Visible)
            return;
        sword.BodyLocal *= Matrix4x4.Rotate(Quaternion.AngleAxis(4f, Vector3.up));
    }
}
```

**可复制提示**

```text
使用 $ratkin-equipment-addon。输入是 <作者 Mod 根和包 ID>、<已建模 ThingDef 和部件/挂点>
以及 <目标 DLL、宿主引用和预期的持用/收纳/装填变化>。先判定是挂载声明、姿态或装填显示，
核对公开入口和已有注册。只给作者包出最小 XML/C# 差分、编译命令、旧调用方复跑
以及原生回退负控。保留游戏自身的装备许可、物件转移和战斗行为。
```

### 4. 第三方设置书页与预览

作者自有书页用公开 `BookView`。旧构造器最后一项是资源 manifest 字符串，带 provider 的重载在同一 manifest 参数后接收 `BookPreviewProvider`。官方 Ratkin 设置页只公开无参 `SettingsEntryRoute.TryOpen()`，自有书页的分类属于作者，旧配置继续优先读取。下例是供作者现有窗口或自有书页 factory 组合的可编译静态色块。它验证会话形状，实际 Pawn 渲染由作者自己的提供方实现。调用方传本书的章节、主题、文案、保存委托及实际资源 manifest，按现有窗口生命周期绘制并释放 `BookView`。

```csharp
using System;
using SettingsPresentation;

public sealed class SwatchPreview : IBookPreviewSession
{
    private bool active;
    private long selection;
    private readonly byte[] pixels =
        { 180,90,130,255, 180,90,130,255, 90,60,110,255, 90,60,110,255 };

    public bool Select(string sceneId, float value, long revision)
    {
        selection = revision;
        return active = sceneId == "overview";
    }

    public BookPreviewFrame TakeFrame(BookPreviewRequest request) =>
        active && request.Selection == selection
            ? new BookPreviewFrame(request, 1, 2, 2, pixels)
            : null;

    public void Hide() => active = false;
    public void Dispose() => Hide();

    public static BookView Open(SettingChapter[] chapters, Action save,
        BookTheme theme, BookWords words, string manifest) =>
        new BookView(chapters, save, theme, words, manifest,
            new BookPreviewProvider(new[] { "overview" }, () => new SwatchPreview(), "overview"));
}
```

`Select`／`TakeFrame`／`Hide` 由书页的游戏线程路径调用。Pending 可返回 `null`。返回的帧须回显完整请求，包括选择和 viewport；新帧在同一请求中使用递增序号。示例静态色块每个请求只需要一帧。返回紧密的自上而下 RGBA8，宽 2–1536、高 2–1024。移交后由宿主释放帧，作者可传释放回调管理自己的资源。不可变缓冲可复用；有并行产出时，旧请求和倒序帧留在作者的取消边界，自有资源在 Hide／Dispose 释放。预览加载和设置保存各走自身路径。

**可复制提示**

```text
为 <作者 Mod 根> 的自有设置窗口接一个 BookView 预览。输入是 <目标候选 DLL>、
<已有设置章节、语言及保存委托>、<作者可用的场景 ID 和资源>、<输出实际像素尺寸>。
复用已有窗口与预览 provider，给出正常帧、过期请求、关闭和重开对照。
交作者侧的最小类与调用片段、编译命令、当前接线证据与待做的实机呈现。
```

## 接着开发

### 5. 构建、模块边界和兼容检查

当前生产快照中，`Source/` 放共享运行源码，`Defs/`、`Patches/`、`Languages/` 与素材目录承载宿主接线和内容，`PolaroidRelease/PublicApi/` 放已有 ABI 检查及快照。导出仓库时用实际源码/构建清单定位资源根；仅持有发行 Mod 的作者可直接引用它的程序集。生产 `Build-C91AuthorABI.ps1` 是当前基线的构建回执入口，取决于原构建归档，独立 Mod 无需运行它。

**首发与共用前置。** Ratkin 与前置分为两包；现有作者程序集引用和接口不因拆包而改名。最终程序集路径以发行文件为准。种族登记不是现有公开 API。对分包候选复跑同一 ABI 检查及旧插件；保留程序集、签名、XML 类型名和可观察行为。

C# 作者工程以对应宿主的 `Assembly-CSharp.dll`、`UnityStubs.dll`、`IsoRim.dll` 和 Ratkin 3D 主程序集作引用，`Reference/HintPath` 指向本机可设置路径并用 `Private=false`。可从[武器姿态示例](../examples/WeaponPose/Source/WeaponPoseExample.csproj)开始，用匹配宿主构建。环境变量值由作者自己的安装提供。

```powershell
dotnet build .\WeaponPoseExample.csproj -c Release `
  "-p:GameDir=$env:RATKIN_GAME_DIR" "-p:IsoRimDir=$env:RATKIN_ISORIM_DIR" `
  "-p:RatkinAssemblyDir=$env:RATKIN_ASSEMBLY_DIR"
```

维护核心时，用现有 facade 保持依赖方向。族属与素材目录提供数据，本体和独立包共用正常登记入口，持用、槽位、几何和显示各维持其职责。设置和预览的宿主只消费会话接口，族属、具体模型或菜单 ID 留在提供方。遇到重复逻辑先固定调用者观察得到的行为，再共用实现。避免全局逐帧扫描、按模组名做硬编码、把变化中的内部类暴露给作者，或删除仍有旧调用者的字段。

继续兼容的变更保留程序集简单名、可调用签名与默认语义。`ed750e14` 的 ABI 校验冻结已核对的范围，并执行保留旧二进制。兼容检查从源码根运行，路径显式传入。宿主目录布局与该脚本中的依赖相对路径须对应；旧示例摘要来自原保留回执。只看成员时可用 `-AbiOnly`，签二进制兼容须用完整回放。

```powershell
pwsh -NoProfile -File .\PolaroidRelease\PublicApi\Test-PublicApi.ps1 `
  -CandidateDll $env:RATKIN_DLL -HostRoot $env:RATKIN_QA_HOST `
  -OldExample $env:RATKIN_OLD_AUTHOR_DLL -OldExampleSha $env:RATKIN_OLD_AUTHOR_SHA
```

开发新能力时先明确归属、输入数据和版本。完整第三方表情需要眼眉口组合、受限效果、触发/优先级与恢复，与正式表情派发共用生命周期。完整双手动作需要左右手时间曲线、道具/工作台握点、实际触发与中断收尾。现有离线夹具只能证明所测部分，公开作者入口待生产接线及适用验证。人物基础模型、发耳尾和内置武器模型按当前包自有目录读取；只读目录解析成功不能证明外部内容已安装到游戏。

**可复制提示**

```text
为 <目标提交与产物 SHA> 审查 <责任模块和允许修改的文件>。输入有 <现有作者示例和旧编译二进制>、
<旧配置或资产夹具>、<正常入口与已验回执>。列出保留的签名、默认值、资源所有权和旧行为。
从真实入口运行适用的正反例，只改确认有收益的重复实现。交可审 diff、产物身份、实际回放结果、
尚缺实机范围和回退方法。未开放的功能按缺口记录，不扩张承诺。
```

### 6. 实机验收与故障排查

用隔离测试档，从正常游戏入口测试已加载的候选与附属包。记录游戏版本、主 DLL、包 ID 与排序、实际 Iso 宿主、角色种族/年龄/体型、装备 ThingDef 和资源标识。机械检查、实际提交、玩家可见画面分别记录。已有历史证据可复用其适用范围。

| 现象 | 优先核对 | 能闭合的对照 |
| --- | --- | --- |
| 某衣物只有 2D／纸盒或无显示 | ThingDef、所有者根、大小写、模型头与材质数、实际体型、槽是否已注册、技能输入有无真实 Ready 网格 | 同件成功 3D 与缺资源/等待/有限几何拒绝分别取证。缺模型设置和默认开启的「拟合失败时隐藏」分别验证。关闭后若画原件，不能计作成功适配。 |
| 两件不共存或错层 | 原版许可、同一个实际互斥槽、数值层级、覆盖标签与加载顺序 | 同槽、分槽、恢复同槽；正在佩戴→走转停→脱/再穿。单独检查真实开口、下方角度和轮廓。 |
| 旧作者 DLL 能编译却启动失败 | 读取该旧二进制的 AssemblyRef 与候选程序集身份，再查依赖能否加载 | 用同一个旧件跑基线和候选，查看初始化与实际回调。 |
| 持用/收纳双绘，装填无效果 | 当前角色实际选用的模型、手持状态、挂点、子网格、重复注册、提供方权威 | 正常持用→收纳→落地；有模型的真实装填、中断、回到原姿势。 |
| 预览旧帧回闪，关窗后仍更新 | 是否回显正确的 selection/viewport，Hide 和 Dispose 是否触发，是否有迟到工作 | A→B→A，隐藏、关闭并重开，给不同视口并拒绝旧请求，确认帧归还和同次保存语义。 |

对正常衣物观察站立和可触发动作的正侧后及低角度，记录问题是否来自设计开口、可见穿出或相关资源缺项。装备及预览在最小独立包中验开启、停用、重开、回滚。停用含自定义 Def 的 Mod 可能出现原版缺 Mod 提示，应在私有副本验证，保留源档。为本次变更保留最小回执。遇到无现成测试环境就保留已证机械结果，列明缺失的原生场景。

## 安装仓库技能

将 `skills/ratkin-apparel-addon/` 完整复制到作者工程根的 `.agents/skills/`，包含其 references 目录。它是装备器具、服装与饰品的统一入口，能由成品模型和目标版实际槽位判断复用或新建。已有流程若调用装备专用旧入口，可同时安装该入口。从包含本指南和 `skills/` 目录的仓库根运行下例；如果目标是另一工程，把目标路径改成该工程的 `.agents/skills/`。目标已有同名技能时先对比版本，确认所用副本。

```powershell
New-Item -ItemType Directory -Force .agents\skills | Out-Null
Copy-Item -Recurse skills\ratkin-apparel-addon .agents\skills\
Copy-Item -Recurse skills\ratkin-equipment-addon .agents\skills\
```

用支持 `.agents/skills/` 的代理打开作者工程，调用 `$ratkin-apparel-addon`，提供已对齐参考体的成品模型和目标版本，允许代理读取已装或目标仓库的声明。无需先替它选槽。装备功能从同一个入口会读取随包参考；专用旧调用 `$ratkin-equipment-addon` 仍有效。其他客户端可使用各自支持的技能目录。

[装备器具、服装与饰品统一 Skill](../skills/ratkin-apparel-addon/SKILL.md) · [装备技能](../skills/ratkin-equipment-addon/SKILL.md)
