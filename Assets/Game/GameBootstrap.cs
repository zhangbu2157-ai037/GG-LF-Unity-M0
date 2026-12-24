using System;
using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

// 唯一入口（Canonical 重构版）：CanonicalSimulation 为唯一模拟核心。
// 本类负责状态/命令转发、模拟推进、存档/音频、3D 模型同步与战场标签层；
// 全部界面在 ToolkitUi（原生 UI Toolkit）。旧 M1 Simulation 已删除。
public sealed class GameBootstrap : MonoBehaviour
{
    public CanonicalSimulation Sim { get; private set; }
    public int ModeIndex { get; private set; }
    public bool OnTitle { get; private set; } = true;
    public bool ShowHelp { get; private set; }
    public bool Paused { get; private set; }
    public int Speed { get; private set; } = 1;
    public string SelectedCardId { get; private set; }
    public string SelectedModId { get; private set; }
    public bool RecallMode { get; private set; }
    public int BenchSelectedId { get; private set; } = -1;
    public CanonicalUnit Inspected { get; private set; }
    public string CoachText { get { return feed.Count > 0 ? feed[feed.Count - 1] : "选择右侧一张卡，再点击草坪空格部署。"; } }

    public static readonly string[] FactionIds = { "plant", "human", "third", "chaos" };
    public static readonly string[] FactionNames = { "共生协议", "方舟协议", "观测协议", "混沌协议" };
    public static readonly string[] FactionTags = { "SYMBIOSIS ACCORD", "ARKFALL ACCORD", "OBSERVER ACCORD", "CHAOS ACCORD" };
    public static readonly string[] FactionStyle = { "群落共生 · 藤网资源", "全局强化 · 腐败隔离", "观测网络 · 引力扭曲", "无尽防守 · 三系混编" };
    public static readonly string[] FactionTagline = {
        "让根须记住每一寸被啃过的草坪。", "方舟已经坠毁，阵地不能再丢。",
        "观测本身，就是对灾变的一次干预。", "当三条协议被同时写进同一片草坪。" };
    public static readonly string[] FactionBrief = {
        "共生单位相邻会提高共生等级；光合增幅器负责把草坪变成能量。",
        "电能增幅器提供全局强化等级 E；隔离与护盾把灰腐格变成可守的阵地。",
        "观测节点编织光束网络，标记与引力牵引敌人的走位。",
        "三系卡牌同时开放，地图扩张、波次无尽，每一波都更重。" };

    private float acc, uiTimer, modelTimer, saveTimer;
    private ToolkitUi ui;
    private GameObject modelRoot;
    private bool resultRecorded;
    private readonly List<string> feed = new List<string>();
    private readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

