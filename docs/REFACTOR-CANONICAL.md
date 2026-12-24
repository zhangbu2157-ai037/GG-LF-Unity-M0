# Canonical 重构（2026-12-24）

用户决策：以 Canonical 全规则为核心，删旧 M1 模拟，清理无用代码。

## 新结构
- Assets/Sim/GameData.cs + Assets/Sim/Canonical/CanonicalSimulation.cs：唯一模拟核心
- Assets/Game/GameBootstrap.cs：唯一入口（状态/命令/存档/音频/3D模型/标签层）
- Assets/Game/ToolkitUi.cs：UI Toolkit 界面，接 Canonical 数据
- Assets/Game/UnitModelFactory.cs：按阵营建模 Idle/Attack/Wounded
- Assets/Game/CanonicalSaveSystem.cs / TitleProgress.cs / GglfAudio.cs：存档/进度/音频
- Assets/Tests/CanonicalSimulationTests.cs + GameDataTests.cs
- Tools/Headless：Canonical 冒烟

## 删除
旧 Simulation.cs/Review.cs/SimulationTests/GameBootstrapTests/GglfUi.cs/ArtMap.cs/
GameBootstrap.Canonical.cs/GameBootstrap.Codex.cs（逻辑吸收或由 ToolkitUi 取代；
图鉴沙盒 UI 未保留，CanonicalSimulation.CreateSandbox 仍在）。

## 取舍
- 战场投影沿用背景梯形，按 Canonical Rows/Cols 归一化；等距菱形棋盘未迁。
- 3D 模型按阵营而非逐卡建模（占位）。
