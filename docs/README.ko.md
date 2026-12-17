<div align="center">

<img src="images/hero-banner.png" alt="성도 · AstralAtlas" width="100%" />

# ✦ 성도 · AstralAtlas

**머릿속 세계를 별자리 지도로 · 세계관 및 OC(자캐) 창작 스튜디오**

[简体中文](../README.md) · [繁體中文](README.zh-TW.md) · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[![Build Check](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml/badge.svg)](https://github.com/LKfukurou/astral-atlas/actions/workflows/build.yml)
[![Release](https://img.shields.io/badge/Release-Beta%200.1-f59e0b)](https://github.com/LKfukurou/astral-atlas/releases)
[![Code License](https://img.shields.io/badge/Code-MIT-6e8efb)](../LICENSE)
[![Assets License](https://img.shields.io/badge/Map%20Stamps-CC%20BY--NC%204.0-5eead4)](../ASSETS_LICENSE.md)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011%20x64-1e293b)](#다운로드-및-설치)

</div>

---

**성도 · AstralAtlas**는 웹소설 작가, 자캐(OC) 창작자, TRPG 마스터를 위한 Windows 네이티브 데스크톱 스튜디오(`.NET 10` & `WPF`)입니다. **캐릭터 시트, 물리 연동 인물 관계도, 세계관 설정집, 다국적 역법·IF 분기 연대기, 중세 양피지 손그림 지도 공방**을 하나로 통합했으며, 5개 국어 즉시 전환과 샘플 세계관을 기본 제공합니다.

> **Beta 0.1 안내**: 첫 공개 베타 버전입니다. 「손그림 지도 공방」은 `Beta` 프리뷰 배지가 표시되어 있으며 화풍과 브러시 기능을 계속 다듬고 있습니다.

---

## ✨ 주요 기능

| 모듈 | 핵심 기능 |
| :--- | :--- |
| **✦ 세계관 개요** | 다중 세계관 독립 관리, 통계 대시보드, Markdown 설정집 및 `.atlas` 아카이브 원클릭 내보내기 |
| **❖ 캐릭터 프로필 · OC 시트** | 3탭 구조(기본 프로필 / 자유 설정 문서 & 고서 미리보기 / 스킬·아이템), 판타지·현대 속성 템플릿 전환, 종족/세력 설정집 연동, 이미지 드래그 자르기, 벡터 SVG 및 4x–8x PNG 카드 내보내기 |
| **✧ 인물 관계도** | 상시 60 FPS 물리 역학 연동, 마우스 오버 시 관계 포커스 및 무관 인물 반투명화, 좌클릭 드래그·우클릭 선 긋기 연결, 자유 드래그 베지어 세력/가계 트리 지원 |
| **◈ 세계관 설정집** | 7대 카테고리 백과(세력, 종족, 스킬, 아이템, 지리, 능력 체계, 문화), 카테고리별 속성 템플릿, 이미지 드래그 자르기 및 관련 캐릭터 역추적 |
| **⟡ 연대기 타임라인** | 자유 확대·축소 및 팬 가로형 연대기, 사건 카드 드래그 배치, 임의 시점 **IF 평행 분기선**, **다국적 역법 관리자** 자동 연도 환산 |
| **🗺 손그림 지도 공방 *(Beta)*** | 중세 양피지 지도 엔진, 76종 내장 손그림 스탬프, 60 FPS 스프레이 브러시, 지형·수계 자동 생성, **제작/탐색 듀얼 모드**, 세력 영토, 하위 지도 더블클릭 진입 및 전 모듈 위치 점프 |
| **⚙ 설정 및 5개 국어** | 简体中文 / 繁體中文 / English / 日本語 / 한국어 즉시 전환, UI 배율(90%–120%), 자동 저장 지연, 기본 내보내기 형식, 독립 데이터 폴더 이전 및 스냅샷 복원 |

---

## 🖼 스크린샷

| 캐릭터 프로필 · OC 시트 | 물리 연동 인물 관계도 |
| :---: | :---: |
| ![캐릭터 시트](images/preview-character.png) | ![인물 관계도](images/preview-graph.png) |
| 커스텀 속성과 이미지 드래그 자르기를 지원하며, 고해상도 PNG / SVG 캐릭터 카드로 바로 내보낼 수 있습니다. | 60 FPS 물리 역학 별자리 그래프로 복잡한 인물 서사를 한눈에 정리하고 고화질 이미지로 저장합니다. |

| 다중 분기 IF 연대기 | 세계관 설정집 & 빠른 검색 |
| :---: | :---: |
| ![연대기 타임라인](images/preview-timeline.png) | ![세계관 설정집](images/preview-lore.png) |
| 정사와 평행 IF 분기선을 한 캔버스에 배치하고 다국적 역법과 등장인물·장소를 유기적으로 연결합니다. | 7대 카테고리로 세력·지리·설정을 정리하고 `Ctrl + K`로 언제든 원하는 항목으로 즉시 이동합니다. |

<p align="center">
  <strong>손그림 양피지 지도 공방 (Beta)</strong><br/>
  지형 브러시와 76종의 손그림 스탬프로 판타지 대륙을 그리고, 세계관 설정집과 양방향으로 연동하세요.<br/><br/>
  <img src="images/preview-map.png" alt="손그림 양피지 지도 공방 (Beta)" width="88%" />
</p>

---

## 📥 다운로드 및 설치

**[GitHub Releases](https://github.com/LKfukurou/astral-atlas/releases)**에서 **Beta 0.1**을 다운로드하세요 (Windows 10/11 x64, **.NET 별도 설치 불필요**):

- **설치 버전(권장)**: `AstralAtlas_Beta0.1_Setup_win-x64.exe` — 관리자 권한 불필요, 사용자 지정 경로, 바로가기, `.atlas` 연결 및 안전한 제거 프로그램 포함.
- **포터블 버전**: `AstralAtlas_Beta0.1_Portable_win-x64.zip` — 압축 해제 후 `星图.exe` 바로 실행.

> **Windows SmartScreen 안내**: 개인 오픈소스 프로젝트 특성상 유료 상용 코드 서명이 없어 최초 실행 시 *"Windows의 PC 보호"* 창이 뜰 수 있습니다. **추가 정보 → 실행**을 눌러 안전하게 실행할 수 있습니다.

---

## ⚖ 라이선스 및 창작자 권리

- **창작자 오리지널 작품**: 성도(AstralAtlas)로 작성·제작·내보내기한 모든 세계관, 캐릭터, 스토리, 지도의 저작권은 **100% 창작자 본인에게 귀속됩니다** (상업적 이용 포함).
- **소스 코드**: [MIT License](../LICENSE) — Copyright © 2026 **LKfukurou**
- **내장 지도 스탬프 76종**(`Assets/MapStamps/*.png`): [CC BY-NC 4.0](../ASSETS_LICENSE.md) (앱 내 지도 제작 및 내보내기 자유 허용, 원본 스탬프 팩 단독 추출·상업적 재판매 금지)

---

## 🤝 피드백 및 기여

- **버그 제보 / 기능 제안 / 번역 교정**: [GitHub Issues](https://github.com/LKfukurou/astral-atlas/issues)
- **작품 공유 및 커뮤니티**: [GitHub Discussions](https://github.com/LKfukurou/astral-atlas/discussions)
- **관련 문서**: [기여 가이드](../CONTRIBUTING.md) · [보안 및 개인정보](../SECURITY.md) · [행동 강령](../CODE_OF_CONDUCT.md) · [변경 로그](../CHANGELOG.md)

<div align="center">

Created by **[LKfukurou](https://github.com/LKfukurou)** · 창작에 도움이 되셨다면 ⭐ Star로 응원해 주세요!

</div>
