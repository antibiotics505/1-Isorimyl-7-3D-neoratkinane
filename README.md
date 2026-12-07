# 1-Isorimyl-7-(3D)-neoratkinane

***本 Mod 基于 IsoRim 开发，为 Ratkin（官方译名：拉特金）及其附属模组提供 3D 化支持。***

[English](#english) · [日本語](#日本語) · [한국어](#한국어) · [演示站](https://ratkin-3d-workshop-preview.antibiotics505.chatgpt.site) · [Stereoisomer 前置](https://github.com/antibiotics505/Stereoisomer)

![拉特金 3D：从 2D 到 3D 的实机展示](docs/media/00-opening-showcase.gif)

## 游戏里有什么

- **3D 角色与造型。** 为受支持的体型、五官、头发、耳朵、尾巴和头饰提供 3D 表现。可看到眨眼、果冻眼、表情气泡和日常动作。
- **叠穿与装备。** 支持的服装会贴合角色体型和内外层；装备可随动作在手持与背挂之间切换。没有专模的武器使用通用 3D 路径时，外观与专模不同。
- **实时拍立得。** 从主菜单或暂停菜单的「选项 → 模组设置」进入，边调整边看角色预览。

[更多实机 GIF](docs/showcase.md)

## 安装与反馈

面向 **RimWorld 1.7**。Stereoisomer 与 Ratkin 3D 分开安装，本体排在前置之后。另需 Harmony、IsoRim Waylith、IsoRim Project Z（经 Stereoisomer）、Biotech、Humanoid Alien Races、NewRatkinPlus、[NL] Facial Animation、Hyacinth’s Ratkin Facial Animation 和 [FNM] Ratkin Body Retextured。以同版 [Ratkin 依赖声明](https://github.com/antibiotics505/1-Isorimyl-7-3D-neoratkinane/blob/uat/About/About.xml) 与 [Stereoisomer 依赖声明](https://github.com/antibiotics505/Stereoisomer/blob/uat/About/About.xml) 为准。

这里是公开文档；[UAT 源码](https://github.com/antibiotics505/1-Isorimyl-7-3D-neoratkinane/tree/uat) 是验收快照，不是可直接安装的模组。并非所有附属内容都有对应 3D 资产。用于既有存档时请先备份存档与模组列表，在副本上测试。

有建议、Bug 或兼容性问题，可以通过 GitHub Issues 或 **stereoisomer505@gmail.com** 反馈。请注明游戏和两个模组的版本、加载顺序及最短复现步骤。工坊发布后也可在留言或讨论区反馈。

## 给 Modders

| 你要做什么 | 从这里开始 |
| --- | --- |
| 查现有功能与作者接口 | [功能与 API 一览（中英）](docs/feature-api-overview.md) |
| 接入衣物、挂载、动作或自有预览 | [Modder 开发指南](docs/modding-guide.md) |
| 了解双包边界与通用解算 | [架构设计](docs/design/architecture.md) |
| 让 LLM 根据成品模型判断、复用或新建槽位 | [装备器具／服装／饰品通用 Skill](skills/ratkin-apparel-addon/SKILL.md) |
| 让 LLM 配好挂载、握持和装填动作 | [装备器具 Skill](skills/ratkin-equipment-addon/SKILL.md) |
| 制作展示 GIF 和多语横幅 | [工坊素材制作 Skill](skills/ratkin-workshop-gif/SKILL.md) |

见[贡献与分支规则](CONTRIBUTING.md)。新增内容优先写在独立附属 Mod。工坊讨论区两篇说明的发布稿也保存在 [discussion/](discussion/)。

## English

Ratkin 3D brings supported Ratkin characters and add-ons to 3D in RimWorld 1.7. It adds character visuals and expressions, layered apparel fitting, held and stowed equipment, and a live Polaroid preview. Coverage varies by asset and add-on.

Install [Stereoisomer](https://github.com/antibiotics505/Stereoisomer) before Ratkin 3D. See the [candidate dependency list](https://github.com/antibiotics505/1-Isorimyl-7-3D-neoratkinane/blob/uat/About/About.xml) for the rest. The [UAT source snapshot](https://github.com/antibiotics505/1-Isorimyl-7-3D-neoratkinane/tree/uat) is not an installable release. Report issues with both mod versions, load order and steps to reproduce.

[Features and API](docs/feature-api-overview.md#english--features-and-api-overview) · [Modding guide](docs/modding-guide.md) · [Integration skill](skills/ratkin-apparel-addon/SKILL.md) · [Gameplay GIFs](docs/showcase.md)

## 日本語

Ratkin と対応アドオンのキャラクターを RimWorld 1.7 で 3D 化します。表情、重ね着へのフィット、装備の持ち替え、設定画面のライブプレビューに対応します。[Stereoisomer](https://github.com/antibiotics505/Stereoisomer) が必要です。[依存関係](https://github.com/antibiotics505/1-Isorimyl-7-3D-neoratkinane/blob/uat/About/About.xml) · [実機 GIF](docs/showcase.md) · [機能と API（中・英）](docs/feature-api-overview.md)

## 한국어

RimWorld 1.7에서 래트킨과 지원 애드온의 캐릭터를 3D로 표시합니다. 표정, 겹쳐 입는 의상의 맞춤 처리, 장비 전환, 설정 화면의 실시간 미리보기를 제공합니다. [Stereoisomer](https://github.com/antibiotics505/Stereoisomer)가 필요합니다. [필수 모드](https://github.com/antibiotics505/1-Isorimyl-7-3D-neoratkinane/blob/uat/About/About.xml) · [게임 플레이 GIF](docs/showcase.md) · [기능 및 API(중국어·영어)](docs/feature-api-overview.md)

## 路线图与致谢 / Roadmap and credits

计划扩展附属模组的 3D 覆盖，改进战斗动画与特效，并丰富坐下、起身和建筑交互的表现。美术风格灵感来自 [Laddor_Hen](https://space.bilibili.com/3493140981876877) 的作品。

制作过程中使用了生成式 AI 辅助。 Generative AI assisted with parts of development.
