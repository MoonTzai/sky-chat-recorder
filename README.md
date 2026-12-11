# Sky Chat Recorder · 光遇聊天记录

[![Release](https://img.shields.io/github/v/release/MoonTzai/sky-chat-recorder)](https://github.com/MoonTzai/sky-chat-recorder/releases/latest)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
![Platform](https://img.shields.io/badge/Windows-x64-0078D4)
![Runtime](https://img.shields.io/badge/.NET-8-512BD4)

一个轻量的 Windows 桌面伴侣，用于记录《光·遇》中的聊天内容。支持剪贴板自动记录、截图识图、置顶穿透浮窗、发言人标注和会话整理。

**[下载最新版本](https://github.com/MoonTzai/sky-chat-recorder/releases/latest)**

> 本项目为非官方独立工具，与游戏开发商、发行商无隶属关系。不注入游戏进程、不读取游戏内存、不抓包、不模拟游戏操作。请遵守游戏规则，仅记录有权保存的对话并尊重其他玩家隐私。

## 功能

- 剪贴板自动监听与手动采集；默认仅在指定游戏或投屏进程处于前台时监听。
- 静默截图、固定区域、自由框选，以及历史截图批量 AI 识图。
- 多会话时间轴、原文保留、疑似重复折叠、记录编辑、发言人筛选与批量标注。
- 默认发言人“我”“对方”“未标注”；每个会话可增加最多 5 个自定义发言方。
- 窄浮窗支持置顶、透明度调整和鼠标穿透锁定；浅色与深色主题实时切换。
- TXT / Markdown 导出、剪贴板复制、原图查看及识图重试。
- 关闭窗口时可选择最小化到托盘或退出程序。

## 快速开始

1. 在 [Releases](https://github.com/MoonTzai/sky-chat-recorder/releases/latest) 下载 `SkyChatRecorder.App.exe`。
2. 如尚未安装运行环境，请安装 [Microsoft .NET 8 Desktop Runtime（Windows x64）](https://dotnet.microsoft.com/download/dotnet/8.0)，而非仅安装普通 .NET Runtime。
3. 将 EXE 放在可写目录，双击运行，无需安装程序。
4. 打开游戏（建议窗口化或无边框窗口），按 F7 开启自动监听；点击游戏中可以复制的聊天文字即可记录。
5. 需要截图识图时，在设置中心配置视觉模型接口，并明确授权发送截图。

## 热键

| 默认热键 | 功能 |
| --- | --- |
| F7 | 开启 / 暂停自动监听剪贴板 |
| F8 | 手动记录当前剪贴板文本 |
| F9 | 本地截图；可选联动识图 |
| F10 | 截图并识图（未授权时仅保存原图） |
| Alt+L | 切换窄浮窗鼠标穿透锁定 |

热键可以在设置中心修改。自动监听默认每次启动暂停，前台白名单默认为 `Sky`、`scrcpy`，可自行编辑或关闭范围限制。手动 F8 不受前台白名单限制。

自动监听时，**按住 Shift 复制聊天文字**，对应记录会标注为“对方”。程序使用短时 Shift 状态采样及松键容错，而非键盘钩子。该标注为启发式判断，可在时间轴手动修正。

## 会话整理

工作台的发言人筛选区可筛选未标注、我、对方或自定义发言方。选择全部匹配记录或 Ctrl / Shift 多选，再选择目标发言方并批量标注。批量操作不会修改聊天正文或采集时间。

在“管理发言方”中可增加、重命名或移除未使用的自定义名称。自定义名称按会话保存，Shift 始终标注为“对方”。疑似重复记录默认软折叠；可主动查看折叠原文并恢复。删除会话须确认，原始截图及已导出的文件不会随会话删除。

## AI 识图

设置中心提供以下 OpenAI 兼容视觉连接预设，也支持自定义 Base URL、模型名称及 API Key。

| 预设 | 建议模型 |
| --- | --- |
| DeepSeek | deepseek-flash |
| OpenAI | gpt-4o-mini |
| Kimi | kimi-k3 |
| 智谱 GLM | glm-4.6v-flash |
| Google Gemini | gemini-3-flash-preview |
| 阿里云百炼（国内 / 国际） | qwen3-vl-plus |
| 自定义 API | 自行填写支持图片输入的模型 |

模型可用性及价格取决于服务商、账号权限和实际接口能力；预设不代表所有账号均已实测。各连接的密钥、模型和输出预算独立保存，切换连接时不会自动混用密钥。支持超时、重试、并发及最大输出 Token 配置。云端地址要求 HTTPS，本机回环 HTTP 也受支持。

识图会将用户选定的截图发送至已授权的接口，可能产生 API 费用。连接测试发送合成空白图。未授权时不会向模型接口发送截图。建议仅截取必要的聊天区域，并核对模型输出；模型可能识错文字或身份。

## 截图、浮窗与限制

- 自由框选：左键拖拽，右键或再次按截图热键取消；设置中可允许短暂激活遮罩以支持 Esc。
- 窄浮窗解锁时可以点击监听状态、调节透明度或返回工作台；穿透锁定后鼠标操作交给游戏，通过 Alt+L 或托盘菜单解锁。
- 多屏采用逐屏冻结和物理坐标裁切，仅限单屏选区。HDR、独占全屏及受保护画面可能影响截图效果。
- 不默认要求管理员权限；游戏或投屏工具以管理员权限运行时可能影响热键响应。
- 前台进程白名单是范围护栏，不是剪贴板来源的严格证明。

## 数据与隐私

程序优先使用 EXE 同目录的 `data/`，不可写时回退到 `%LocalAppData%\SkyChatRecorder`。截图和导出目录可在设置中修改。聊天记录、截图及导出文件是本地明文数据，请妥善保管和备份。

API Key 使用 Windows DPAPI CurrentUser 加密保存，换机或更换 Windows 用户时可能需要重新输入。会话采用原子 JSON 写入及备份恢复机制；未保存成功时会显示失败状态，重启后中断的识图任务不会自行发图。请及时处理保存失败提示。

更新时先从托盘彻底退出旧版，再将新 EXE 放入原目录。含自定义发言方的会话需要支持该功能的新版读取；不要使用更早的版本编辑此类会话。

## 从源码构建

要求 Windows x64、.NET 8 或兼容的较新 SDK，以及 .NET 8 Desktop Runtime。

```powershell
git clone https://github.com/MoonTzai/sky-chat-recorder.git
cd sky-chat-recorder
dotnet build SkyChatRecorder.sln -c Release
dotnet test SkyChatRecorder.sln -c Release
dotnet publish SkyChatRecorder.App/SkyChatRecorder.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish/portable
```

发布产物位于 `publish/portable/SkyChatRecorder.App.exe`。如需不依赖已安装运行时的自包含版本，可将 `--self-contained false` 改为 `--self-contained true`，体积会明显增加。

项目结构：

- `SkyChatRecorder.App/`：WPF 界面、Windows 原生能力、会话与识图业务。
- `SkyChatRecorder.Tests/`：xUnit 单元测试与 STA WPF 控件测试。
- `SkyChatRecorder.sln`：解决方案入口。

首次公开版本 v1.1.0 已通过 Release 编译、62 项自动化测试和单文件发布，零错误、零警告。测试使用合成数据及模拟 API，不等于所有游戏客户端、多屏环境或真实服务商均已通过实机验收。

## English

Sky Chat Recorder is an unofficial, lightweight Windows companion for Sky: Children of the Light. It records user-controlled clipboard text and screenshots, supports optional cloud vision OCR, speaker tagging, batch editing, a click-through floating window, and TXT/Markdown export.

Download the portable x64 executable from [Releases](https://github.com/MoonTzai/sky-chat-recorder/releases/latest). Install the .NET 8 Desktop Runtime first if needed. F7 toggles automatic clipboard recording; F8 captures clipboard text manually; F9 captures a screenshot; F10 captures and recognizes it; Alt+L toggles overlay click-through. Hold Shift while copying a message to tag it as the other participant. Cloud OCR is opt-in and requires your own API credentials.

## 开源授权 / License

[MIT License](LICENSE) © 2026 MoonTzai.

游戏名称、商标及其他第三方权利归各自权利人所有。本项目的 MIT 授权不适用于第三方游戏资产或第三方依赖的独立授权。
