<div align="center">

<img src="images/hero-banner.png" alt="AstralAtlas" width="100%" />

# ✦ AstralAtlas (星图)

**Map the worlds in your mind · A Worldbuilding & Original Character (OC) Studio for Windows**

[简体中文](../README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[![Build Check](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml/badge.svg)](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml)
[![Release](https://img.shields.io/badge/Release-Beta%200.1-f59e0b)](https://github.com/LKfukurou/astral-atlas/releases)
[![Code License](https://img.shields.io/badge/Code-MIT-6e8efb)](../LICENSE)
[![Assets License](https://img.shields.io/badge/Map%20Stamps-CC%20BY--NC%204.0-5eead4)](../ASSETS_LICENSE.md)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-1e293b)](#download--install)

</div>

---

**AstralAtlas** is a native Windows desktop studio built with `.NET 10` and `WPF` for novelists, OC creators, and tabletop RPG worldbuilders. It unifies **OC Character Sheets, a live physics Relationship Graph, Worldbuilding Codex, Multi-Calendar Branching Timeline, and a Hand-Drawn Parchment Cartography Studio**, with instant 5-language switching and a built-in sample world.

> **Beta 0.1 Notice**: This is the first public beta release. **Cartography Studio** carries a `Beta` preview badge while brushes, procedural generation, and art styles continue evolving. Feedback is warmly welcome via [Issues](https://github.com/LKfukurou/astral-atlas/issues) and [Discussions](https://github.com/LKfukurou/astral-atlas/discussions)!

---

## ✨ Core Modules

| Module | Highlights |
| :--- | :--- |
| **✦ Atlas Overview** | Multi-world management, stats dashboard, character gallery, and one-click Markdown / `.atlas` export |
| **❖ Characters & OC Sheets** | 3-tab dossier (Profile / Freeform Document with Grimoire Preview / Skills & Items), Fantasy & Modern attribute templates, race/faction codex links, drag-and-drop image cropper, true vector SVG & 4x–8x PNG card export |
| **✧ Relationship Graph** | Always-on 60 FPS force-directed constellation physics, hover spotlight dimming, left-drag physics pulling, right-drag quick directional linking, plus a freely draggable Bézier Faction/Family Hierarchy Tree |
| **◈ Worldbuilding Codex** | 7 categories (Factions, Races, Skills, Items, Geography, Power Systems, Culture), category attribute templates, drag-and-drop illustrations, and reverse character lookups |
| **⟡ Chronicle Timeline** | Pan & zoom horizontal timeline, draggable event cards, parallel **IF Branches** forked from any event, and a **Multi-Nation Calendar Manager** with automatic era conversion & per-event overrides |
| **🗺 Cartography Studio *(Beta)*** | Medieval parchment map engine, 76 embedded hand-drawn stamps, 60 FPS spray brushes, hydrological continent generator, **Edit / Explore dual modes**, faction territories, drill-down child maps, character avatars & wax-seal event pins (clean UI-free exports) |
| **⚙ Settings & 5 Languages** | Instant hot-switching across **简体中文 / 繁體中文 / English / 日本語 / 한국어**, UI scaling (90%–120%), auto-save interval, default export format, independent data directory migration, and snapshot rollback |

---

## 🖼 Screenshots

| OC Character Sheets | Live Physics Relationship Graph |
| :---: | :---: |
| ![Character Sheet](images/preview-character.png) | ![Relationship Graph](images/preview-graph.png) |
| Build rich OC profiles with custom attributes, drag-and-drop portrait cropping, and high-res PNG / SVG card export. | Explore character bonds in a 60 FPS force-directed constellation with spotlight focus and crisp map export. |

| Branching IF Timeline | Worldbuilding Codex & Quick Search |
| :---: | :---: |
| ![Branching Timeline](images/preview-timeline.png) | ![Worldbuilding Codex](images/preview-lore.png) |
| Map canon history alongside parallel IF branches with multi-nation calendars and character/location links. | Organize factions, races, lore, and geography across 7 categories — jump anywhere instantly via `Ctrl + K`. |

<p align="center">
  <strong>Hand-Drawn Parchment Cartography Studio (Beta)</strong><br/>
  Paint fantasy continents with terrain brushes and 76 hand-drawn stamps, linked directly to your worldbuilding codex.<br/><br/>
  <img src="images/preview-map.png" alt="Cartography Studio (Beta)" width="88%" />
</p>

---

## 📥 Download & Install

Head to **[GitHub Releases](https://github.com/LKfukurou/astral-atlas/releases)** for **Beta 0.1** (Windows 10/11 x64, **self-contained — no .NET runtime needed**):

- **Installer (Recommended)**: `AstralAtlas_Beta0.1_Setup_win-x64.exe` — EN/CN setup wizard, custom directory, shortcuts, `.atlas` double-click association, no admin required, and safe uninstaller.
- **Portable Edition**: `AstralAtlas_Beta0.1_Portable_win-x64.zip` — Extract and launch `星图.exe` directly.

> **Windows SmartScreen Notice**: Because this open-source project does not use a paid commercial code-signing certificate, Windows may display *"Windows protected your PC"* on first launch. Click **More info → Run anyway** to continue safely.

---

## ⌨ Shortcuts & Local Data Safety

- **Shortcuts**: `Ctrl + K` Global Quick Search · `Ctrl + S` Save Now · `Ctrl + 1–6` Switch Modules · `Ctrl + ,` Settings · Drag images directly onto portrait/codex frames to crop · Drop `.atlas` files onto the window to import.
- **Independent Data Storage**: Worlds are stored in `%LocalAppData%\StarAtlas\Worlds` (customizable in Settings), completely separated from program binaries so future updates never lose your work. Includes atomic writes, self-healing backups, rolling snapshots, and automatic crash logs in `%LocalAppData%\StarAtlas\logs\`.

---

## ⚖ Licensing & Creator Rights

| Scope | License / Ownership |
| :--- | :--- |
| **Your Original Creations** | Everything you write, compose, or export in AstralAtlas belongs **100% to you** (including commercial use) |
| **Application & Installer Code** | [MIT License](../LICENSE) — Copyright © 2026 **LKfukurou** |
| **76 Embedded Map Stamps** (`Assets/MapStamps/*.png`) | [CC BY-NC 4.0](../ASSETS_LICENSE.md) — Free to compose & export maps inside AstralAtlas; standalone commercial resale of raw stamp PNGs is prohibited |
| **Third-Party Notices** | Built natively on .NET 10 & WPF (MIT), zero external NuGet packages — see [THIRD_PARTY_NOTICES.md](../THIRD_PARTY_NOTICES.md) |

---

## 🤝 Contributing & Community

- **Bug Reports, Ideas & Translation Fixes**: [GitHub Issues](https://github.com/LKfukurou/astral-atlas/issues)
- **Showcase Worlds & Q&A**: [GitHub Discussions](https://github.com/LKfukurou/astral-atlas/discussions)
- **Docs**: [Contributing Guide](../CONTRIBUTING.md) · [Security & Privacy](../SECURITY.md) · [Code of Conduct](../CODE_OF_CONDUCT.md) · [Changelog](../CHANGELOG.md)

<div align="center">

Created by **[LKfukurou](https://github.com/LKfukurou)** · If AstralAtlas helps your worldbuilding, please consider giving it a ⭐ Star!

</div>
