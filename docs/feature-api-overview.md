# Ratkin 3D 功能与 API 一览

适用目标为 RimWorld 1.7。安装时以工坊项目及 `About/About.xml` 列出的依赖为准。

## 玩家功能

- **3D 鼠族外观。** 为支持的 NewRatkinPlus 角色绘制 3D 身体、脸、眼睛、发型、耳朵、尾巴和对应头饰。造型与部件支持按实际资产而异。
- **表情与互动。** 支持眼睛与眨眼、果冻眼、社交和非社交反应、头顶动态表情。果冻眼默认开启，强度可调。替换原版闲聊标记是独立选项，默认关闭；适用时保留第三方对白正文。
- **服装与头饰。** 支持已配套的体型与姿态网格、叠穿和装备显示规则。已声明的普通衣物可进入现有自动 3D 适配。解算失败件默认隐藏，关闭该选项后可显示可用的原模型。显示选择不改变实际穿戴和属性。
- **手部与武器。** 包含现有日常手部动作、握持、已建模武器的持握与收放、挂载和适用的战斗效果。支持的库存武器可参与挂载布局，交接沿用现有动作阶段。3D 武器模型默认开启。宿主缺少相关能力时保留原生绘制。
- **游戏内设置与拍立得。** 主菜单及暂停菜单都可经「选项 → 模组设置 → Ratkin 3D」打开。设置页提供预览与相应控制，已保存的显式选择优先。

## 公开 Modder API

- **数据附属包。** 可按 Def 注册服装或头饰的 3D 资产、体型/姿态覆盖及显示规则；数据示例无需 DLL。后加载包按同 Def 整条替换显示规则。
- **占用槽与服装层级。** 槽可声明互斥和小数层级。层级从内到外，多槽取最高已声明值，无声明沿用原版层级。装备类型选择适配规则，实际占用决定槽冲突。 这一条覆盖现有 Ratkin 作者入口。前置通用槽位扩展及规则替换待迁移验证。
- **手持衣物和握点。** `HeldApparelAnimations` 提供手持姿态与左右握点覆盖。`EquipmentHands` 的既有握点解析合同用于接入已定义的装备接触。
- **已建模武器。** `WeaponAnimations59` 提供姿态回调，`WeaponReloadAnimations59` 提供装填状态与回退。接口基于已有武器定义和模型。
- **武器挂载。** 通过 `EquipmentMountSlots59` 注册或查询挂载槽与布局规则，使用 XML 扩展指定收纳位置，并可查询武器实际解析到的挂载槽。
- **设置与自有预览。** `SettingsEntryRoute.TryOpen()` 打开本体设置。`BookView` 与 `BookPreviewProvider` 可供附属 Mod 在自己的界面使用，包含书页样式、章节与控件、设置草稿及预览帧会话。官方设置目录无外部注册入口。

**现有验证范围。** 已测试的候选通过程序集契约检查，并在 RimWorld 1.7 中验证了原旧版武器插件不重编即可注册和执行持握回调，以及第三方书页绘制和释放预览帧。各附属 Mod 仍需自行验证自己的挂载、姿态与显示。完整服装泛化仍在验收。

**程序集兼容。** 双包 UAT 仍保留 `RatkinFacePlaybackTest` 1.0.0.0 和已有兼容接口；内部种族注册不是公开作者入口。请按目标版本测试自己的附属包。

**后续作者接口。** 第三方完整表情、触发与恢复，以及完整双手动作、道具和中断收尾尚未交付。继续为气泡、眼睛与眨眼、发耳尾、体型及交互核证扩展边界。玩家可用的功能与作者可注册的扩展分别见上。

想制作附属 Mod，可阅读[二次开发指南](modding-guide.md)。

---

## English · Features and API overview

Targets RimWorld 1.7. See the Workshop item and `About/About.xml` for installation dependencies.

### For players

- **3D Ratkin.** Supported NewRatkinPlus characters have 3D bodies, faces, eyes, hair, ears, tails, and compatible headwear. Coverage varies by asset.
- **Expressions and interactions.** Includes eye effects, blinking, jelly eyes, social and non-social reactions, and animated overhead expressions. Jelly eyes are on by default with adjustable intensity. Replacing the native idle-chat marker is a separate, off-by-default option that preserves supported third-party dialogue text.
- **Clothing and headwear.** Supports authored meshes for covered body types and poses, layered outfits, and display rules. Declared ordinary garments can use the existing automatic 3D fitting path. Failed fits are hidden by default. With that option off, the original model can render when available. This changes visuals only.
- **Hands and weapons.** Includes existing everyday hand actions and grips, draw and stow poses for modeled weapons, mounts, and applicable combat effects. Supported inventory weapons can participate in the mount layout and hand off at the existing animation stages. 3D weapon models are on by default. Native drawing remains available when the host lacks the required capability.
- **Settings and Polaroid previews.** Open Options → Mod Settings → Ratkin 3D from the main or pause menu. The settings page provides previews and controls. Explicit saved choices are respected.

### Public modding API

- **Data add-ons.** Register 3D apparel or headwear assets, body and pose overrides, and display rules by Def. The data example needs no DLL. Later packages replace a display rule for the same Def as a whole.
- **Occupancy slots and apparel layers.** Slots can declare exclusivity and fractional layers. Fitting proceeds inside out, taking the highest declared layer across the occupied slots and falling back to the native order when none is declared. Type chooses the fit rule, and actual occupancy determines conflicts. This covers the existing Ratkin author entry point. Shared slot-type extensions and rule replacement are pending migration validation.
- **Held apparel and grips.** `HeldApparelAnimations` provides held-pose and left/right grip overrides. The existing `EquipmentHands` grip resolver contract supports defined equipment contacts.
- **Modeled weapons.** `WeaponAnimations59` provides pose callbacks. `WeaponReloadAnimations59` provides reload state and fallback. Both work with existing weapon definitions and models.
- **Weapon mounts.** `EquipmentMountSlots59` exposes mounting slots and layout rules. An XML extension lets a weapon choose a stowed mount, and authors can query which slot resolved.
- **Settings and custom previews.** `SettingsEntryRoute.TryOpen()` opens the mod’s settings. Use `BookView` and `BookPreviewProvider` on an add-on’s own page, with book themes, chapters and controls, settings drafts, and preview frame sessions. The official settings directory has no add-on registration point.

**Verification.** A tested candidate passed the assembly contract checks. In RimWorld 1.7, the original weapon add-on binary registered and ran its held-pose callback without recompilation, and a third-party book page drew and released preview frames. Test your own mounting, poses, and rendering separately. Generalized apparel fitting is still under acceptance.

**Assembly compatibility.** The split UAT build retains `RatkinFacePlaybackTest` 1.0.0.0 and its existing compatibility surface. Internal species registration is not an author API. Test your add-on against the target version.

**Planned author APIs.** Third-party full expressions, including triggers and recovery, and complete two-hand actions, including props and interruption cleanup, are not available yet. Extensibility for bubbles, eyes and blinking, hair, ears, tails, body types, and interactions remains under evaluation.

To build an add-on, see the [Modding guide](modding-guide.md).
