# ✦ 星图 · AstralAtlas

> **本地离线、全链路联动的开源世界观与 OC 创作工坊**  
> *An offline-first, open-source worldbuilding & original character (OC) desktop studio for Windows.*

**Author / 作者**: [LKfukurou](https://github.com/LKfukurou)  
**Repository / 仓库**: [LKfukurou/astral-atlas](https://github.com/LKfukurou/astral-atlas)  
**Tech Stack / 技术栈**: C# · .NET 10 · Native WPF (Zero external NuGet dependencies)  
**Languages / 多语言**: 简体中文 · 繁體中文 · English · 日本語 · 한국어  
**License / 开源协议**: Source Code under **MIT License** · Embedded Map Stamps under **CC BY-NC 4.0**

---

## ✨ Core Features / 核心功能

1. **✦ 星图总览 (Atlas Overview)**
   - 多世界观独立管理，一键导出完整 Markdown 设定集或 `.atlas` 专属世界档案包。
   - 内置全功能联动旗舰示例世界 **「星海遗典」**，开箱即用。
2. **❖ 角色档案与 OC 设定卡 (Characters & OC Sheets)**
   - 三标签页结构：**基础档案**（奇幻/现代属性模板整组切换）、**自由设定文档**（多章节 + 典籍阅读预览）、**技能与道具卡**。
   - 内置交互式多比例图片裁剪窗（3:4 / 1:1 / 4:3 / 16:9）；种族与国家阵营双向联动设定集词条。
   - 一键导出 **真矢量 SVG** 或 **4x / 6x / 8x 超清分块无损 PNG** 角色设定卡。
3. **✧ 动态人物关系图谱 & 层级树 (Relationship Graph & Hierarchy Tree)**
   - 常驻 60 FPS 力导向物理牵引引擎 + 悬停聚光灯聚焦（无关人物柔和半隐藏）。
   - 左键拖拽牵引星群，右键按住人物球拉线直连创建单向/双向关系；支持势力与家族自由拖拽贝塞尔层级树。
4. **◈ 世界观设定集 (Worldbuilding Codex)**
   - 7 大分类百科（势力组织、种族生灵、技能秘术、器物道具、地理疆域、能力体系、文化民俗），内置分类专属属性模板与双向维基跳转。
5. **⟡ 横向编年史时间轴 (Chronicle Timeline)**
   - 自由缩放平移画布、拖拽事件卡片排版、任意历史节点分叉平行 **IF 分支线**。
   - 内置**多国历法管理器**：自动偏移换算整条时间轴，支持单事件自定义历法覆写。
6. **🗺 手绘舆图工坊 & 全生态联动 (Cartography Studio)**
   - 中世纪牛皮纸手绘引擎：程序化板块山脊、谷地水系与三角洲、A* 绕山商道、三档生态丰度、76 枚内嵌手绘印章与 60 FPS 增量喷涂笔刷。
   - **「🎨 创作 / 🧭 探索」双模式**：古卷风势力疆域、多层级子地图双击下钻、角色故乡/常驻地星框头像、历史事件火漆印记与跨模块飞跃定位；导出时自动隐藏所有 UI 标记。
7. **⚙ 设置中心、5 国语言与数据安全 (Settings, i18n & Data Vault)**
   - 即时热切换 **简体中文 / 繁體中文 / English / 日本語 / 한국어** 与全局界面缩放。
   - 程序与数据彻底分离（默认 `%LocalAppData%\StarAtlas\Worlds`），原子写入 + 损坏自愈 + 滚动历史快照回滚 + 自定义 `.atlas` 档案包一键备份与导入。

---

## 🛡 Creator Rights & Privacy / 创作者版权与隐私承诺

- **100% 创作归属权**：您使用「星图 · AstralAtlas」创作的所有世界观、角色、故事、地图与导出作品，其版权 100% 归您本人所有。
- **100% 纯本地离线**：零账号、零云端上传、零遥测统计，您的灵感与设定始终安全保存在您的本地设备中。

---

## 📥 Download & Install / 下载与安装

Go to **[Releases](https://github.com/LKfukurou/astral-atlas/releases)** to download the latest **Beta 0.1** build (Windows 10 / 11 x64, **no .NET installation required**):

- **Installer (Recommended / 推荐安装版)**: `AstralAtlas_Beta0.1_Setup_win-x64.exe` — Guided setup with custom path, shortcuts, `.atlas` association & safe uninstaller (no admin required).
- **Portable (绿色便携版)**: `AstralAtlas_Beta0.1_Portable_win-x64.zip` — Extract and run `星图.exe` directly.

> **Windows SmartScreen Notice / 首次运行蓝框提示说明**  
> Because this is an independent open-source project without a paid commercial code-signing certificate, Windows SmartScreen may show *"Windows protected your PC / Windows 已保护你的电脑"* on first launch. Click **More info (更多信息) → Run anyway (仍要运行)** to proceed safely. All source code is publicly auditable in this repository.

> **Bug Reports / 测试反馈与崩溃日志**  
> If you encounter an unexpected error, AstralAtlas automatically saves a crash report to `%LocalAppData%\StarAtlas\logs\` and prompts you to submit it via [GitHub Issues](https://github.com/LKfukurou/astral-atlas/issues).

---

## 🛠 Build from Source / 从源码构建

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Run & Publish
```powershell
# Run in Debug mode
dotnet run --project StarAtlas.csproj

# Publish Release build
dotnet publish StarAtlas.csproj -c Release -o Release
```

---

## ⚖ License / 许可协议

- **Source Code**: Licensed under the [MIT License](LICENSE) — Copyright © 2026 **LKfukurou**.
- **Embedded Map Stamp Art (`Assets/MapStamps/*.png`)**: Licensed under [CC BY-NC 4.0](ASSETS_LICENSE.md).
- **Third-Party Notices**: See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
