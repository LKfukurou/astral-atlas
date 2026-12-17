# 安全与隐私政策 / Security & Privacy Policy

## 🛡 数据去哪里 / Where Your Data Lives

**星图 · AstralAtlas** 是一款 **100% 纯本地离线运行** 的桌面创作工具：
- **零账号、零云端、零遥测**：本软件不包含登录系统、不内置任何统计或遥测代码，也不会在后台联网上传您的任何世界观、角色、图片或使用习惯。
- **独立用户目录保护**：您的全部创作数据默认保存在本机 `%LocalAppData%\StarAtlas\Worlds`（可在设置页自定义目录），与程序目录分离，更新或卸载程序时不会丢失数据。
- **`.atlas` 导入安全校验**：解析 `.atlas` 档案包时强制执行路径穿越防护（Zip Slip 防护），防止恶意压缩包向目标目录外写入文件。
- **唯一外部网络动作**：仅在您**主动点击**设置页或安装器中的 GitHub 链接时，调用系统默认浏览器打开对应页面。

**AstralAtlas** is a **100% offline-first** local desktop application:
- No accounts, no cloud sync, no analytics, and no telemetry. Your worlds, OC sheets, portraits, and maps never leave your computer.
- All data is stored locally in `%LocalAppData%\StarAtlas\Worlds` (or your custom folder), separated from program binaries.
- `.atlas` archive imports enforce strict Zip Slip path validation.
- External network navigation only happens when you explicitly click a GitHub link.

---

## 🔒 报告安全漏洞 / Reporting a Vulnerability

如果您发现与 `.atlas` 档案解析、本地文件读写或安装程序相关的安全隐患，请**不要**直接在公开 Issue 中贴出利用细节，请通过 GitHub 的私密漏洞报告渠道联系维护者（**LKfukurou**）：

- 前往本仓库顶部 **`Security → Advisories → Report a vulnerability`** 提交私密报告。

If you discover a security vulnerability (such as archive extraction or file-handling issues), please **do not** disclose it in a public issue. Use GitHub's private vulnerability reporting via **`Security → Advisories → Report a vulnerability`**.
