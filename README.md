# GG-LF-Unity-M0

《基因齿轮：草坪碎片》Unity 塔防最小闭环（M0）：共生协议先行。

完整路线图见 [docs/ROADMAP.md](docs/ROADMAP.md)（M0–M5 里程碑、玩法创新、叙事与助手设计）。

## 闭环
进关（实验室【协议理解】共生 6 波）→ 部署卡牌 → 能量/冷却 → 波次战斗 → 每波改造零件掉落与装配（1G1M）→ 胜负结算 → 存档解锁下一关 → 再进关。

## 内容
- 卡牌：光合增幅器、芽孢射手、实木壁垒、净化粉末（占位美术，正式美术全部重新设计，见路线图 §3.6）。
- 敌人：朊粒幂虫（死亡留灰腐）、噬脑病毒（食脑继承 1 段基因改造）、齿轮宿主（高质量精英，可继承 2 段改造）。
- 继承：每继承一段改造，敌人生命上限 +18%、伤害 +12%、移速 +4.5%；光合皮肤每秒回 3 血，神经加速使攻击间隔 ×0.65，隔离装甲使生命上限再 ×1.4，自复制齿轮在死亡时额外留下最多 3 格灰腐。病毒只继承 G 改造；齿轮宿主可同时继承同一目标的 G 与 M。敌人血条后的 `P1`/`P2` 表示已继承段数。
- 棋盘：7 列 × 5 行。模拟：`Assets/Sim` 纯 C#、固定 tick 10 Hz、确定性种子、按 tick 校验的命令日志与回放；不依赖 UnityEngine。
- 表现：`Assets/Game` 占位 IMGUI 棋盘（按窗口自适应缩放），表现层不改模拟结果。
- 存档：PlayerPrefs `gg_m0_unlocked`（通关后写入并 `PlayerPrefs.Save()`）。

## 运行
Unity 2022.3 LTS 打开本目录，打开 `Assets/Scenes/Main.unity` 运行。选卡后点格子部署；波次自动推进；每波结束获得 3 个改造零件，点选零件再点单位装配。

IMGUI 棋盘没有世界几何，因此 `GameBootstrap.Awake` 会在场景缺相机时自动创建一个只清屏的相机。没有它，独立包和编辑器会保留上一帧的 GUI 像素，画面叠字/残影——这是实机验证时发现并修掉的第一个问题。

## 测试与验证
Unity Test Runner 的 EditMode 共 16 个测试：`Assets/Tests/SimulationTests.cs` 覆盖部署成本/冷却、共生增伤、净化、灰腐、漏怪、三种施法/继承效果、自动对局与命令回放；`Assets/Tests/GameBootstrapTests.cs` 覆盖清屏相机与“再来一局”的状态重置。

```powershell
# 需要 .NET 8 SDK；在仓库根目录执行
dotnet run --project Tools/Headless/Headless.csproj
```

`Tools/Headless` 为纯 C# 控制台工程（链接 Sim 源码），断言：同种子同命令锁步一致；`CommandLog` 从种子重放得到同一 `StateHash()`；自动策略（种子 12345）通过 6 波且核心 > 0；通关日志重放一致；空操作对局以核心 0 判负。当前基线结果：

```text
PASS deterministic replay hash=217213862bcb2c5d tick=579 phase=Lost
loop phase=Won wave=6 core=90 tick=3506 parts=3 commands=91
PASS closed loop won (next-wave unlock is now eligible)
PASS winning replay hash=1011cc27a7acee45
PASS defeat reached phase=Lost core=0 tick=541
```

本次修复在 Unity 6000.7.1f1（本机可用的编辑器）里通过全部 EditMode 测试，并构建 Windows x64 独立包实机检查了清屏、选卡、部署与重开；`ProjectVersion.txt` 仍保持工程原来的 2022.3.40f1，没有提交 Unity 6 自动升级后的 manifest / ProjectSettings。
