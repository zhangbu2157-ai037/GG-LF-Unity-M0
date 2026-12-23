using System;
using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

public sealed partial class GameBootstrap
{
    private bool codexOpen;
    private CanonicalSimulation codexSim;
    private string codexCardId = "multi_shooter";
    private int codexCardIndex = -1;
    private float codexAcc;
    private List<string> codexUnitIds;

    private List<string> CodexUnitIds()
    {
        if (codexUnitIds != null) return codexUnitIds;
        codexUnitIds = new List<string>();
        foreach (var card in GameData.Cards.Values)
            if (card.Kind == "unit") codexUnitIds.Add(card.Id);
        return codexUnitIds;
    }

    private void OpenCodexCard(string cardId)
    {
        codexSim = CanonicalSimulation.CreateSandbox(cardId);
        codexSim.SpawnSandboxArenaEnemies();
        codexCardId = cardId;
        codexCardIndex = CodexUnitIds().IndexOf(cardId);
        codexAcc = 0f;
        codexOpen = true;
        showHelp = false;
    }

    private void CloseCodex()
    {
        codexOpen = false;
        codexSim = null;
        codexAcc = 0f;
    }

    private void UpdateCodex()
    {
        if (codexSim == null) { CloseCodex(); return; }
        codexAcc += Mathf.Min(Time.deltaTime, 0.08f);
        while (codexAcc >= CanonicalSimulation.DefaultStep)
        {
            codexSim.StepSandbox(CanonicalSimulation.DefaultStep);
            codexAcc -= (float)CanonicalSimulation.DefaultStep;
        }
        if (codexSim.SoundEvents.Count > 0)
        {
            for (int i = 0; i < codexSim.SoundEvents.Count; i++) GglfAudio.Play(codexSim.SoundEvents[i]);
            codexSim.SoundEvents.Clear();
        }
    }

    private void DrawCodex()
    {
        if (codexSim == null) return;
        float W = UiWidth, H = UiHeight;
        GglfUi.Fill(new Rect(0, 0, W, H), GglfUi.Bg);
        var def = codexSim.SandboxUnit != null ? codexSim.SandboxUnit.Def : null;
        GUI.Label(new Rect(70, 32, 900, 60), "图鉴演练  ·  CODEX ARENA", Sized(GglfUi.H1, 46));
        if (def != null)
            GUI.Label(new Rect(72, 98, 900, 28),
                def.Name + "  /  " + def.En + "   ·   " + FactionNames[FactionIndex(def.Faction)],
                GglfUi.H2);
        GUI.Label(new Rect(72, 130, 1100, 20),
            "5×5 中立场 · 五名真实敌人 · 共用法则战斗循环 · 演练时间 " + codexSim.Time.ToString("0.00") + "s",
            GglfUi.Small);

        if (GUI.Button(new Rect(W - 460, 48, 100, 38), "← 上一张", GglfUi.Ghost))
        {
            var ids = CodexUnitIds();
            if (ids.Count > 0) OpenCodexCard(ids[(codexCardIndex - 1 + ids.Count) % ids.Count]);
        }
        if (GUI.Button(new Rect(W - 348, 48, 100, 38), "下一张 →", GglfUi.Ghost))
        {
            var ids = CodexUnitIds();
            if (ids.Count > 0) OpenCodexCard(ids[(codexCardIndex + 1) % ids.Count]);
        }
        if (GUI.Button(new Rect(W - 236, 48, 76, 38), "重开", GglfUi.Ghost)) OpenCodexCard(codexCardId);
        if (GUI.Button(new Rect(W - 148, 48, 100, 38), "返回", GglfUi.Ghost)) { CloseCodex(); return; }

        float cell = 112f, bx = 112f, by = 180f;
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 5; c++)
            {
                var rect = new Rect(bx + c * cell, by + r * cell, cell - 4, cell - 4);
                GglfUi.Box(rect, ((r + c) & 1) == 0 ? GglfUi.Panel : GglfUi.Panel2, GglfUi.Line);
                GUI.Label(new Rect(rect.x + 5, rect.y + 3, 80, 16), r + "," + c, GglfUi.Small);
            }

