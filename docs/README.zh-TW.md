<div align="center">

<img src="images/hero-banner.png" alt="星圖 · AstralAtlas" width="100%" />

# ✦ 星圖 · AstralAtlas

**專為世界觀架構師與 OC 創作者打造的純本機離線開源創作工坊**

[简体中文](../README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[![Build Check](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml/badge.svg)](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml)
[![Release](https://img.shields.io/badge/Release-Beta%200.1-f59e0b)](https://github.com/LKfukurou/astral-atlas/releases)
[![Code License](https://img.shields.io/badge/Code-MIT-6e8efb)](../LICENSE)
[![Assets License](https://img.shields.io/badge/Map%20Stamps-CC%20BY--NC%204.0-5eead4)](../ASSETS_LICENSE.md)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-1e293b)](#下載與安裝)

</div>

---

**星圖 · AstralAtlas** 是一款面向小說作者、OC 創作者與 TRPG 主持人的 Windows 原生桌面創作工坊（基於 `.NET 10` & `WPF`，零第三方 NuGet 相依套件）。它將**角色檔案、動態人物關係圖譜、世界觀設定集、多曆法橫向時間軸、手繪牛皮紙輿圖工坊**串聯為一體，純本機離線運作、零帳號零遙測，內建 5 國語言即時熱切換與完整範例世界 **「星海遺典」**。

> **版本說明**：`Beta 0.1` 為首個公開測試發行版，其中「手繪輿圖工坊」標註為 `Beta` 預覽功能，畫風與筆刷仍在持續打磨中。

---

## ✨ 核心功能

| 模組 | 核心特色 |
| :--- | :--- |
| **✦ 星圖總覽** | 多世界觀獨立管理、統計儀表板、角色星廊與一鍵匯出 Markdown 設定集 / `.atlas` 封存包 |
| **❖ 角色檔案與 OC 卡** | 三分頁架構（基礎檔案 / 自由設定文件與典籍預覽 / 技能與道具卡）、奇幻與現代屬性範本整組切換、種族/勢力連動設定集、圖片拖曳裁切、真向量 SVG 與 4x–8x 超清 PNG 匯出 |
| **✧ 人物關係圖譜** | 常駐 60 FPS 力導向物理牽引星群、游標懸停聚焦關係並半隱藏無關人物、左鍵拖曳牽引 / 右鍵拉線直連單向關係；支援勢力與家族自由拖曳貝茲曲線層級樹 |
| **◈ 世界觀設定集** | 7 大分類百科（勢力組織、種族生靈、技能秘術、器物道具、地理疆域、能力體系、文化民俗）、分類專屬屬性範本與角色反向關聯 |
| **⟡ 橫向編年史時間軸** | 自由縮放平移畫布、拖曳事件卡排版、任意歷史節點分岔平行 **IF 分支線**；內建**多國曆法管理器**自動換算整條時間軸並支援單事件覆寫 |
| **🗺 手繪輿圖工坊 *(Beta)*** | 中世紀牛皮紙手繪引擎、76 枚內嵌手繪印章、60 FPS 增量噴塗、地理水文邏輯生成；支援「創作 / 探索」雙模式、勢力疆域、多層級子地圖雙擊下鑽與跨模組飛躍定位 |
| **⚙ 設定與 5 語種中心** | 簡中 / 繁中 / English / 日本語 / 한국어 即時切換、全域介面縮放（90%–120%）、自動儲存延遲、預設匯出倍率、獨立目錄遷移與歷史快照一鍵還原 |

---

## 📥 下載與安裝

前往 **[GitHub Releases](https://github.com/LKfukurou/astral-atlas/releases)** 下載最新 **Beta 0.1**（Windows 10 / 11 x64，**免安裝 .NET 執行環境**）：

- **安裝版（推薦）**：`AstralAtlas_Beta0.1_Setup_win-x64.exe` — 中/英雙語安裝精靈、自訂路徑、捷徑、`.atlas` 檔案關聯與安全解除安裝（無需系統管理員權限）。
- **綠色可攜版**：`AstralAtlas_Beta0.1_Portable_win-x64.zip` — 解壓縮後直接雙擊 `星图.exe` 執行。

> **Windows 首次執行提示**：由於獨立開源專案未使用付費商業數位簽章，Windows SmartScreen 首次開啟可能顯示「Windows 已保護您的電腦」，點擊 **「其他資訊 → 仍要執行」** 即可。

---

## ⚖ 開源授權與版權歸屬

- **創作者原創作品**：您使用星圖創作的所有設定、角色、故事、輿圖與匯出成品，**版權 100% 歸創作者本人所有**（含商業用途）。
- **原始碼**：[MIT License](../LICENSE) — Copyright © 2026 **LKfukurou**。
- **76 枚內嵌手繪印章**（`Assets/MapStamps/*.png`）：[CC BY-NC 4.0](../ASSETS_LICENSE.md)（允許於星圖內自由繪製匯出作品，禁止單獨提取原始印章包轉售）。

---

## 🤝 回饋與參與貢獻

- **Bug 回報 / 功能建議 / 翻譯校對**：[GitHub Issues](https://github.com/LKfukurou/astral-atlas/issues)
- **創作者交流與作品展示**：[GitHub Discussions](https://github.com/LKfukurou/astral-atlas/discussions)
- **相關文件**：[參與貢獻](../CONTRIBUTING.md) · [安全與隱私政策](../SECURITY.md) · [行為準則](../CODE_OF_CONDUCT.md) · [更新日誌](../CHANGELOG.md)

<div align="center">

由 **[LKfukurou](https://github.com/LKfukurou)** 製作與維護 · 歡迎點亮 ⭐ Star 支持專案！

</div>
