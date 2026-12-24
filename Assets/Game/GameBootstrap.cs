using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;

// 表现层入口（UI Toolkit 版）：模拟推进 + 3D 模型同步 + 战场标签层。
// 全部界面在 ToolkitUi（原生 UI Toolkit，移动端可支持）；本类只保留
// 状态与命令转发，模拟命令接口不变。OnGUI 只画背景与单位/敌人标签，
// 不接收点击——战场点击由 ToolkitUi 的透明层捕获并换算格子。
public sealed partial class GameBootstrap : MonoBehaviour
{
    public Simulation Sim { get; private set; }
    public ProtocolMode Mode { get; private set; } = ProtocolMode.Symbiosis;
    public CardId Selected { get; private set; } = CardId.Sprout;
    public int SelectedMod { get; private set; } = -1;
    public bool RecallMode { get; private set; }
    public bool OnTitle { get; private set; } = true;
    public bool ShowHelp { get; private set; }
    public bool Paused { get; private set; }
    public int Speed { get; private set; } = 1;
    public int TitleMode { get; private set; }
    public Unit Inspected { get; private set; }
    public string CoachText
    {
        get { return feed.Count > 0 ? feed[feed.Count - 1] : "选择右侧一张卡，再点击草坪空格部署单位。冷却中的卡也可以先预选。"; }
    }

    // 与工程内 GameBootstrap.Canonical/Codex 分部类的兼容别名
    private Simulation sim { get { return Sim; } set { Sim = value; } }
    private ProtocolMode mode { get { return Mode; } set { Mode = value; } }
    private int speed { get { return Speed; } set { Speed = value; } }
    private bool paused { get { return Paused; } set { Paused = value; } }
    private bool showHelp { get { return ShowHelp; } set { ShowHelp = value; } }
    private bool onTitle { get { return OnTitle; } set { OnTitle = value; } }
    private int selectedMod { get { return SelectedMod; } set { SelectedMod = value; } }
    private bool recallMode { get { return RecallMode; } set { RecallMode = value; } }
    private CardId selected { get { return Selected; } set { Selected = value; } }
    private float acc;
    private int unlockedWave = 1;
    private ToolkitUi ui;
    private float uiTimer;
    private readonly List<string> feed = new List<string>();
    private readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

    private static readonly Dictionary<CardId, string> Names = new Dictionary<CardId, string>
    {
        { CardId.SymAmp, "光合增幅器" }, { CardId.Sprout, "芽孢射手" }, { CardId.WoodWall, "实木壁垒" },
        { CardId.PurgeSpore, "净化粉末" }, { CardId.VineWeaver, "藤网编织者" },
        { CardId.OilWell, "石油矿井" }, { CardId.Infantry, "动员步兵" }, { CardId.Sniper, "狙击手" },
        { CardId.ElecAmp, "电能增幅器" }, { CardId.ShieldTroop, "电磁护盾兵" },
        { CardId.SpaceAcc, "空间蓄能器" }, { CardId.Marker, "标记观察者" },
        { CardId.Frequency, "频域观察者" }, { CardId.PhaseAnchor, "相位锚" }, { CardId.ObsNode, "观测节点(门)" }, { CardId.SpaceObserver, "空间观察者" },
    };
    private static readonly Dictionary<CardId, string> Short = new Dictionary<CardId, string>
    {
        { CardId.SymAmp, "增幅" }, { CardId.Sprout, "芽孢" }, { CardId.WoodWall, "壁垒" },
        { CardId.PurgeSpore, "净化" }, { CardId.VineWeaver, "藤网" },
        { CardId.OilWell, "矿井" }, { CardId.Infantry, "步兵" }, { CardId.Sniper, "狙击" },
        { CardId.ElecAmp, "电增" }, { CardId.ShieldTroop, "护盾" },
        { CardId.SpaceAcc, "蓄能" }, { CardId.Marker, "标记" },
        { CardId.Frequency, "频域" }, { CardId.PhaseAnchor, "相锚" }, { CardId.ObsNode, "节点" }, { CardId.SpaceObserver, "空间" },
    };
    public static string CardName(CardId c) { string s; return Names.TryGetValue(c, out s) ? s : c.ToString(); }
    public static string CardShort(CardId c) { string s; return Short.TryGetValue(c, out s) ? s : c.ToString(); }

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

    private void Start()
    {
        if (Camera.main == null)
        {
            var camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }
        unlockedWave = PlayerPrefs.GetInt("gg_m0_unlocked", 1);
        NewGame(Mode);
        ui = gameObject.AddComponent<ToolkitUi>();
        ui.Init(this);
    }

    private void NewGame(ProtocolMode m)
    {
        Mode = m;
        Sim = new Simulation((uint)(12345 + System.Environment.TickCount % 100000), m);
        foreach (CardId c in System.Enum.GetValues(typeof(CardId)))
            if (Simulation.CardInMode(m, c) && c != CardId.PurgeSpore) { Selected = c; break; }
        SelectedMod = -1; RecallMode = false; Inspected = null; Paused = false;
    }