    private void Start()
    {
        if (Camera.main == null)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.027f, 0.039f, 0.043f);
            camGo.transform.position = new Vector3(0f, 0f, -10f);
        }
        GglfAudio.Init(gameObject);
        NewGame(0);
        OnTitle = true;
        ui = gameObject.AddComponent<ToolkitUi>();
        ui.Init(this);
    }

    private void NewGame(int modeIndex)
    {
        ModeIndex = modeIndex;
        Sim = new CanonicalSimulation(FactionIds[modeIndex],
            (uint)(12345 + Environment.TickCount % 100000));
        SelectedCardId = Sim.Cards.Count > 0 ? Sim.Cards[0].DefId : null;
        SelectedModId = null; RecallMode = false; BenchSelectedId = -1; Inspected = null;
        Paused = false; ShowHelp = false; Speed = 1; acc = 0f; resultRecorded = false;
        feed.Clear();
        feed.Add(FactionNames[modeIndex] + " · 选卡后点击草坪部署，布防结束后开始波次。");
        CanonicalSaveSystem.Clear(TitleProgress.CurrentSlot);
    }

    public void SelectTitleMode(int i) { ModeIndex = i; if (ui != null) ui.Refresh(); }
    public void StartFromTitle() { NewGame(ModeIndex); OnTitle = false; ui.Refresh(); }
    public void BackToTitle() { OnTitle = true; Paused = false; ShowHelp = false; ui.Refresh(); }
    public void Restart() { NewGame(ModeIndex); OnTitle = false; ui.Refresh(); }
    public void TogglePause() { Paused = !Paused; ui.Refresh(); }
    public void CycleSpeed() { Speed = Speed >= 8 ? 1 : Speed * 2; ui.Refresh(); }
    public void SetHelp(bool show) { ShowHelp = show; ui.Refresh(); }
    public void SelectCard(string id) { SelectedCardId = id; SelectedModId = null; RecallMode = false; BenchSelectedId = -1; ui.Refresh(); }
    public void SelectMod(string id) { SelectedModId = id; RecallMode = false; BenchSelectedId = -1; ui.Refresh(); }
    public void ToggleRecall() { RecallMode = true; SelectedModId = null; BenchSelectedId = -1; ui.Refresh(); }
    public void SelectBench(int unitId) { BenchSelectedId = unitId; RecallMode = false; SelectedModId = null; ui.Refresh(); }
    public void CloseInspector() { Inspected = null; ui.Refresh(); }
    public void StartWaveNow()
    {
        if (Sim.Phase == SimPhase.Prep)
        {
            int bonus = Sim.EarlyStartWave();
            feed.Add("第 " + Sim.ActiveWaveId + " 波开始" + (bonus > 0 ? "，提前布防奖励 " + bonus + " 能量。" : "。"));
        }
        ui.Refresh();
    }

    public void BoardClicked(int col, int row)
    {
        if (OnTitle || Paused || ShowHelp) return;
        if (Sim.Phase == SimPhase.Won || Sim.Phase == SimPhase.Lost) return;
        if (RecallMode)
        {
            if (Sim.RecallUnitAt(row, col)) feed.Add("单位已回收至备战席。");
            else feed.Add("该格没有可回收单位。");
            RecallMode = false;
        }
        else if (BenchSelectedId >= 0)
        {
            if (Sim.TryDeployBench(BenchSelectedId, row, col)) { feed.Add("备战席单位重新部署。"); BenchSelectedId = -1; }
            else feed.Add(Sim.LastError.Length > 0 ? Sim.LastError : "无法在此部署。");
        }
        else if (SelectedModId != null)
        {
            if (Sim.TryEquip(SelectedModId, row, col)) { feed.Add("改造已安装。"); SelectedModId = null; }
            else feed.Add(Sim.LastError.Length > 0 ? Sim.LastError : "无法安装改造。");
        }
        else if (SelectedCardId != null)
        {
            var verdict = Sim.PlayCard(SelectedCardId, row, col);
            if (!verdict.Ok) feed.Add(verdict.Reason.Length > 0 ? verdict.Reason : "无法部署。");
        }
        var u = Sim.UnitAtCell(row, col);
        if (u != null) Inspected = u;
        ui.Refresh();
    }

    public Texture2D IconTexture(string path)
    {
        if (path == null) return null;
        Texture2D t;
        if (!iconCache.TryGetValue(path, out t))
        {
            t = Resources.Load<Texture2D>(path);
            if (t == null) { var s = Resources.Load<Sprite>(path); t = s != null ? s.texture : null; }
            iconCache[path] = t;
        }
        return t;
    }

    // 背景草坪平台透视投影（与背景图梯形对齐，行列数随 Canonical 地图扩张）
    public static Vector2 CellCenter(float colF, int row, int rows, int cols)
    {
        float u = (colF + 0.5f) / cols;
        float v = (row + 0.5f) / rows;
        float vv = v * v * 0.35f + v * 0.65f; // 近行更高
        float topX = Mathf.Lerp(0.303f, 0.708f, u);
        float botX = Mathf.Lerp(0.103f, 0.874f, u);
        float x = Mathf.Lerp(topX, botX, vv) * Screen.width;
        float y = Mathf.Lerp(0.320f, 0.825f, vv) * Screen.height;
        return new Vector2(x, y);
    }

    public static bool ScreenToCell(Vector2 screenPos, int rows, int cols, out int col, out int row)
    {
        col = -1; row = -1;
        float best = float.MaxValue;
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float d = Vector2.Distance(screenPos, CellCenter(c, r, rows, cols));
                if (d < best) { best = d; col = c; row = r; }
            }
        return best < Screen.width * 0.09f;
    }

    private void Update()
    {
        if (Sim == null) return;
        if (!OnTitle && !Paused && !ShowHelp &&
            (Sim.Phase == SimPhase.Prep || Sim.Phase == SimPhase.Wave))
        {
            acc += Time.deltaTime * Speed;
            while (acc >= CanonicalSimulation.DefaultStep)
            {
                Sim.Step();
                acc -= (float)CanonicalSimulation.DefaultStep;
            }
            if (Sim.SoundEvents.Count > 0)
            {
                for (int i = 0; i < Sim.SoundEvents.Count; i++) GglfAudio.Play(Sim.SoundEvents[i]);
                Sim.SoundEvents.Clear();
            }
            saveTimer += Time.deltaTime;
            if (saveTimer > 12f) { saveTimer = 0f; CanonicalSaveSystem.Save(Sim, TitleProgress.CurrentSlot); }
        }
        if ((Sim.Phase == SimPhase.Won || Sim.Phase == SimPhase.Lost) && !resultRecorded && !OnTitle)
        {
            resultRecorded = true;
            string fid = FactionIds[ModeIndex];
            if (Sim.Phase == SimPhase.Won) TitleProgress.RecordWin(fid); else TitleProgress.RecordFail(fid);
            TitleProgress.RecordBest(fid, Sim.Score);
            TitleProgress.RecordWave(fid, Sim.ClearedWave);
            CanonicalSaveSystem.Clear(TitleProgress.CurrentSlot);
            if (ui != null) ui.Refresh();
        }
        modelTimer += Time.deltaTime;
        if (modelTimer > 0.4f) { modelTimer = 0f; SyncModels(); }
        uiTimer += Time.deltaTime;
        if (uiTimer > 0.25f && ui != null) { uiTimer = 0f; ui.Refresh(); }
    }

    private void SyncModels()
    {
        if (modelRoot == null) modelRoot = new GameObject("RuntimeUnitModels");
        for (int i = modelRoot.transform.childCount - 1; i >= 0; i--)
            Destroy(modelRoot.transform.GetChild(i).gameObject);
        var cam = Camera.main;
        if (cam == null || OnTitle) return;
        foreach (var u in Sim.Units)
        {
            if (!u.Alive) continue;
            var pose = u.Hp < u.MaxHp * 0.5 ? UnitModelFactory.Pose.Wounded
                     : u.Cooldown > 0.6 ? UnitModelFactory.Pose.Attack : UnitModelFactory.Pose.Idle;
            var m = UnitModelFactory.Build(u.Def != null ? u.Def.Faction : FactionIds[ModeIndex], pose);
            Place(m, cam, u.Col, u.Row);
        }
        foreach (var e in Sim.Enemies)
        {
            if (!e.Alive) continue;
            var pose = e.Hp < e.MaxHp * 0.5 ? UnitModelFactory.Pose.Wounded
                     : e.AttackCooldown > 0.6 ? UnitModelFactory.Pose.Attack : UnitModelFactory.Pose.Idle;
            var m = UnitModelFactory.Build("enemy", pose);
            Place(m, cam, (float)e.ColF - 0.5f, e.Row);
            m.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }
    }

    private void Place(GameObject m, Camera cam, float colF, int row)
    {
        m.transform.SetParent(modelRoot.transform);
        var c = CellCenter(colF, row, Sim.Rows, Sim.Cols);
        var world = cam.ScreenToWorldPoint(new Vector3(c.x, Screen.height - c.y, 8f));
        m.transform.position = world + Vector3.down * 0.4f;
        float sc = 0.30f + 0.35f * row / Math.Max(1, Sim.Rows - 1);
        m.transform.localScale = Vector3.one * sc;
    }

    private void OnGUI()
    {
        var bg = IconTexture("Art/Background/canyon_wetland");
        if (bg != null) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), bg, ScaleMode.StretchToFill);
        if (OnTitle || Sim == null) return;
        foreach (var u in Sim.Units)
        {
            if (!u.Alive) continue;
            var c = CellCenter(u.Col, u.Row, Sim.Rows, Sim.Cols);
            DrawLabel(c, u.Def != null ? u.Def.Name : u.CardId, (float)(u.Hp / Math.Max(1, u.MaxHp)));
        }
        foreach (var e in Sim.Enemies)
        {
            if (!e.Alive) continue;
            var c = CellCenter((float)e.ColF - 0.5f, e.Row, Sim.Rows, Sim.Cols);
            DrawLabel(c, e.Def != null ? e.Def.Name : e.TypeId, (float)(e.Hp / Math.Max(1, e.MaxHp)));
        }
    }

    private void DrawLabel(Vector2 center, string text, float hpFrac)
    {
        var rect = new Rect(center.x - 34, center.y - 34, 68, 16);
        GUI.Label(rect, text);
        FillRect(new Rect(center.x - 26, center.y - 18, 52, 5), new Color(0f, 0f, 0f, 0.55f));
        FillRect(new Rect(center.x - 26, center.y - 18, 52 * Mathf.Clamp01(hpFrac), 5),
            hpFrac > 0.5f ? new Color(0.37f, 0.82f, 0.48f) : new Color(0.88f, 0.35f, 0.31f));
    }

    private Texture2D fillTex;
    private void FillRect(Rect r, Color c)
    {
        if (fillTex == null) { fillTex = new Texture2D(1, 1); fillTex.SetPixel(0, 0, Color.white); fillTex.Apply(); }
        var prev = GUI.color; GUI.color = c;
        GUI.DrawTexture(r, fillTex);
        GUI.color = prev;
    }
}
