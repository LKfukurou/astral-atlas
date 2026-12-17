<div align="center">

<img src="images/hero-banner.png" alt="星図 · AstralAtlas" width="100%" />

# ✦ 星図 · AstralAtlas

**頭の中の世界を、星図に描こう · 世界観＆OC（創作キャラ）制作スタジオ**

[简体中文](../README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[![Build Check](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml/badge.svg)](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml)
[![Release](https://img.shields.io/badge/Release-Beta%200.1-f59e0b)](https://github.com/LKfukurou/astral-atlas/releases)
[![Code License](https://img.shields.io/badge/Code-MIT-6e8efb)](../LICENSE)
[![Assets License](https://img.shields.io/badge/Map%20Stamps-CC%20BY--NC%204.0-5eead4)](../ASSETS_LICENSE.md)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-1e293b)](#ダウンロードインストール)

</div>

---

**星図 · AstralAtlas** は、小説家・OC 創作者・TRPG シナリオ制作者のための Windows ネイティブデスクトップアプリ（`.NET 10` & `WPF`）です。**キャラクター設定シート、物理連動の人物相関図、世界観設定集、多暦法・IF ルート年表、中世羊皮紙風の手描き地図工房**をひとつに統合し、5 か国語の即時切り替えとサンプルワールドを備えています。

> **Beta 0.1 について**：初の公開ベータ版です。「手描き地図工房」には `Beta` プレビュー表記を付けており、画風やブラシ操作感を継続改善中です。

---

## ✨ 主な機能

| モジュール | 特徴 |
| :--- | :--- |
| **✦ ワールド概要** | 複数ワールドの独立管理、統計ダッシュボード、Markdown 設定集および `.atlas` パッケージの一括書き出し |
| **❖ キャラ設定・OCシート** | 3 タブ構成（基本プロフィール / 自由設定ノート＆典籍プレビュー / スキル・アイテム）、ファンタジー/現代テンプレート切替、種族・勢力リンク、画像ドラッグ＆トリミング、ベクター SVG・4x〜8x PNG 書き出し |
| **✧ 人物相関図** | 常時 60 FPS の物理エンジン連動、ホバーで関連人物をフォーカス＆無関係ノードを半透過、左ドラッグ牽引・右ドラッグで矢印リンク作成；勢力・家系ツリーも自由にドラッグ配置可能 |
| **◈ 世界観設定集** | 7 カテゴリ百科（勢力・種族・スキル・アイテム・地理・能力体系・文化）、カテゴリ別項目テンプレート、画像トリミング、関連キャラ逆引き |
| **⟡ 年表・クロニクル** | 自由ズーム＆パンの横型年表、イベントカードのドラッグ配置、任意イベントからの **IF ルート分岐**、**多国暦法マネージャー**による自動年号換算 |
| **🗺 手描き地図工房 *(Beta)*** | 中世羊皮紙風マップエンジン、76 種の内蔵手描きスタンプ、60 FPS スプレーブラシ、地形・水系自動生成、**制作／探索モード切替**、勢力領土、下位マップへのダブルクリック遷移、キャラ＆歴史ピン連動（書き出し時は UI 非表示） |
| **⚙ 設定・5 か国語対応** | 簡体字・繁体字・English・日本語・한국어 の即時切替、UI スケーリング（90%〜120%）、自動保存設定、データフォルダ分離＆スナップショット復元 |

---

## 🖼 スクリーンショット

| キャラクター設定・OC シート | 物理連動・人物相関図 |
| :---: | :---: |
| ![キャラ設定シート](images/preview-character.png) | ![人物相関図](images/preview-graph.png) |
| カスタム項目・立ち絵ドラッグトリミングに対応し、高解像度 PNG / SVG シートを一括書き出し。 | 60 FPS 物理エンジンで複雑な人間関係を星図のように可視化。ドラッグ配置や高画質書き出しに対応。 |

| IF ルート分岐・横型年表 | 世界観設定集＆クイック検索 |
| :---: | :---: |
| ![横型年表](images/preview-timeline.png) | ![世界観設定集](images/preview-lore.png) |
| 正史と並行する IF ルートを同一キャンバスに配置し、多国暦法や登場キャラと連動。 | 7 カテゴリで勢力・地理・用語を体系的に管理し、`Ctrl + K` で全データへ瞬時にジャンプ。 |

<p align="center">
  <strong>手描き羊皮紙マップ工房（Beta）</strong><br/>
  地形ブラシと 76 種の内蔵手描きスタンプで幻想大陸を描き、各地点を世界観設定集と双方向リンク。<br/><br/>
  <img src="images/preview-map.png" alt="手描き羊皮紙マップ工房（Beta）" width="88%" />
</p>

---

## 📥 ダウンロード・インストール

**[GitHub Releases](https://github.com/LKfukurou/astral-atlas/releases)** から **Beta 0.1** をダウンロードしてください（Windows 10/11 x64、**.NET ランタイム事前導入不要**）：

- **インストーラー版（推奨）**：`AstralAtlas_Beta0.1_Setup_win-x64.exe`（日本語/英語対応のアプリ本体＋中英切替ウィザード・管理者権限不要・安全なアンインストーラー付）
- **ポータブル版**：`AstralAtlas_Beta0.1_Portable_win-x64.zip`（展開後 `星图.exe` を起動）

> **Windows SmartScreen の警告について**：個人オープンソースのため商用コード署名証明書を使用しておらず、初回起動時に「Windows によって PC が保護されました」と表示される場合があります。**「詳細情報 → 実行」** から安全に起動できます。

---

## ⚖ ライセンスと創作物の権利

- **ユーザーの創作物**：本アプリで作成した設定・キャラクター・物語・地図・書き出し画像の著作権は **100% 制作者ご本人に帰属します**（商用利用を含む）。
- **ソースコード**：[MIT License](../LICENSE) — Copyright © 2026 **LKfukurou**
- **内蔵地図スタンプ 76 点**（`Assets/MapStamps/*.png`）：[CC BY-NC 4.0](../ASSETS_LICENSE.md)（アプリ内での地図作成・書き出しは自由、スタンプ素材単体の抽出・商用再配布は禁止）

---

## 🤝 フィードバック・貢献

- **不具合報告・機能要望・翻訳改善**：[GitHub Issues](https://github.com/LKfukurou/astral-atlas/issues)
- **作品紹介・Q&A**：[GitHub Discussions](https://github.com/LKfukurou/astral-atlas/discussions)
- **関連ドキュメント**：[コントリビュートガイド](../CONTRIBUTING.md) · [セキュリティとプライバシー](../SECURITY.md) · [行動規範](../CODE_OF_CONDUCT.md) · [変更履歴](../CHANGELOG.md)

<div align="center">

Created by **[LKfukurou](https://github.com/LKfukurou)** · 気に入っていただけたらぜひ ⭐ Star をお願いします！

</div>