    // ---------- ToolkitUi 回调 ----------
    public void SelectTitleMode(int i) { TitleMode = i; ui.Refresh(); }
    public void StartFromTitle()
    {
        OnTitle = false;
        NewGame((ProtocolMode)TitleMode);
        feed.Clear();
        feed.Add("选择右侧一张卡，再点击草坪空格部署单位。");
        ui.Refresh();
    }
    public void BackToTitle() { OnTitle = true; Paused = false; ShowHelp = false; ui.Refresh(); }
    public void Restart() { NewGame(Mode); ui.Refresh(); }
    public void TogglePause() { Paused = !Paused; ui.Refresh(); }
    public void CycleSpeed() { Speed = Speed >= 8 ? 1 : Speed * 2; ui.Refresh(); }
    public void SetHelp(bool show) { ShowHelp = show; ui.Refresh(); }
    public void SelectCard(CardId c) { Selected = c; SelectedMod = -1; RecallMode = false; ui.Refresh(); }
    public void SelectMod(int i) { SelectedMod = i; RecallMode = false; ui.Refresh(); }
    public void ToggleRecall() { RecallMode = true; SelectedMod = -1; ui.Refresh(); }
    public void CloseInspector() { Inspected = null; ui.Refresh(); }

    public void BoardClicked(int col, int row)
    {
        var u = Sim.UnitAt(col, row);
        if (u != null) Inspected = u;
        if (RecallMode) Sim.Apply(Command.Recall(Sim.Tick, col, row));
        else if (SelectedMod >= 0) Sim.Apply(Command.Equip(Sim.Tick, SelectedMod, col, row));
        else if (Sim.Apply(Command.Deploy(Sim.Tick, Selected, col, row)))
            feed.Add("部署 " + CardName(Selected) + " @ " + (col + 1) + "," + (row + 1));
        ui.Refresh();
    }

    public Texture2D IconTexture(string path)
    {
        if (path == null) return null;
        Texture2D t;
        if (!iconCache.TryGetValue(path, out t))
        {
            t = Resources.Load<Texture2D>(path);
            if (t == null) { var sprite = Resources.Load<Sprite>(path); t = sprite != null ? sprite.texture : null; }
            iconCache[path] = t;
        }
        return t;
    }

    // ---------- 模拟推进与模型同步 ----------
    private GameObject modelRoot;
    private float modelTimer;
    private void SyncModels()
    {
        if (modelRoot == null) modelRoot = new GameObject("RuntimeUnitModels");
        for (int i = modelRoot.transform.childCount - 1; i >= 0; i--)
            Destroy(modelRoot.transform.GetChild(i).gameObject);
        var cam = Camera.main; if (cam == null) return;
        float[] rowEdge = { 0.320f, 0.385f, 0.455f, 0.535f, 0.635f, 0.825f };
        System.Func<float, int, Vector3> World = (u, r) =>
        {
            float v = (rowEdge[r] + rowEdge[r + 1]) * 0.5f;
            float vv = (v - 0.320f) / 0.505f;
            float x = Mathf.Lerp(Mathf.Lerp(0.303f, 0.708f, u), Mathf.Lerp(0.103f, 0.874f, u), vv);
            return cam.ViewportToWorldPoint(new Vector3(x, 1f - v, 8f));
        };
        foreach (var u in Sim.Units)
        {
            if (!u.Alive) continue;
            var pose = u.Hp < u.MaxHp * 0.5 ? UnitModelFactory.Pose.Wounded
                     : u.CooldownLeft > 0.6 ? UnitModelFactory.Pose.Attack : UnitModelFactory.Pose.Idle;
            var m = UnitModelFactory.Build(u.Card, pose);
            m.transform.SetParent(modelRoot.transform);
            m.transform.position = World((u.Col + 0.5f) / Simulation.Cols, u.Row) + Vector3.down * 0.45f;
            float sc = 0.32f + 0.1f * u.Row; m.transform.localScale = Vector3.one * sc;
        }
        foreach (var e in Sim.Enemies)
        {
            if (!e.Alive) continue;
            var pose = e.Hp < e.MaxHp * 0.5 ? UnitModelFactory.Pose.Wounded
                     : e.AttackLeft > 0.6 ? UnitModelFactory.Pose.Attack : UnitModelFactory.Pose.Idle;
            var m = UnitModelFactory.Build(e.Kind, pose);
            m.transform.SetParent(modelRoot.transform);
            m.transform.position = World(Mathf.Clamp01((float)e.X / Simulation.Cols), e.Row) + Vector3.down * 0.45f;
            float sc = 0.32f + 0.1f * e.Row; m.transform.localScale = Vector3.one * sc;
            m.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }
    }

    private void Update()
    {
        modelTimer += Time.deltaTime;
        if (modelTimer > 0.4f) { modelTimer = 0f; SyncModels(); }
        uiTimer += Time.deltaTime;
        if (uiTimer > 0.15f && ui != null) { uiTimer = 0f; ui.Refresh(); }
        if (OnTitle || Paused || ShowHelp) return;
        acc += Time.deltaTime * Speed;
        while (acc >= Simulation.Dt) { Sim.Step(); acc -= (float)Simulation.Dt; }
        if (Sim.Phase == Phase.Won && unlockedWave < 2)
        {
            unlockedWave = 2;
            PlayerPrefs.SetInt("gg_m0_unlocked", unlockedWave);
            PlayerPrefs.Save();
        }
    }

