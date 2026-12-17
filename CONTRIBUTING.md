# 参与贡献 / Contributing to AstralAtlas

感谢你愿意帮助 **星图 · AstralAtlas** 变得更好！无论你是 OC 创作者、多语言爱好者还是开发者，都非常欢迎参与贡献。  
Thank you for helping improve **AstralAtlas**! Contributions from creators, translators, and developers are all warmly welcome.

---

## 🌐 1. 5 国语言翻译纠错（最受欢迎的贡献！）/ Translation Improvements

软件目前内置 **简体中文、繁體中文、English、日本語、한국어** 5 语种界面，所有词条集中存放在：
- `Services/LocalizationData.ZhTw.cs`（繁體中文）
- `Services/LocalizationData.EnUs.cs`（English）
- `Services/LocalizationData.JaJp.cs`（日本語）
- `Services/LocalizationData.KoKr.cs`（한국어）

发现用词不够地道、术语不统一或排版截断时：
- **不会写代码**：直接提交 [🌐 翻译纠错 Issue](https://github.com/LKfukurou/astral-atlas/issues/new?template=translation_fix.yml)，写明语种、原译文与建议译文即可。
- **提交 PR**：直接编辑对应词典文件，保持 `{0}`、`{1}` 占位符与 `\n` 数量一致。

---

## 🐛 2. 测试反馈与功能建议 / Bug Reports & Ideas

- **提交 Bug**：使用 [🐛 Bug 反馈模板](https://github.com/LKfukurou/astral-atlas/issues/new?template=bug_report.yml)；如果遇到崩溃，可在 `%LocalAppData%\StarAtlas\logs\` 找到自动生成的 `crash_*.log` 一并附上。
- **功能建议 / 作品交流**：欢迎在 [Issues](https://github.com/LKfukurou/astral-atlas/issues) 或 [Discussions](https://github.com/LKfukurou/astral-atlas/discussions) 中分享想法、晒出你用星图绘制的舆图与世界观！

---

## 💻 3. 本地开发环境与代码规范 / Local Development

### 环境要求 / Prerequisites
- Windows 10 / 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### 运行与构建 / Run & Build
```powershell
# 运行主程序 / Run main app
dotnet run --project StarAtlas.csproj

# Release 编译校验（需保证 0 警告 0 错误）/ Verify Release build
dotnet build StarAtlas.csproj -c Release
dotnet build Installer/StarAtlasInstaller.csproj -c Release
```

### 核心约定 / Guidelines
- **坚持纯离线、零外部 NuGet 依赖**：保持原生 .NET 10 + WPF 轻量架构，不引入联网遥测或账号系统。
- **不破坏老存档兼容性**：新增字段请提供合理默认值并保持 `WorldProject` 向前/向后兼容。
- **素材许可合规**：请勿向仓库提交无授权的第三方字体、图标或商业贴图；代码贡献默认按 **MIT License** 授权。
