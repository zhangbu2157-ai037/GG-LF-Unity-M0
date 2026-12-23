using System;
using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

// Canonical Web-rule presentation for the Symbiosis protocol. It lives beside
// the legacy M1 draw path so other protocols remain usable while they migrate.
public sealed partial class GameBootstrap
{
    private CanonicalSimulation canon;
    private bool canonMode;
    private string canonSelectedCard = "sym_amp";
    private string canonPendingMod;
    private bool canonCardArmed = true;
    private CanonicalUnit canonInspected;
    private int canonLibraryTab;
    private bool canonRecallMode;
    private int canonBenchUnitId = -1;
    private int canonSavedCleared;
    private SimPhase canonSavedPhase;
    private bool canonResultRecorded;
    private double canonLastSaveAt;
    private struct CanonFloater { public double Row, Col, Amount; public float Life, MaxLife; public bool Heal; }
    private readonly List<CanonFloater> canonFloaters = new List<CanonFloater>();
    private readonly Dictionary<int, double> canonEnemyHpTrace = new Dictionary<int, double>();
    private readonly Dictionary<int, double> canonUnitHpTrace = new Dictionary<int, double>();
    private readonly Dictionary<int, float> canonEnemyHitFlash = new Dictionary<int, float>();
    private readonly Dictionary<int, float> canonUnitHitFlash = new Dictionary<int, float>();
    private static Texture2D canonDiamond;
    private static Texture2D glyphAtlas;
    private static Dictionary<string, int> glyphCells;
    private static Texture2D canonCircle;

    private static bool CanonPlaying(SimPhase p)
    {
        return p == SimPhase.Prep || p == SimPhase.Wave;
    }

    private void StartCanonicalGame(ProtocolMode startMode = ProtocolMode.Symbiosis)
    {
        mode = startMode;
        canonMode = true;
        canon = new CanonicalSimulation(startMode == ProtocolMode.Ark ? "human"
            : startMode == ProtocolMode.Observer ? "third"
            : startMode == ProtocolMode.Mixed ? "chaos" : "plant",
            (uint)(12345 + Environment.TickCount % 100000));
        canonLibraryTab = 0;
        canonRecallMode = false;
        canonBenchUnitId = -1;
        CanonicalSaveSystem.Clear(TitleProgress.CurrentSlot);
        canonSavedCleared = 0;
        canonSavedPhase = SimPhase.Prep;
        canonResultRecorded = false;
        canonLastSaveAt = 0;
        canonCardArmed = true;
        canonSelectedCard = canon.Cards.Count > 0 ? canon.Cards[0].DefId : "sym_amp";
        canonPendingMod = null;
        canonInspected = null;
        acc = 0f; speed = 1; paused = false; showHelp = false;
        selectedMod = -1; recallMode = false;
        ResetCanonicalFloatHud();
        if (modelRoot != null) modelRoot.SetActive(false);
        feed.Clear();
        feed.Add(FactionNames[(int)mode] + " · Canonical 规则：选卡后点击菱形格部署。右键取消预选。");
    }

    private void DrainCanonicalAudio()
    {
        if (canon == null || canon.SoundEvents.Count == 0) return;
        for (int i = 0; i < canon.SoundEvents.Count; i++) GglfAudio.Play(canon.SoundEvents[i]);
        canon.SoundEvents.Clear();
    }

    private void UpdateCanonicalSave()
    {
        if (canon == null) return;
        bool ended = canon.Phase == SimPhase.Won || canon.Phase == SimPhase.Lost;
        bool interval = canon.Time - canonLastSaveAt >= 12;
        if (canon.ClearedWave != canonSavedCleared || (ended && canonSavedPhase != canon.Phase) || interval)
        {
            canonSavedCleared = canon.ClearedWave;
            canonSavedPhase = canon.Phase;
            canonLastSaveAt = canon.Time;
            CanonicalSaveSystem.Save(canon, TitleProgress.CurrentSlot);
        }
    }

    private void LoadCanonicalSave()
    {
        var loaded = CanonicalSaveSystem.Load(TitleProgress.CurrentSlot);
        if (loaded == null)
        {
            feed.Add("存档读取失败，将从新对局开始。");
            return;
        }
        canon = loaded;
        canonMode = true;
        onTitle = false; paused = false; showHelp = false; acc = 0f; speed = 1;
        canonLibraryTab = 0; canonRecallMode = false; canonBenchUnitId = -1;
        canonCardArmed = false; canonPendingMod = null; canonInspected = null;
        canonSelectedCard = canon.Cards.Count > 0 ? canon.Cards[0].DefId : "sym_amp";
        if (canon.FactionId == "human") mode = ProtocolMode.Ark;
        else if (canon.FactionId == "third") mode = ProtocolMode.Observer;
        else if (canon.FactionId == "chaos") mode = ProtocolMode.Mixed;
        else mode = ProtocolMode.Symbiosis;
        canonSavedCleared = canon.ClearedWave;
        canonSavedPhase = canon.Phase;
        canonResultRecorded = canon.Phase == SimPhase.Won || canon.Phase == SimPhase.Lost;
        canonLastSaveAt = canon.Time;
        ResetCanonicalFloatHud();
        if (modelRoot != null) modelRoot.SetActive(false);
        feed.Clear();
        feed.Add("已读取上局存档：" + FactionNames[(int)mode]);
    }