        if (codexSim.SandboxUnit != null)
        {
            var u = codexSim.SandboxUnit;
            for (int rr = 0; rr < u.Size; rr++)
                for (int cc = 0; cc < u.Size; cc++)
                {
                    var rect = new Rect(bx + (u.Col + cc) * cell, by + (u.Row + rr) * cell, cell - 4, cell - 4);
                    GglfUi.Box(rect, new Color(GglfUi.Plant.r, GglfUi.Plant.g, GglfUi.Plant.b, .20f), GglfUi.Plant);
                    if (rr == 0 && cc == 0)
                        GUI.Label(rect, "我方\n" + u.Def.Name, GglfUi.Label);
                }
        }
        foreach (var e in codexSim.Enemies)
        {
            if (!e.Alive) continue;
            int ec = Math.Max(0, Math.Min(4, (int)Math.Round(e.ColF)));
            if (e.Row < 0 || e.Row >= 5) continue;
            var rect = new Rect(bx + ec * cell, by + e.Row * cell, cell - 4, cell - 4);
            GglfUi.Box(rect, new Color(GglfUi.Danger.r, GglfUi.Danger.g, GglfUi.Danger.b, .20f), GglfUi.Danger);
            GUI.Label(rect, e.Def.Name + "\n" + e.Hp.ToString("0") + "/" + e.MaxHp.ToString("0"), GglfUi.Small);
        }

        float rx = 720f, rw = W - rx - 70f;
        var rp = new Rect(rx, 170, rw, 730);
        GglfUi.Box(rp, GglfUi.Panel, GglfUi.Line);
        var unit = codexSim.SandboxUnit;
        if (unit != null)
        {
            GUI.Label(new Rect(rx + 16, 184, rw - 32, 30), "当前观察单位  " + unit.Def.Name, GglfUi.H2);
            GUI.Label(new Rect(rx + 16, 222, rw - 32, 22),
                "HP " + unit.Hp.ToString("0") + "/" + unit.MaxHp.ToString("0")
                + "   攻击 " + unit.Damage.ToString("0.##") + "   间隔 " + unit.Interval.ToString("0.##") + "s"
                + "   射程 " + unit.Range.ToString("0.##"), GglfUi.Label);
            var wrap = new GUIStyle(GglfUi.Label); wrap.wordWrap = true;
            GUI.Label(new Rect(rx + 16, 256, rw - 32, 110), unit.Def.Desc, wrap);
            GUI.Label(new Rect(rx + 16, 370, rw - 32, 20), "角色  " + unit.Def.Role, GglfUi.Small);
        }
        float ey = 394;
        GUI.Label(new Rect(rx + 16, ey, rw - 32, 32), "敌方目标", Sized(GglfUi.H2, 22));
        ey += 34;
        foreach (var e in codexSim.Enemies)
        {
            GUI.Label(new Rect(rx + 16, ey, rw - 32, 22),
                (e.Alive ? "● " : "○ ") + e.Def.Name + "   HP " + Math.Max(0, e.Hp).ToString("0") + "/" + e.MaxHp.ToString("0")
                + "   (" + e.Row + ", " + e.ColF.ToString("0.0") + ")", GglfUi.Small);
            ey += 24;
        }
        GUI.Label(new Rect(rx + 16, rp.yMax - 88, rw - 32, 22),
            "本场演练 · 击杀 " + codexSim.StatKills + " · 漏怪 " + codexSim.StatLeaks
            + " · 造成伤害 " + codexSim.SandboxDamageDealt.ToString("0") + " · ticks " + codexSim.SandboxTicks,
            GglfUi.Label);
        GUI.Label(new Rect(rx + 16, rp.yMax - 52, rw - 32, 36),
            "沙盒观察日志与完整报告界面仍是后续移植项。", GglfUi.DimS);

        if (Event.current != null && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Escape)
        {
            Event.current.Use();
            CloseCodex();
        }
    }
}
