# StandUpBuddy · 站立提醒小助手

一款轻巧精致、带趣味语音提醒与等比例惩罚/奖励机制的 Windows 桌面悬浮站立提醒工具（WPF · Obsidian Glass 风格）。

## 核心特性

- **40:10 黄金节律 + 等比例缩短规则**：默认每坐 `40` 分钟提醒站立 `10` 分钟；如果提前结束站立，下一次可坐时长将按实际站立比例自动缩短（保证一天累计站够目标时长，默认 `90` 分钟）。
- **智能作息日程**：支持 `09:00` 上班自动开启、`12:00 - 13:30` 午休自动暂停、`13:30` 下午自动恢复，支持手动一键「下班」结束今日统计。
- **4 套离线趣味高拟真语音包**：内置微软 Edge Neural TTS 生成的离线 MP3 语音包（支持无网环境）：
  - `元气甜妹 · 晓伊`
  - `东北喜剧人 · 晓北`
  - `温柔治愈 · 晓晓`
  - `阳光暖男 · 云希`
  - 若无 MP3 资源时自动降级为 Windows 本地 SAPI 语音合成。
- **会议一键静音（防社死）**：支持 `30m`、`60m`、`常静` 一键免打扰开关，开会/接电话时快速静音。
- **小巧桌面悬浮 + 灵动岛迷你胶囊**：`222×219` 紧凑深邃玻璃卡片，可随意拖拽、置顶，也可折叠成 `176×36` 灵动岛迷你状态条。

## 直接使用（绿色免安装版）

1. 前往本仓库 **Releases** 页面下载最新的 `StandUpBuddy-vX.Y.Z-win-x64.zip`。
2. 解压到任意文件夹（需保持 `StandUpBuddy.exe` 与同级 `Assets/` 目录在一起）。
3. 双击 `StandUpBuddy.exe` 即可运行，无需额外安装 .NET 运行时。

> 所有用户配置与每日站立统计均保存在 `%APPDATA%\StandUpBuddy\`。

## 从源码构建

环境要求：Windows + [.NET 10 SDK](https://dotnet.microsoft.com/)

```powershell
# 构建 Release
dotnet build StandUpBuddy.csproj -c Release

# 运行内置自检（校验 64 个语音文件与计时核心逻辑）
dotnet run --project StandUpBuddy.csproj -c Release -- --self-test

# 发布自包含单文件绿色版
dotnet publish StandUpBuddy.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false -o publish\win-x64
```