    private void HandleCanonicalShortcuts(Event e)
    {
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Escape)
            {
                if (showHelp) { showHelp = false; e.Use(); return; }
                if (paused) { paused = false; e.Use(); return; }
                if (CanonPlaying(canon.Phase)) { paused = true; e.Use(); }
                return;
            }
            if (showHelp) return;
            if (e.keyCode == KeyCode.Space)
            {
                if (CanonPlaying(canon.Phase)) { paused = !paused; e.Use(); }
                return;
            }
            if (e.keyCode == KeyCode.F)
            {
                if (!paused && CanonPlaying(canon.Phase)) { speed = speed >= 8 ? 1 : speed * 2; e.Use(); }
                return;
            }
            if (paused || !CanonPlaying(canon.Phase)) return;
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                if (canon.Phase == SimPhase.Prep)
                {
                    int bonus = canon.EarlyStartWave();
                    if (bonus >= 0) feed.Add("提前开战，回收 " + bonus + " 能量。");
                    e.Use();
                }
                return;
            }
            int slot = -1;
            if (e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha6) slot = e.keyCode - KeyCode.Alpha1;
            else if (e.keyCode >= KeyCode.Keypad1 && e.keyCode <= KeyCode.Keypad6) slot = e.keyCode - KeyCode.Keypad1;
            if (slot >= 0 && slot < canon.Cards.Count)
            {
                canonSelectedCard = canon.Cards[slot].DefId;
                canonCardArmed = true; canonPendingMod = null;
                canonRecallMode = false; canonBenchUnitId = -1;
                GglfAudio.Play("select");
                e.Use();
            }
            return;
        }
        if (e.type == EventType.MouseDown && e.button == 1 && !paused && !showHelp && CanonPlaying(canon.Phase))
        {
            canonCardArmed = false; canonPendingMod = null;
            canonRecallMode = false; canonBenchUnitId = -1;
            canonInspected = null;
            e.Use();
        }
    }

    private void DrawCanonicalGame()
    {
        float W = UiWidth, H = UiHeight;
        GglfUi.Fill(new Rect(0, 0, W, H), new Color(.018f, .035f, .028f, 1f));
        bool blocked = showHelp || paused || !CanonPlaying(canon.Phase);
        bool wasEnabled = GUI.enabled;
        if (blocked) GUI.enabled = false;
        DrawCanonicalHeader(W, H);
        DrawCanonicalPhase(W, H);
        DrawCanonicalBoard(W, H);
        DrawCanonicalRail(W, H);
        DrawCanonicalFeed(W, H);
        DrawCanonicalBench(W, H);
        DrawCanonicalSignals(W, H);
        if (canonInspected != null && canonInspected.Alive) DrawCanonicalInspector(W, H);
        GUI.enabled = wasEnabled;
        if (paused && !showHelp) DrawPause(W, H);
        if (!CanonPlaying(canon.Phase)) DrawCanonicalEnd(W, H);
    }

    private void DrawCanonicalHeader(float W, float H)
    {
        GglfUi.Fill(new Rect(0, 0, W, 62), new Color(0.04f, 0.06f, 0.07f, 0.96f));
        GglfUi.Border(new Rect(0, 0, W, 62), GglfUi.Line);
        Color factionColor = GglfUi.FactionColor((int)mode);
        GglfUi.Box(new Rect(14, 13, 36, 36), GglfUi.Panel, factionColor);
        GUI.Label(new Rect(14, 21, 36, 20), "GG", Center(GglfUi.Label, factionColor));
        GUI.Label(new Rect(60, 10, 240, 20), "LAWN FRAGMENTS", Bold(GglfUi.Label));
        GUI.Label(new Rect(60, 32, 280, 16), "FIELD OPERATION / " + FactionTags[(int)mode], GglfUi.Small);
        string rate = canon.EnergyPerSecond().ToString("+0.0;-0.0") + "/s";
        Resource(new Rect(330, 8, 170, 48), "能量变化 ENERGY FLOW", canon.Energy.ToString("0"), rate, GglfUi.Plant);
        Resource(new Rect(512, 8, 170, 48), "核心 CORE", canon.Core.ToString("0"), "/" + canon.CoreMax.ToString("0"), GglfUi.Chaos);
        Resource(new Rect(694, 8, 170, 48), "灰腐 GREY ROT", canon.PrionTotal.ToString(), "格", GglfUi.Danger);
        GUI.Label(new Rect(880, 10, 250, 20), "零件 " + canon.Warehouse.Count + "/" + canon.WarehouseCap
            + "    备战席 " + canon.Bench.Count + "/" + canon.BenchCap, GglfUi.Label);
        string phase = canon.Phase == SimPhase.Prep ? "布防" : canon.Phase == SimPhase.Wave ? "交战" : "结算";
        GUI.Label(new Rect(W - 330, 10, 140, 22),
            phase + "  " + canon.ActiveWaveId.ToString("00") + " / " + (canon.Endless ? "∞" : canon.TotalWaves.ToString("00")), Bold(GglfUi.Label));
        if (GUI.Button(new Rect(W - 200, 12, 40, 38), paused ? "▶" : "Ⅱ", GglfUi.Ghost)) paused = !paused;
        if (GUI.Button(new Rect(W - 154, 12, 48, 38), speed + "×", GglfUi.Ghost)) speed = speed >= 8 ? 1 : speed * 2;
        if (GUI.Button(new Rect(W - 100, 12, 40, 38), "?", GglfUi.Ghost)) showHelp = true;
        if (GUI.Button(new Rect(W - 54, 12, 40, 38), "⌂", GglfUi.Ghost)) { onTitle = true; paused = false; }
    }

    private void DrawCanonicalPhase(float W, float H)
    {
        if (!CanonPlaying(canon.Phase)) return;
        string waveName = "无尽回响 " + canon.ActiveWaveId;
        string waveSub = "三条协议的边界正在互相吞噬。";
        if (!canon.Endless)
        {
            var wave = GameData.Waves[Math.Min(canon.WaveIndex, GameData.Waves.Length - 1)];
            waveName = wave.Name;
            waveSub = wave.Sub;
        }
        float cx = (W - 300f) * .5f + 6f;
        GUI.Label(new Rect(cx - 360, 70, 720, 18),
            "HOSTILE CONTACT  —  THREAT " + canon.ActiveWaveId.ToString("00"), Center(GglfUi.Small, GglfUi.Dim));
        GUI.Label(new Rect(cx - 360, 88, 720, 38), waveName, Center(Sized(GglfUi.H2, 30), GglfUi.Text));
        GUI.Label(new Rect(cx - 360, 126, 720, 20), waveSub, Center(GglfUi.Small, GglfUi.Dim));
        if (canon.Phase == SimPhase.Prep)
        {
            int bonus = Math.Max(0, Math.Min(36, (int)Math.Floor(canon.PrepRemaining * 1.7)));
            GUI.Label(new Rect(cx - 360, 156, 360, 24), "布防窗口 · 下一波开始倒计时 " + canon.PrepRemaining.ToString("0.0") + "s", Bold(GglfUi.Label));
            if (GUI.Button(new Rect(cx + 190, 153, 170, 30), "提前开战  +" + bonus, GglfUi.Ghost))
            {
                int got = canon.EarlyStartWave();
                if (got >= 0) feed.Add("提前开战，回收 " + got + " 能量。");
            }
        }
        else if (canon.Phase == SimPhase.Wave)
        {
            GUI.Label(new Rect(cx - 360, 156, 720, 24),
                "第 " + canon.ActiveWaveId + " 波 · 场上敌人 " + canon.Enemies.Count, Bold(GglfUi.Label));
        }
        bool techA = false, techB = false, techC = false;
        foreach (var tech in canon.Units)
        {
            if (!tech.Alive) continue;
            if (tech.Ability == "chaos_infinite_energy") techA = true;
            else if (tech.Ability == "chaos_singularity_device") techB = true;
            else if (tech.Ability == "chaos_curvature_collector") techC = true;
        }
        if ((techA ? 1 : 0) + (techB ? 1 : 0) + (techC ? 1 : 0) > 1)
            GUI.Label(new Rect(cx - 360, 185, 720, 20),
                "混合科技失稳 · 冲突巨构每秒损失 100 耐久", Center(GglfUi.Small, GglfUi.Danger));
    }

    private Texture2D CanonDiamond()
    {
        if (canonDiamond != null) return canonDiamond;
        const int size = 64;
        canonDiamond = new Texture2D(size, size, TextureFormat.RGBA32, false);
        canonDiamond.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x + .5f - size * .5f) / (size * .5f);
                float dy = Mathf.Abs(y + .5f - size * .5f) / (size * .5f);
                pixels[y * size + x] = new Color(1, 1, 1, dx + dy <= 0.97f ? 1f : 0f);
            }
        canonDiamond.SetPixels(pixels);
        canonDiamond.Apply();
        return canonDiamond;
    }

    private void Diamond(float cx, float cy, float w, float h, Color color)
    {
        var prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(cx - w / 2, cy - h / 2, w, h), CanonDiamond(), ScaleMode.StretchToFill, true);
        GUI.color = prev;
    }

    private static void EnsureGlyphAtlas()
    {
        if (glyphCells == null)
        {
            glyphCells = new Dictionary<string, int>();
            string[] keys = {
                "g:aegis", "g:anchor", "g:arc", "g:bolt", "g:burst", "g:chrono", "g:collapse",
                "g:cross", "g:curvature", "g:eye", "g:gravity", "g:infinity", "g:link",
                "g:nexus", "g:node", "g:overcharge", "g:purge", "g:rail", "g:reclaim",
                "g:roots", "g:shield", "g:shooter", "g:singularity", "g:spore", "g:sterile",
                "g:target", "g:wave", "e:acid_spitter", "e:biter", "e:blightlord", "e:crawler",
                "e:gearhost", "e:mod_forger", "e:silencer", "e:wallbreaker"
            };
            for (int i = 0; i < keys.Length; i++) glyphCells[keys[i]] = i;
        }
        if (glyphAtlas == null) glyphAtlas = Resources.Load<Texture2D>("Art/glyph_atlas");
    }

    private Texture2D CanonCircle()
    {
        if (canonCircle != null) return canonCircle;
        const int size = 64;
        canonCircle = new Texture2D(size, size, TextureFormat.RGBA32, false);
        canonCircle.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f - size * .5f) / (size * .5f);
                float dy = (y + .5f - size * .5f) / (size * .5f);
                pixels[y * size + x] = new Color(1, 1, 1, dx * dx + dy * dy <= .93f ? 1f : 0f);
            }
        canonCircle.SetPixels(pixels);
        canonCircle.Apply();
        return canonCircle;
    }

    private void Circle(float cx, float cy, float diameter, Color color)
    {
        var prev = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(new Rect(cx - diameter / 2, cy - diameter / 2, diameter, diameter),
            CanonCircle(), ScaleMode.StretchToFill, true);
        GUI.color = prev;
    }

    private bool DrawGlyphIcon(string key, Rect rect, Color tint)
    {
        EnsureGlyphAtlas();
        int index;
        if (glyphAtlas == null || !glyphCells.TryGetValue(key, out index)) return false;
        const int cols = 7, rows = 5;
        float u = (index % cols) / (float)cols;
        float v = 1f - (index / cols + 1) / (float)rows;
        var prev = GUI.color;
        GUI.color = tint;
        GUI.DrawTextureWithTexCoords(rect, glyphAtlas, new Rect(u, v, 1f / cols, 1f / rows), true);
        GUI.color = prev;
        return true;
    }

    private static int FactionIndex(string factionId)
    {
        return factionId == "plant" ? 0 : factionId == "human" ? 1 : factionId == "third" ? 2 : 3;
    }

    private static string CanonShort(string id)
    {
        switch (id)
        {
            case "sym_amp": return "增幅";
            case "sym_converter": return "转换";
            case "sym_core": return "聚能";
            case "sym_rooter": return "扎根";
            case "solar_strike": return "光击";
            case "purge_spore": return "净化";
            case "sprout": return "芽孢";
            case "devourer": return "笼草";
            case "wood_wall": return "壁垒";
            case "weaver": return "藤网";
            case "multi_shooter": return "多头";
            case "spore_reclaimer": return "回收";
            default: return id.Length > 4 ? id.Substring(0, 4) : id;
        }
    }

    private void ResetCanonicalFloatHud()
    {
        canonFloaters.Clear();
        canonEnemyHpTrace.Clear();
        canonUnitHpTrace.Clear();
        canonEnemyHitFlash.Clear();
        canonUnitHitFlash.Clear();
    }

    private void TrackCanonicalCombatText()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = canonFloaters.Count - 1; i >= 0; i--)
        {
            var f = canonFloaters[i];
            f.Life -= dt;
            if (f.Life <= 0) canonFloaters.RemoveAt(i);
            else canonFloaters[i] = f;
        }
        foreach (var e in canon.Enemies)
        {
            double last;
            if (e.Alive && canonEnemyHpTrace.TryGetValue(e.Id, out last) && last - e.Hp >= 1)
            {
                if (canonFloaters.Count < 140)
                    canonFloaters.Add(new CanonFloater { Row = e.PosRow, Col = e.ColF, Amount = last - e.Hp, Life = .75f, MaxLife = .75f });
                canonEnemyHitFlash[e.Id] = Time.unscaledTime + .18f;
            }
            else if (e.Alive && canonEnemyHpTrace.TryGetValue(e.Id, out last) && e.Hp - last >= 8)
            {
                if (canonFloaters.Count < 140)
                    canonFloaters.Add(new CanonFloater { Row = e.PosRow, Col = e.ColF, Amount = e.Hp - last, Life = .75f, MaxLife = .75f, Heal = true });
            }
            canonEnemyHpTrace[e.Id] = e.Hp;
        }
        foreach (var u in canon.Units)
        {
            double last;
            if (u.Alive && canonUnitHpTrace.TryGetValue(u.Id, out last) && last - u.Hp >= 1)
            {
                if (canonFloaters.Count < 140)
                    canonFloaters.Add(new CanonFloater { Row = u.Row, Col = u.Col, Amount = last - u.Hp, Life = .75f, MaxLife = .75f });
                canonUnitHitFlash[u.Id] = Time.unscaledTime + .18f;
            }
            else if (u.Alive && canonUnitHpTrace.TryGetValue(u.Id, out last) && u.Hp - last >= 8)
            {
                if (canonFloaters.Count < 140)
                    canonFloaters.Add(new CanonFloater { Row = u.Row, Col = u.Col, Amount = u.Hp - last, Life = .75f, MaxLife = .75f, Heal = true });
            }
            canonUnitHpTrace[u.Id] = u.Hp;
        }
    }

    private bool IsInSelectedAttackPreview(CanonicalUnit u, int r, int c)
    {
        if (u == null || !u.Alive) return false;
        int dr = r - u.Row, dc = c - u.Col;
        switch (u.Ability)
        {
            case "obs_gravity":
                { int rad = (int)Math.Round(u.Def.GravityRadius > 0 ? u.Def.GravityRadius : 2);
                  return Math.Abs(dr) <= rad && Math.Abs(dc) <= rad; }
            case "obs_space":
                { int rad = u.ObsSpace ? (int)(u.Def.SpaceRowRadius > 0 ? u.Def.SpaceRowRadius : 2)
                    : (int)(u.Def.AreaRadius > 0 ? u.Def.AreaRadius : 2);
                  return Math.Abs(dr) <= rad && (u.ObsSpace || Math.Abs(dc) <= rad); }
            case "obs_ranger":
                return u.ObsSpace ? dr * dr + dc * dc <= u.Range * u.Range
                    : dr == 0 && dc > 0 && dc <= u.Range;
            case "obs_freq":
            case "obs_chrono":
                return Math.Abs(dr) <= (u.ObsSpace ? 1 : 0) && dc > 0 && dc <= u.Range;
            case "sym_multi":
                { int n = Math.Min(8, Math.Max(0, u.SynergyLevel));
                  return Math.Abs(dr) <= (n == 8 ? 2 : 1) && dc > 0 && dc <= u.Range; }
            case "sym_trap":
            case "ark_rad":
            case "obs_phase":
                return dr * dr + dc * dc <= u.Range * u.Range;
            case "sym_shooter":
            case "sym_reclaim":
            case "ark_infantry":
            case "ark_sniper":
                return dr == 0 && dc > 0 && dc <= u.Range;
            default:
                return false;
        }
    }

    private void DrawCanonicalBoard(float W, float H)
    {
        TrackCanonicalCombatText();
        int n = canon.Rows;
        float cellW = n <= 5 ? 160f : n <= 7 ? 152f : Mathf.Min(128f, 1280f / n);
        float cellH = n <= 5 ? 82f : n <= 7 ? 78f : Mathf.Min(65f, 650f / n);
        float boardCx = (W - 300f) * 0.5f + 6f;
        float topY = 235f;
        for (int r = 0; r < n; r++)
            for (int c = 0; c < n; c++)
            {
                float cx = boardCx + (c - r) * cellW * 0.5f;
                float cy = topY + (r + c + 1) * cellH * 0.5f;
                var rect = new Rect(cx - cellW * .5f, cy - cellH * .5f, cellW, cellH);
                if (GUI.Button(rect, "", GUIStyle.none)) HandleCanonicalCellClick(r, c);
                var cell = canon.Cells[r, c];
                bool root = cell.Terrain == WebTerrain.Root;
                Color fill = cell.Prion ? new Color(.30f, .09f, .08f, .96f)
                    : root ? new Color(.065f, .20f, .13f, .96f) : new Color(.065f, .095f, .11f, .96f);
                Color border = cell.Prion ? new Color(.58f, .23f, .20f) : root ? new Color(.23f, .48f, .31f) : GglfUi.Line;
                bool lensCell = false, activationCell = false, shockCell = false;
                foreach (var lens in canon.GravityLensFields)
                    if (Math.Abs(r - lens.Row) <= 2 && Math.Abs(c - lens.Col) <= 2) { lensCell = true; break; }
                foreach (var field in canon.ObserverActivationFields)
                    if (Math.Abs(r - field.Row) <= 2 && Math.Abs(c - field.Col) <= 2) { activationCell = true; break; }
                foreach (var field in canon.ShockFields)
                    if (field.CellKeys.Count > 0
                            ? field.CellKeys.Contains(r * 100 + c)
                            : Math.Abs(r - field.Row) <= field.Radius && Math.Abs(c - field.Col) <= field.Radius)
                    { shockCell = true; break; }
                if (lensCell) fill = Color.Lerp(fill, new Color(.38f, .28f, .66f, 1f), .20f);
                if (activationCell) fill = Color.Lerp(fill, new Color(.72f, .52f, .20f, 1f), .20f);
                if (shockCell) fill = Color.Lerp(fill, new Color(.34f, .32f, .84f, 1f), .20f);
                if (canonInspected != null && IsInSelectedAttackPreview(canonInspected, r, c))
                {
                    fill = Color.Lerp(fill, new Color(.38f, .30f, .12f, 1f), .16f);
                    border = Color.Lerp(border, new Color(1f, .78f, .32f, 1f), .42f);
                }
                if (Event.current.type == EventType.Repaint && !paused && !showHelp
                    && rect.Contains(Event.current.mousePosition))
                {
                    fill = Color.Lerp(fill, Color.white, .07f);
                    border = Color.Lerp(border, GglfUi.Text, .28f);
                }
                Diamond(cx, cy, cellW, cellH, border);
                Diamond(cx, cy, cellW - 3f, cellH - 3f, fill);
                var unit = canon.UnitAtCell(r, c);
                if (unit != null)
                {
                    Color fc = GglfUi.FactionColor(FactionIndex(unit.Def.Faction));
                    float token = Mathf.Min(43f, cellH * .68f);
                    float glyphSize = token * .79f;
                    float ux = cx, uy = cy - 2f;
                    if (unit.MoveDuration > 0 && canon.Time < unit.MoveStartTime + unit.MoveDuration)
                    {
                        double mt = Mathf.Clamp01((float)((canon.Time - unit.MoveStartTime) / unit.MoveDuration));
                        var mp = CanonicalSimulation.MoveVisualPoint(unit, mt);
                        double rf = mp.Row, cf = mp.Col;
                        ux = boardCx + (float)(cf - rf) * cellW * .5f;
                        uy = topY + (float)(rf + cf + 1) * cellH * .5f - 2f;
                    }
                    if (canonInspected != null && canonInspected.Id == unit.Id)
                        Circle(ux, uy, token + 14, new Color(GglfUi.Plant.r, GglfUi.Plant.g, GglfUi.Plant.b, .38f));
                    if (canonUnitHitFlash.TryGetValue(unit.Id, out float unitFlashUntil)
                        && unitFlashUntil > Time.unscaledTime)
                        Circle(ux, uy, token + 10, new Color(1f, .90f, .72f, .28f));
                    Circle(ux, uy, token + 5, new Color(fc.r, fc.g, fc.b, .55f));
                    Circle(ux, uy, token, new Color(fc.r * .32f, fc.g * .32f, fc.b * .32f, .98f));
                    DrawGlyphIcon("g:" + unit.Def.Glyph, new Rect(ux - glyphSize / 2, uy - glyphSize / 2, glyphSize, glyphSize),
                        Color.Lerp(fc, Color.white, .55f));
                    float frac = Mathf.Clamp01((float)(unit.Hp / Math.Max(1, unit.MaxHp)));
                    float barW = token * .79f;
                    float barY = uy - token * .5f - 6f;
                    GglfUi.Fill(new Rect(ux - barW / 2, barY, barW, 3), new Color(.03f, .06f, .055f, .95f));
                    GglfUi.Fill(new Rect(ux - barW / 2, barY, barW * frac, 3), fc);
                }
                else if (cell.Prion)
                {
                    GUI.Label(rect, "灰腐", Center(GglfUi.Small, GglfUi.Danger));
                }
                foreach (var corpse in canon.Corpses)
                    if (corpse.Row == r && corpse.Col == c)
                        GUI.Label(new Rect(rect.x, rect.y + rect.height - 18, rect.width, 16), "残骸", Center(GglfUi.Small, GglfUi.Third));
            }
        foreach (var e in canon.Enemies)
        {
            if (!e.Alive) continue;
            float erow = (float)e.PosRow;
            float ex = boardCx + (float)(e.ColF - erow) * cellW * 0.5f;
            float ey = topY + (erow + (float)e.ColF + 1) * cellH * 0.5f;
            Color ec = e.Elite ? GglfUi.Chaos : new Color(.88f, .34f, .28f);
            float etoken = Mathf.Min(35f, cellH * .55f);
            float eglyph = etoken * .92f;
            if (canonEnemyHitFlash.TryGetValue(e.Id, out float enemyFlashUntil)
                && enemyFlashUntil > Time.unscaledTime)
                Circle(ex, ey, etoken + 9, new Color(1f, .92f, .72f, .28f));
            Circle(ex, ey, etoken + 4, new Color(ec.r, ec.g, ec.b, .50f));
            Circle(ex, ey, etoken, new Color(.16f, .045f, .04f, .98f));
            DrawGlyphIcon("e:" + e.TypeId, new Rect(ex - eglyph / 2, ey - eglyph / 2, eglyph, eglyph),
                Color.Lerp(ec, Color.white, .48f));
            float frac = Mathf.Clamp01((float)(e.Hp / Math.Max(1, e.MaxHp)));
            float ebar = etoken * .92f;
            float ebarY = ey - etoken * .5f - 5f;
            GglfUi.Fill(new Rect(ex - ebar / 2, ebarY, ebar, 3), new Color(.03f, .05f, .05f, .95f));
            GglfUi.Fill(new Rect(ex - ebar / 2, ebarY, ebar * frac, 3), ec);
            if (e.Inherited.Count > 0)
                GUI.Label(new Rect(ex + etoken * .32f, ey - etoken * .5f - 9f, 28, 14), "P" + e.Inherited.Count, Center(GglfUi.Small, GglfUi.Third));
        }
        foreach (var p in canon.Projectiles)
        {
            float px = boardCx + (float)(p.Col - p.RowF) * cellW * 0.5f;
            float py = topY + (float)(p.RowF + p.Col + 1) * cellH * 0.5f;
            var def = GameData.Card(p.SourceCard);
            Color pc = def != null ? GglfUi.FactionColor(FactionIndex(def.Faction)) : GglfUi.Text;
            Circle(px, py, 15, new Color(pc.r, pc.g, pc.b, .28f));
            Circle(px, py, 7, Color.Lerp(pc, Color.white, .65f));
        }
        for (int i = canon.Motes.Count - 1; i >= 0; i--)
        {
            var m = canon.Motes[i];
            float mx = boardCx + (float)(m.ColF - m.Row) * cellW * 0.5f;
            float my = topY + (float)(m.Row + m.ColF + 1) * cellH * 0.5f;
            var moteHover = new Rect(mx - 20f, my - 20f, 40f, 40f);
            if (Event.current.type == EventType.Repaint && !paused && !showHelp
                && CanonPlaying(canon.Phase) && moteHover.Contains(Event.current.mousePosition))
            {
                double hoverGain = (canon.FactionId == "plant" || canon.FactionId == "chaos")
                    ? Math.Round(m.Value * 1.35) : m.Value;
                if (canon.CollectMote(m.Id)) feed.Add("能量孢 +" + hoverGain.ToString("0") + " 能量");
                continue;
            }
            float pulse = .5f + .5f * (float)Math.Sin(canon.Time * 4.5 + m.Phase);
            Circle(mx, my, 20f + pulse * 4f, new Color(.57f, .93f, .50f, .12f + pulse * .08f));
            Circle(mx, my, 11f + pulse, new Color(.66f, .96f, .55f, .95f));
            GUI.Label(new Rect(mx - 14f, my - 14f, 28f, 24f), "✦",
                Center(Sized(GglfUi.Label, 16), new Color(.04f, .20f, .08f, 1f)));
            if (GUI.Button(moteHover, "", GUIStyle.none))
            {
                double gain = (canon.FactionId == "plant" || canon.FactionId == "chaos")
                    ? Math.Round(m.Value * 1.35) : m.Value;
                if (canon.CollectMote(m.Id)) feed.Add("能量孢 +" + gain.ToString("0") + " 能量");
            }
        }
        foreach (var f in canonFloaters)
        {
            float rise = Mathf.Clamp01(1f - f.Life / f.MaxLife);
            float fx = boardCx + (float)(f.Col - f.Row) * cellW * 0.5f;
            float fy = topY + (float)(f.Row + f.Col + 1) * cellH * 0.5f - 30f - rise * 24f;
            float fade = Mathf.Clamp01(f.Life / .3f);
            var style = Center(Bold(Sized(GglfUi.Small, 14)),
                f.Heal ? new Color(.58f, .94f, .55f, fade) : new Color(.96f, .46f, .35f, fade));
            GUI.Label(new Rect(fx - 40f, fy, 80f, 22f),
                (f.Heal ? "+" : "-") + Mathf.Max(1, Mathf.RoundToInt((float)f.Amount)).ToString(), style);
        }
    }

    private void HandleCanonicalCellClick(int row, int col)
    {
        if (paused || showHelp || !CanonPlaying(canon.Phase)) return;
        if (TryCollectMoteAt(row, col)) return;
        if (canonRecallMode)
        {
            var unit = canon.UnitAtCell(row, col);
            if (unit == null) { feed.Add("请选择场上的单位回收。"); GglfAudio.Play("deny"); return; }
            if (canon.BenchUnit(unit.Id))
            {
                feed.Add(unit.Def.Name + " 进入备战席。点击目标格可重新部署。");
                canonBenchUnitId = unit.Id;
                canonInspected = null;
                canonRecallMode = false;
            }
            else { feed.Add(canon.LastError); GglfAudio.Play("deny"); }
            return;
        }
        if (canonBenchUnitId >= 0)
        {
            if (canon.TryDeployBench(canonBenchUnitId, row, col))
            {
                var benched = canon.UnitAtCell(row, col);
                feed.Add("重新部署 " + (benched != null ? benched.Def.Name : "单位") + " @ " + (row + 1) + "," + (col + 1));
                canonBenchUnitId = -1;
                canonInspected = benched;
            }
            else { feed.Add(canon.LastError); GglfAudio.Play("deny"); }
            return;
        }
        if (!string.IsNullOrEmpty(canonPendingMod))
        {
            bool ok = canon.TryEquip(canonPendingMod, row, col);
            if (ok)
            {
                feed.Add("安装 " + GameData.Mod(canonPendingMod).Name + " @ " + (row + 1) + "," + (col + 1));
                canonPendingMod = null;
            }
            else { feed.Add(canon.LastError); GglfAudio.Play("deny"); }
            canonInspected = canon.UnitAtCell(row, col);
            return;
        }
        if (canonCardArmed && !string.IsNullOrEmpty(canonSelectedCard))
        {
            var verdict = canon.CanPlay(canonSelectedCard, row, col);
            if (verdict.Ok)
            {
                canon.PlayCard(canonSelectedCard, row, col);
                feed.Add("部署 " + verdict.Def.Name + " @ " + (row + 1) + "," + (col + 1));
                canonInspected = canon.UnitAtCell(row, col);
            }
            else { feed.Add(verdict.Reason); GglfAudio.Play("deny"); }
            return;
        }
        var u = canon.UnitAtCell(row, col);
        if (u != null) { canonInspected = u; GglfAudio.Play("select"); return; }
        if (canonInspected != null && canonInspected.Alive && canonInspected.Def.MoveSpeed > 0)
        {
            if (canon.OrderUnitMove(canonInspected.Id, row, col))
                feed.Add("移动指令 · " + canonInspected.Def.Name + " 正在赶往目标格。");
            else { feed.Add(canon.LastError); GglfAudio.Play("deny"); }
            return;
        }
        if (canon.TryExciseCorpseAt(row, col)) { feed.Add("切除残骸 @ " + (row + 1) + "," + (col + 1)); canonInspected = null; }
    }

    private bool TryCollectMoteAt(int row, int col)
    {
        for (int i = 0; i < canon.Motes.Count; i++)
        {
            var m = canon.Motes[i];
            if (m.Row != row || Math.Abs(m.ColF - col) > .78) continue;
            double gain = (canon.FactionId == "plant" || canon.FactionId == "chaos")
                ? Math.Round(m.Value * 1.35) : m.Value;
            if (canon.CollectMote(m.Id))
            {
                feed.Add("能量孢 +" + gain.ToString("0") + " 能量");
                return true;
            }
        }
        return false;
    }

    private void DrawCanonicalRail(float W, float H)
    {
        float rx = W - 292f, rw = 276f, ry = 74f;
        GglfUi.Box(new Rect(rx, ry, rw, H - ry - 16), GglfUi.Panel, GglfUi.Line);
        GUI.Label(new Rect(rx + 12, ry + 8, rw - 20, 20), "卡牌库  CARD LIBRARY", Bold(GglfUi.Label));
        float y = ry + 34f;
        string[] chaosTabs = { "plant", "human", "third", "chaos" };
        string[] chaosTabNames = { "共生", "方舟", "观测", "混沌" };
        if (canon.FactionId == "chaos")
        {
            for (int i = 0; i < 4; i++)
            {
                var tab = new Rect(rx + 8 + i * ((rw - 16f) / 4f), y, (rw - 22f) / 4f, 25f);
                bool active = canonLibraryTab == i;
                GglfUi.Box(tab, active ? GglfUi.Panel2 : GglfUi.Panel,
                    active ? GglfUi.FactionColor(i) : GglfUi.Line);
                GUI.Label(tab, chaosTabNames[i], Center(GglfUi.Small, active ? GglfUi.Text : GglfUi.Dim));
                if (GUI.Button(tab, "", GUIStyle.none))
                {
                    canonLibraryTab = i;
                    canonCardArmed = false; canonPendingMod = null;
                    canonRecallMode = false; canonBenchUnitId = -1;
                    GglfAudio.Play("select");
                }
            }
            y += 30f;
        }
        int shown = 0;
        float tileW = (rw - 22f) / 2f;
        foreach (var slot in canon.Cards)
        {
            var def = slot.Def;
            if (canon.FactionId == "chaos" && def.Faction != chaosTabs[canonLibraryTab]) continue;
            bool avail = canon.AvailabilityReason(def) == "";
            bool sel = canonCardArmed && canonSelectedCard == def.Id;
            var rect = new Rect(rx + 8 + (shown % 2) * (tileW + 6f), y, tileW, 55);
            Color faction = GglfUi.FactionColor(FactionIndex(def.Faction));
            GglfUi.Box(rect, sel ? GglfUi.Panel2 : GglfUi.Panel, sel ? faction : GglfUi.Line);
            DrawGlyphIcon("g:" + def.Glyph, new Rect(rect.x + 5, rect.y + 5, 27, 27),
                Color.Lerp(GglfUi.FactionColor(FactionIndex(def.Faction)), Color.white, avail ? .5f : .05f));
            GUI.Label(new Rect(rect.x + 36, rect.y + 3, rect.width - 40, 20), def.Name, avail ? GglfUi.Label : GglfUi.DimS);
            string cd = slot.Cooldown > 0.05 ? "  CD " + slot.Cooldown.ToString("0.0") : "";
            GUI.Label(new Rect(rect.x + 36, rect.y + 24, rect.width - 40, 18),
                canon.EffectiveCost(def).ToString("0") + "  " + cd, GglfUi.Small);
            GUI.Label(new Rect(rect.x + 5, rect.y + 35, rect.width - 10, 18),
                CanonShort(def.Id), Center(GglfUi.Small, GglfUi.Dim));
            if (GUI.Button(rect, "", GUIStyle.none))
            {
                canonSelectedCard = def.Id; canonCardArmed = true; canonPendingMod = null;
                canonRecallMode = false; canonBenchUnitId = -1;
                canonInspected = null;
                GglfAudio.Play("select");
            }
            shown++;
            if (shown % 2 == 0) y += 58f;
        }
        if (shown % 2 == 1) y += 58f;
        y += 6f;
        GUI.Label(new Rect(rx + 12, y, rw - 20, 20), "改造零件  GEARS · " + canon.Warehouse.Count, Bold(GglfUi.Label));
        y += 25f;
        int index = 0;
        foreach (var pair in GameData.Mods)
        {
            int count = 0;
            foreach (var id in canon.Warehouse) if (id == pair.Key) count++;
            bool sel = canonPendingMod == pair.Key;
            float cw = (rw - 26f) * .5f;
            var rect = new Rect(rx + 8 + (index % 2) * (cw + 8), y + (index / 2) * 30, cw, 26);
            GglfUi.Box(rect, sel ? GglfUi.Panel2 : GglfUi.Panel, sel ? GglfUi.Chaos : (count > 0 ? GglfUi.Line : new Color(.10f,.13f,.15f)));
            GUI.Label(rect, pair.Value.Name + " " + pair.Value.Slot + "  " + count, Center(GglfUi.Small, count > 0 ? GglfUi.Text : GglfUi.Dim));
            if (count > 0 && GUI.Button(rect, "", GUIStyle.none))
            {
                canonPendingMod = pair.Key; canonCardArmed = false;
                canonRecallMode = false; canonBenchUnitId = -1;
                feed.Add("选择改造 " + pair.Value.Name + "，点击单位安装。");
                GglfAudio.Play("select");
            }
            index++;
        }
        y += 100f;
        GUI.Label(new Rect(rx + 12, y, rw - 24, 58),
            FactionNames[(int)mode] + " · Canonical 规则\n右键取消预选 · Space 暂停 · F 切速 · M 静音\nEnter 提前开战 · 1–6 选卡", GglfUi.Small);

    }

    private void DrawCanonicalFeed(float W, float H)
    {
        float width = canon.Rows >= 9 ? 146f : 248f;
        var r = new Rect(20, 136, width, 122);
        GglfUi.Box(r, new Color(.045f, .08f, .06f, .88f), GglfUi.Line);
        int show = width < 200f ? 3 : 4;
        int start = Math.Max(0, feed.Count - show);
        for (int i = start; i < feed.Count; i++)
            GUI.Label(new Rect(r.x + 8, r.y + 5 + (i - start) * 27, r.width - 16, 27), feed[i], GglfUi.Small);
    }

    private void DrawCanonicalBench(float W, float H)
    {
        float x = 30f, top = H - 140f;
        GUI.Label(new Rect(x, top, 300, 20),
            "备战席  BENCH · " + canon.Bench.Count + "/" + canon.BenchCap, Bold(GglfUi.Label));
        var recall = new Rect(x + 540, top - 1, 64, 23);
        GglfUi.Box(recall, canonRecallMode ? GglfUi.Panel2 : GglfUi.Panel,
            canonRecallMode ? GglfUi.Chaos : GglfUi.Line);
        if (GUI.Button(recall, "回收", GglfUi.Ghost))
        {
            canonRecallMode = !canonRecallMode;
            canonCardArmed = false; canonPendingMod = null; canonBenchUnitId = -1;
            if (canonRecallMode) feed.Add("选择场上单位回收到备战席。右键取消。");
            GglfAudio.Play("select");
        }
        for (int i = 0; i < canon.BenchCap; i++)
        {
            var slotRect = new Rect(x + i * 106f, top + 24f, 100f, 64f);
            if (i < canon.Bench.Count)
            {
                var b = canon.Bench[i];
                bool sel = canonBenchUnitId == b.Id;
                GglfUi.Box(slotRect, sel ? GglfUi.Panel2 : GglfUi.Panel,
                    sel ? GglfUi.Human : GglfUi.Line);
                Color fc = GglfUi.FactionColor(FactionIndex(b.Def.Faction));
                Circle(slotRect.x + 29, slotRect.y + 32, 35, new Color(fc.r, fc.g, fc.b, .55f));
                Circle(slotRect.x + 29, slotRect.y + 32, 30, new Color(fc.r * .32f, fc.g * .32f, fc.b * .32f, .98f));
                DrawGlyphIcon("g:" + b.Def.Glyph, new Rect(slotRect.x + 17, slotRect.y + 20, 24, 24),
                    Color.Lerp(fc, Color.white, .55f));
                GUI.Label(new Rect(slotRect.x + 48, slotRect.y + 7, 48, 50),
                    CanonShort(b.CardId) + "\n" + b.Hp.ToString("0"), GglfUi.Small);
                if (GUI.Button(slotRect, "", GUIStyle.none))
                {
                    canonBenchUnitId = b.Id; canonCardArmed = false; canonPendingMod = null; canonRecallMode = false;
                    GglfAudio.Play("select");
                }
            }
            else
            {
                GglfUi.Box(slotRect, new Color(.055f, .08f, .07f, .88f), GglfUi.Line);
                GUI.Label(slotRect, "0" + (i + 1), Center(GglfUi.Small, GglfUi.Dim));
            }
        }
    }

    private void DrawCanonicalSignals(float W, float H)
    {
        var r = new Rect(W - 676, H - 168, 330, 104);
        GglfUi.Box(r, new Color(.04f, .07f, .055f, .93f), GglfUi.Line);
        int alive = 0;
        foreach (var e in canon.Enemies) if (e.Alive) alive++;
        bool prep = canon.Phase == SimPhase.Prep;
        GUI.Label(new Rect(r.x + 14, r.y + 8, 150, 18), prep ? "布防窗口" : "入夜中", GglfUi.Small);
        GUI.Label(new Rect(r.x + 150, r.y + 8, 166, 18), "HOSTILE SIGNALS", Center(GglfUi.Small, GglfUi.Dim));
        GUI.Label(new Rect(r.x + 14, r.y + 26, 100, 42), alive.ToString("00"), Bold(Sized(GglfUi.H2, 30)));
        string waveName = "无尽回响 " + canon.ActiveWaveId;
        if (!canon.Endless)
            waveName = GameData.Waves[Math.Min(canon.WaveIndex, GameData.Waves.Length - 1)].Name;
        string note = "第 " + canon.ActiveWaveId + " 波 · " + waveName + "\n"
            + (prep ? "下一波倒计时 " + canon.PrepRemaining.ToString("0.0") + "s" : "场上敌人 " + alive)
            + " · 灰腐 " + canon.PrionTotal + " 格 · 核心 " + canon.Core.ToString("0") + "/" + canon.CoreMax.ToString("0");
        GUI.Label(new Rect(r.x + 100, r.y + 30, r.width - 114, 58), note, GglfUi.Small);
    }

    private void DrawCanonicalInspector(float W, float H)
    {
        var u = canonInspected;
        bool curve = u.Ability == "obs_curvature";
        var r = new Rect(W - 676, 166f, 330, curve ? 332f : 288f);
        GglfUi.Box(r, new Color(.04f, .067f, .055f, .97f), GglfUi.Line);
        Color fc = GglfUi.FactionColor(FactionIndex(u.Def.Faction));
        Circle(r.x + 42, r.y + 42, 56, new Color(fc.r, fc.g, fc.b, .55f));
        Circle(r.x + 42, r.y + 42, 48, new Color(fc.r * .32f, fc.g * .32f, fc.b * .32f, .98f));
        DrawGlyphIcon("g:" + u.Def.Glyph, new Rect(r.x + 24, r.y + 24, 36, 36), Color.Lerp(fc, Color.white, .55f));
        GUI.Label(new Rect(r.x + 80, r.y + 10, r.width - 110, 18), "部署单位 / DEPLOYED", GglfUi.Small);
        GUI.Label(new Rect(r.x + 80, r.y + 28, r.width - 110, 28), u.Def.Name, Bold(GglfUi.Label));
        if (GUI.Button(new Rect(r.xMax - 34, r.y + 8, 26, 26), "×", GglfUi.Ghost))
        {
            canonInspected = null;
            return;
        }
        GUI.Label(new Rect(r.x + 80, r.y + 55, r.width - 110, 18),
            "共生 " + u.SynergyLevel + "   强化 E " + u.Level, GglfUi.Small);
        float y = r.y + 82f;
        DrawUnitBar(r.x + 16, y, r.width - 32, "HP", u.Hp, u.MaxHp, fc); y += 23f;
        DrawUnitBar(r.x + 16, y, r.width - 32, "SHIELD", u.ShieldHp, Math.Max(u.ShieldMax, u.ShieldHp), new Color(.40f, .72f, .90f)); y += 23f;
        DrawUnitBar(r.x + 16, y, r.width - 32, "STABILITY", u.Stability, 100, GglfUi.Chaos); y += 28f;
        string mods = (string.IsNullOrEmpty(u.ModG) ? "—" : GameData.Mod(u.ModG).Name)
            + " / " + (string.IsNullOrEmpty(u.ModM) ? "—" : GameData.Mod(u.ModM).Name);
        GUI.Label(new Rect(r.x + 16, y, r.width - 32, 18), "改造  " + mods, GglfUi.Small); y += 20f;
        GUI.Label(new Rect(r.x + 16, y, r.width - 32, 18),
            "攻击 " + u.Damage.ToString("0") + "   间隔 " + u.Interval.ToString("0.00") + "s   击 " + u.Range.ToString("0.0"), GglfUi.Small); y += 22f;
        var descStyle = new GUIStyle(GglfUi.Small) { wordWrap = true };
        float descBottom = r.yMax - (curve ? 90f : 48f);
        GUI.Label(new Rect(r.x + 16, y, r.width - 32, descBottom - y), u.Def.Desc ?? "", descStyle);
        if (curve)
        {
            double max = u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16;
            var slider = new Rect(r.x + 16, r.yMax - 86f, r.width - 100, 18);
            float value = GUI.HorizontalSlider(slider, (float)u.CurveDrain, 0f, (float)max);
            if (Math.Abs(value - u.CurveDrain) > 0.01f && canon.SetCurvatureDrain(u.Id, value))
                feed.Add("曲率耗能 " + u.CurveDrain.ToString("0") + "/s，全卡冷却缩减 "
                    + Math.Min(80, (int)(u.CurveDrain * 5)).ToString() + "%");
            GUI.Label(new Rect(r.x + r.width - 82, r.yMax - 86f, 68, 18),
                "曲率 " + u.CurveDrain.ToString("0") + "/" + max.ToString("0"), GglfUi.Small);
        }
        var bench = new Rect(r.x + 16, r.yMax - 36f, r.width - 32, 27f);
        GglfUi.Box(bench, GglfUi.Panel, GglfUi.Line);
        if (GUI.Button(bench, "进入备战席", GglfUi.Ghost))
        {
            if (canon.BenchUnit(u.Id))
            {
                canonBenchUnitId = u.Id; canonCardArmed = false; canonPendingMod = null; canonInspected = null;
                feed.Add(u.Def.Name + " 进入备战席。");
            }
            else feed.Add(canon.LastError);
        }
    }

    private void DrawUnitBar(float x, float y, float width, string label, double value, double max, Color color)
    {
        GUI.Label(new Rect(x, y - 1, 66, 18), label, GglfUi.Small);
        var bar = new Rect(x + 66, y + 5, width - 66 - 54, 5);
        float frac = Mathf.Clamp01((float)(max > 0 ? value / max : 0));
        GglfUi.Fill(bar, new Color(.07f, .11f, .11f, .95f));
        GglfUi.Fill(new Rect(bar.x, bar.y, bar.width * frac, bar.height), color);
        GUI.Label(new Rect(x + width - 50, y - 1, 50, 18),
            Math.Round(value).ToString("0") + "/" + Math.Round(max).ToString("0"),
            Center(GglfUi.Small, GglfUi.Dim));
    }

    private void DrawCanonicalEnd(float W, float H)
    {
        GglfUi.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, .68f));
        var r = new Rect(W / 2 - 320, H / 2 - 205, 640, 410);
        bool won = canon.Phase == SimPhase.Won;
        GglfUi.Box(r, GglfUi.Panel, won ? GglfUi.Plant : GglfUi.Danger);
        GUI.Label(new Rect(r.x + 32, r.y + 24, 560, 44), won ? "✓" : "✕", Colored(Sized(GglfUi.H1, 40), won ? GglfUi.Plant : GglfUi.Danger));
        GUI.Label(new Rect(r.x + 32, r.y + 74, 560, 16), won ? "SECTOR SECURED" : "SECTOR LOST", GglfUi.Small);
        GUI.Label(new Rect(r.x + 32, r.y + 94, 560, 38), won ? "草坪守住了" : "核心失守", GglfUi.H2);
        GUI.Label(new Rect(r.x + 32, r.y + 142, 576, 120),
            FactionNames[(int)mode] + " · 第 " + canon.ActiveWaveId + " 波 · 已清除 " + canon.ClearedWave
            + " 波\n得分 " + canon.Score + " · 最佳 " + Math.Max(TitleProgress.Best(canon.FactionId), canon.Score)
            + "\n击杀 " + canon.StatKills + "（精英 " + canon.StatElites + "） · 继承 " + canon.StatInherited
            + " · 漏怪 " + canon.StatLeaks
            + "\n安装改造 " + canon.StatModsInstalled + " · 清除灰腐 " + canon.StatPrionsCleared
            + " · 核心 " + canon.Core.ToString("0") + "/" + canon.CoreMax.ToString("0")
            + "\n能量收集 " + canon.StatEnergyCollected + " · 削弱 " + canon.StatWeakened
            + " · 零件 " + canon.StatPartsCollected + " · 清藤 " + canon.StatVinesPurged, GglfUi.Label);
        var again = new Rect(r.x + 32, r.yMax - 66, 220, 44);
        GglfUi.Fill(again, GglfUi.Plant);
        if (GUI.Button(again, "再守一次  ↻", GglfUi.Primary)) StartCanonicalGame(mode);
        var change = new Rect(r.x + 268, r.yMax - 66, 220, 44);
        GglfUi.Box(change, GglfUi.Panel, GglfUi.Line);
        if (GUI.Button(change, "更换起点", GglfUi.Ghost)) onTitle = true;
    }
}