    // ---------- 战场标签层（IMGUI 只画不点）----------
    private GUIStyle labelStyle, smallStyle;
    private Texture2D whiteTex;
    private void OnGUI()
    {
        if (OnTitle) return;
        float W = Screen.width, H = Screen.height;
        var bg = IconTexture("Art/Background/canyon_wetland");
        if (bg != null) GUI.DrawTexture(new Rect(0, 0, W, H), bg, ScaleMode.StretchToFill);
        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label);
            labelStyle.fontSize = 13; labelStyle.alignment = TextAnchor.MiddleCenter;
            labelStyle.normal.textColor = Color.white; labelStyle.wordWrap = true;
            smallStyle = new GUIStyle(labelStyle); smallStyle.fontSize = 11;
            whiteTex = new Texture2D(1, 1); whiteTex.SetPixel(0, 0, Color.white); whiteTex.Apply();
        }

        float[] rowEdge = { 0.320f, 0.385f, 0.455f, 0.535f, 0.635f, 0.825f };
        System.Func<float, float, Vector2> Proj = (u, v) =>
        {
            float topX = Mathf.Lerp(0.303f, 0.708f, u);
            float botX = Mathf.Lerp(0.103f, 0.874f, u);
            return new Vector2(Mathf.Lerp(topX, botX, v) * W, Mathf.Lerp(0.320f, 0.825f, v) * H);
        };
        System.Func<int, int, Vector2> CellCenter = (c, r) =>
        {
            float v = (rowEdge[r] + rowEdge[r + 1]) * 0.5f;
            return Proj((c + 0.5f) / Simulation.Cols, (v - 0.320f) / 0.505f);
        };

        for (int r = 0; r < Simulation.Rows; r++)
            for (int c = 0; c < Simulation.Cols; c++)
            {
                var center = CellCenter(c, r);
                float scale = 0.55f + 0.45f * r / (Simulation.Rows - 1);
                float w = W * 0.085f * scale, h = H * 0.085f * scale;
                var rect = new Rect(center.x - w / 2, center.y - h / 2, w, h);
                var u = Sim.UnitAt(c, r);
                FillRect(rect, new Color(1f, 1f, 1f, u != null ? 0.28f : 0.10f));
                string label = Sim.Grey[c, r] ? "灰腐\n" : "";
                if (u != null)
                {
                    label += CardShort(u.Card) + (u.Phased ? "·虚化" : "") + "\n" + u.Hp.ToString("0")
                        + (u.Shield > 1 ? "+" + u.Shield.ToString("0") : "")
                        + (u.ModG != null ? "\nG" : "") + (u.ModM != null ? " M" : "");
                    // 血条
                    float frac = Mathf.Clamp01((float)(u.Hp / u.MaxHp));
                    FillRect(new Rect(rect.x + 4, rect.yMax - 8, rect.width - 8, 4), new Color(0f, 0f, 0f, 0.6f));
                    FillRect(new Rect(rect.x + 4, rect.yMax - 8, (rect.width - 8) * frac, 4),
                        frac > 0.5f ? ToolkitUi.Plant : ToolkitUi.Danger);
                }
                if (label.Length > 0) GUI.Label(rect, label, labelStyle);
            }

        foreach (var e in Sim.Enemies)
        {
            var ec = CellCenter(Mathf.Clamp((int)e.X, 0, Simulation.Cols - 1), e.Row);
            float frac = (float)e.X - Mathf.Floor((float)e.X);
            var ec2 = CellCenter(Mathf.Clamp((int)e.X + 1, 0, Simulation.Cols - 1), e.Row);
            float x = Mathf.Lerp(ec.x, ec2.x, frac) - 27, y = ec.y - 20;
            var box = new Rect(x, y + 30, 54, 32);
            FillRect(box, new Color(0.05f, 0.05f, 0.06f, 0.85f));
            GUI.Label(box,
                (e.Kind == EnemyKind.Prion ? "朊粒" : e.Kind == EnemyKind.Virus ? "噬脑" : "齿轮")
                + (e.MarkLeft > 0 ? "◎" : "") + (e.StunLeft > 0 ? "眩" : "") + "\n" + e.Hp.ToString("0"),
                smallStyle);
            float hpFrac = Mathf.Clamp01((float)(e.Hp / e.MaxHp));
            FillRect(new Rect(box.x + 3, box.yMax - 6, box.width - 6, 3), new Color(0f, 0f, 0f, 0.6f));
            FillRect(new Rect(box.x + 3, box.yMax - 6, (box.width - 6) * hpFrac, 3), ToolkitUi.Danger);
        }
    }

    private void FillRect(Rect r, Color c)
    {
        var prev = GUI.color; GUI.color = c;
        GUI.DrawTexture(r, whiteTex);
        GUI.color = prev;
    }
}
