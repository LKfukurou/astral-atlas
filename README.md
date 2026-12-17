<div align="center">

<img src="docs/images/hero-banner.png" alt="星图 · AstralAtlas" width="100%" />

# ✦ 星图 · AstralAtlas

**把脑海里的世界，绘成星图 · 世界观与 OC 创作工坊**

[简体中文](README.md) · [繁體中文](docs/README.zh-TW.md) · [English](docs/README.en.md) · [日本語](docs/README.ja.md) · [한국어](docs/README.ko.md)

[![Build Check](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml/badge.svg)](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml)
[![Release](https://img.shields.io/badge/Release-Beta%200.1-f59e0b)](https://github.com/LKfukurou/astral-atlas/releases)
[![Code License](https://img.shields.io/badge/Code-MIT-6e8efb)](LICENSE)
[![Assets License](https://img.shields.io/badge/Map%20Stamps-CC%20BY--NC%204.0-5eead4)](ASSETS_LICENSE.md)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-1e293b)](#下载与安装)

[核心功能](#核心功能) · [实机预览](#实机预览) · [下载与安装](#下载与安装) · [快捷键与数据安全](#快捷键与数据安全) · [开源授权](#开源授权与版权归属) · [后续规划](#后续规划)

</div>

---

**星图 · AstralAtlas** 是一款面向小说作者、OC 创作者与 TRPG 跑团主持人的 Windows 原生桌面工坊（基于 `.NET 10` & `WPF`）。它将**角色档案、动态人物关系网、世界观设定集、多历法横向时间轴、手绘牛皮纸舆图工坊**打通为一体，内置 5 国语言即时切换与完整示例世界 **「星海遗典」**。

> **当前版本说明**：`Beta 0.1` 为首个公开测试发行版，其中「手绘舆图工坊」标有 `Beta` 预览标识，画风与笔刷仍在持续迭代中。欢迎通过 [Issues](https://github.com/LKfukurou/astral-atlas/issues) 或 [Discussions](https://github.com/LKfukurou/astral-atlas/discussions) 反馈建议！

---

## ✨ 核心功能

| 模块 | 核心体验 |
| :--- | :--- |
| **✦ 星图总览** | 多世界观独立管理、统计概览、角色星廊与一键导出 Markdown 设定集 / `.atlas` 归档包 |
| **❖ 角色档案与 OC 卡** | 三页签架构（基础档案 / 自由设定文档与典籍阅读预览 / 技能与道具卡）、奇幻与现代属性模板整组切换、种族/阵营联动设定集、图片拖拽上传裁剪、真矢量 SVG 与 4x–8x 超清 PNG 设定卡导出 |
| **✧ 人物关系图谱** | 常驻 60 FPS 力导向物理牵引星群、悬停聚焦关系并半隐藏无关人物、左键牵引 / 右键从角色球拉线直连单向关系；支持势力与家族自由拖拽贝塞尔层级树 |
| **◈ 世界观设定集** | 7 大分类百科（势力组织、种族生灵、技能秘术、器物道具、地理疆域、能力体系、文化民俗）、分类专属属性模板、配图拖拽裁剪与角色反向关联 |
| **⟡ 横向编年史时间轴** | 自由缩放平移画布、拖拽调整事件位置、任意历史节点分叉平行 **IF 分支线**；内置**多国历法管理器**自动换算整条时间轴并支持单事件覆写 |
| **🗺 手绘舆图工坊 *(Beta)*** | 中世纪牛皮纸手绘引擎、76 枚内嵌手绘印章、60 FPS 增量喷涂、地理水文逻辑生成；支持「创作 / 探索」双模式、势力疆域、多层级子地图双击下钻、角色头像与事件火漆印记飞跃定位（导出自动隐藏 UI 标记） |
| **⚙ 设置与 5 语种中心** | 简体中文 / 繁體中文 / English / 日本語 / 한국어 即时热切换、全局界面缩放（90%–120%）、自动保存延迟、默认导出格式、独立目录迁移与历史快照一键回滚 |

---

## 🖼 实机预览

> 以下界面均截取自软件内置示例世界 **「星海遗典 · 示例世界」**。

| 角色设定卡 · OC 档案 | 动态关系网 · 命运星轨 |
| :---: | :---: |
| ![角色设定卡](docs/images/preview-character.png) | ![动态关系网](docs/images/preview-graph.png) |
| 自由组合角色属性与背景故事，支持拖拽立绘裁切，一键导出高清 PNG / SVG 设定卡。 | 60 FPS 力导向星群梳理群像羁绊，自由拖拽布局并支持高清导图，复杂关系一目了然。 |

| 多分支时间轴 · 历史与 IF 线 | 世界观百科 · 设定沉淀与速查 |
| :---: | :---: |
| ![横向编年史与 IF 分支轴](docs/images/preview-timeline.png) | ![世界观设定集](docs/images/preview-lore.png) |
| 在同一画布上编排正史与平行分支，串联纪年历法、出场角色与世界命运转折。 | 按 7 大分类整理地理、势力与设定词条，随时按下 `Ctrl + K` 一秒速查直达。 |

<p align="center">
  <strong>古卷舆图工坊（Beta）</strong><br/>
  结合地形笔刷与 76 枚手绘风地图印章，在羊皮纸上亲手绘制幻想大陆，并与世界观词条双向联动。<br/><br/>
  <img src="docs/images/preview-map.png" alt="手绘牛皮纸舆图工坊（Beta）" width="88%" />
</p>

---

## 📥 下载与安装

前往 **[GitHub Releases](https://github.com/LKfukurou/astral-atlas/releases)** 下载最新 **Beta 0.1**（支持 Windows 10 / 11 x64，**免安装 .NET 运行库**）：

- **安装版（推荐）**：`AstralAtlas_Beta0.1_Setup_win-x64.exe` — 支持中/英双语向导、自定义路径、桌面快捷方式、`.atlas` 双击文件关联、免管理员权限安装与安全卸载。
- **绿色便携版**：`AstralAtlas_Beta0.1_Portable_win-x64.zip` — 解压后直接双击 `星图.exe` 运行。

> **Windows 首次运行蓝框提示说明**  
> 因独立开源软件未使用付费商业签名证书，Windows SmartScreen 首次启动可能弹出 *「Windows 已保护你的电脑」*。点击 **「更多信息 → 仍要运行」** 即可。本仓库全部源码公开可审计。

---

## ⌨ 快捷键与数据安全

- **工作台快捷键**：`Ctrl + K` 全局速查（搜角色/词条/事件/地图地点）· `Ctrl + S` 立即保存 · `Ctrl + 1~6` 快速切换 6 大模块 · `Ctrl + ,` 打开设置 · 拖拽图片至立绘/配图框直接触发裁剪 · 拖拽 `.atlas` 文件至窗口直接导入。
- **程序与数据彻底分离**：创作数据独立存放于 `%LocalAppData%\StarAtlas\Worlds`（可在设置中迁移目录），后续升级或重装新版绝不丢档；内置原子写入、损坏自愈与滚动历史快照回滚。
- **崩溃日志自动留存**：如遇未预期异常，日志会自动保存至 `%LocalAppData%\StarAtlas\logs\` 并引导反馈至 Issues。

---

## 🛠 从源码构建

需要 Windows 10/11 (x64) 与 [.NET 10 SDK](https://dotnet.microsoft.com/download)：

```powershell
# 调试运行主程序
dotnet run --project StarAtlas.csproj

# 编译 Release 版本
dotnet build StarAtlas.csproj -c Release
```

---

## ⚖ 开源授权与版权归属

| 范围 | 许可协议 / 归属说明 |
| :--- | :--- |
| **创作者原创作品** | 你使用星图创作的所有世界观、角色、文案、关系图、时间线、自绘舆图及导出文件，**版权 100% 归创作者本人所有**（含商用） |
| **应用与安装器源代码** | [MIT License](LICENSE) — Copyright © 2026 **LKfukurou** |
| **76 枚内嵌手绘地图印章**（`Assets/MapStamps/*.png`） | [CC BY-NC 4.0](ASSETS_LICENSE.md) — 允许在星图内自由绘制导出作品；禁止单独提取原始印章包转售 |
| **第三方组件声明** | 基于 Microsoft .NET 10 & WPF（MIT），零外部 NuGet 依赖，详见 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) |

---

## 🗺 后续规划（Roadmap）

- [ ] 持续打磨「手绘舆图工坊」笔刷手感、地形生成细节与更多可插拔地图风格包（如淡彩水彩、东方古风舆图、星域图）
- [ ] 扩充奇幻与科幻题材手绘印章库
- [ ] 持续听取社区反馈，精校 5 国语言翻译与创作工作流细节

---

## 🤝 参与贡献与社区

- **报告问题 / 建议 / 翻译纠错**：[GitHub Issues](https://github.com/LKfukurou/astral-atlas/issues)
- **作品展示与创作交流**：[GitHub Discussions](https://github.com/LKfukurou/astral-atlas/discussions)
- **相关文档**：[参与贡献指南](CONTRIBUTING.md) · [安全与隐私政策](SECURITY.md) · [社区行为准则](CODE_OF_CONDUCT.md) · [更新日志](CHANGELOG.md)

<div align="center">

由 **[LKfukurou](https://github.com/LKfukurou)** 创作与维护 · 如果星图对你的创作有帮助，欢迎点亮一颗 ⭐ Star！

</div>
