using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

// M1 placeholder presentation: IMGUI board. Art assets are redesigned from
// scratch in later milestones (proposal, pending review); this layer never
// mutates simulation state except through commands. Icons resolve through
// ArtMap so art direction can be replaced without touching logic.
public sealed partial class GameBootstrap : MonoBehaviour
{
    private Simulation sim;
    private ProtocolMode mode = ProtocolMode.Symbiosis;
    private CardId selected = CardId.Sprout;
    private bool cardArmed = true;
    private int selectedMod = -1;
    private bool recallMode;
    private float acc;
    private bool onTitle = true, showHelp, paused;
    private int speed = 1, titleMode;
    private Unit inspected;
    private readonly System.Collections.Generic.List<string> feed = new System.Collections.Generic.List<string>();
    private int unlockedWave = 1;
    private readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();
    private const float UiWidth = 1920f, UiHeight = 1080f;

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

    private void Start()
    {
        GglfAudio.Init(gameObject);
        unlockedWave = PlayerPrefs.GetInt("gg_m0_unlocked", 1);
        NewGame(mode);
    }

    private void Awake()
    {
        // IMGUI has no world geometry to clear the backbuffer. A dedicated
        // clear camera is required or old GUI pixels remain and overlap live UI.
        if (GetComponentInChildren<Camera>() != null) return;
        var camObj = new GameObject("M0 Clear Camera");
        camObj.tag = "MainCamera";
        camObj.transform.SetParent(transform, false);
        var cam = camObj.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.027f, 0.039f, 0.043f, 1f);
        // Keep the default layer visible: the M1 runtime unit models are
        // rendered by this camera behind the IMGUI board.
        cam.cullingMask = -1;
        cam.depth = -100f;
        cam.allowHDR = false;
        if (FindAnyObjectByType<AudioListener>() == null) camObj.AddComponent<AudioListener>();
    }

    // Convenience overload used by the restart flow and EditMode tests.
    private void NewGame()
    {
        NewGame(mode);
    }

    private void NewGame(ProtocolMode m)
    {
        canonMode = false;
        mode = m;
        sim = new Simulation((uint)(12345 + System.Environment.TickCount % 100000), m);
        if (modelRoot != null) modelRoot.SetActive(true);
        foreach (CardId c in System.Enum.GetValues(typeof(CardId)))
            if (Simulation.CardInMode(m, c) && c != CardId.PurgeSpore) { selected = c; break; }
        selectedMod = -1; recallMode = false; cardArmed = true; acc = 0f;
        inspected = null; feed.Clear(); paused = false; showHelp = false; speed = 1;
    }

    private GameObject modelRoot;
    private float modelTimer;
    private void SyncModels()
    {
        if (modelRoot == null) modelRoot = new GameObject("RuntimeUnitModels");
        for (int i = modelRoot.transform.childCount - 1; i >= 0; i--)
            Destroy(modelRoot.transform.GetChild(i).gameObject);
        var cam = Camera.main; if (cam == null) return;
        float[] rowEdge = { 0.320f, 0.385f, 0.455f, 0.535f, 0.635f, 0.825f };
        System.Func<float,int,Vector3> World = (u, r) =>
        {
            float v = (rowEdge[r] + rowEdge[r+1]) * 0.5f;
            float vv = (v - 0.320f) / 0.505f;
            float x = Mathf.Lerp(Mathf.Lerp(0.303f,0.708f,u), Mathf.Lerp(0.103f,0.874f,u), vv);
            return cam.ViewportToWorldPoint(new Vector3(x, 1f - v, 8f));
        };
        foreach (var u in sim.Units)
        {
            if (!u.Alive) continue;
            var pose = u.Hp < u.MaxHp * 0.5 ? UnitModelFactory.Pose.Wounded
                     : u.CooldownLeft > 0.6 ? UnitModelFactory.Pose.Attack : UnitModelFactory.Pose.Idle;
            var m = UnitModelFactory.Build(u.Card, pose);
            m.transform.SetParent(modelRoot.transform);
            m.transform.position = World((u.Col + 0.5f) / Simulation.Cols, u.Row) + Vector3.down * 0.45f;
            float sc = 0.32f + 0.1f * u.Row; m.transform.localScale = Vector3.one * sc;
        }
        foreach (var e in sim.Enemies)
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
        if (!canonMode)
        {
            modelTimer += Time.deltaTime;
            if (modelTimer > 0.4f) { modelTimer = 0f; SyncModels(); }
        }
        DrainCanonicalAudio();
        if (codexOpen) { UpdateCodex(); return; }
        if (onTitle || paused || showHelp) return;
        if (canonMode)
        {
            acc += Time.deltaTime * speed;
            while (acc >= CanonicalSimulation.DefaultStep)
            {
                canon.Update(CanonicalSimulation.DefaultStep);
                acc -= (float)CanonicalSimulation.DefaultStep;
            }
            UpdateCanonicalSave();
            if (canon.Phase == SimPhase.Prep || canon.Phase == SimPhase.Wave)
                TitleProgress.RecordWave(canon.FactionId, canon.ActiveWaveId < 1 ? 1 : canon.ActiveWaveId);
            if ((canon.Phase == SimPhase.Won || canon.Phase == SimPhase.Lost) && !canonResultRecorded)
            {
                canonResultRecorded = true;
                if (canon.Phase == SimPhase.Won) TitleProgress.RecordWin(canon.FactionId);
                else TitleProgress.RecordFail(canon.FactionId);
                TitleProgress.RecordBest(canon.FactionId, canon.Score);
            }
            if (canon.Phase == SimPhase.Won && unlockedWave < 2)
            {
                unlockedWave = 2;
                PlayerPrefs.SetInt("gg_m0_unlocked", unlockedWave);
                PlayerPrefs.Save();
            }
            return;
        }
        acc += Time.deltaTime * speed;
        while (acc >= Simulation.Dt) { sim.Step(); acc -= (float)Simulation.Dt; }
        if (sim.Phase == Phase.Won && unlockedWave < 2)
        {
            unlockedWave = 2;
            PlayerPrefs.SetInt("gg_m0_unlocked", unlockedWave);
            PlayerPrefs.Save();
        }
    }

    private Texture2D Icon(string path)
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

    private static readonly string[] FactionNames = { "共生协议", "方舟协议", "观测协议", "混沌协议" };
    private static readonly string[] FactionTags = { "SYMBIOSIS ACCORD", "ARKFALL ACCORD", "OBSERVER ACCORD", "CHAOS ACCORD" };
    private static readonly string[] FactionStyle = { "群落共生 · 藤网资源", "全局强化 · 腐败隔离", "观测网络 · 引力扭曲", "无尽防守 · 三系混编" };
    private static readonly string[] FactionTagline = {
        "让根须记住每一寸被啃过的草坪。", "方舟已经坠毁，阵地不能再丢。",
        "观测本身，就是对灾变的一次干预。", "当三条协议被同时写进同一片草坪。" };
    private static readonly string[] FactionBrief = {
        "共生单位相邻会提高共生等级；光合增幅器负责把草坪变成能量。",
        "电能增幅器提供全局强化等级 E；隔离与护盾把灰腐格变成可守的阵地。",
        "观测节点编织光束网络，标记与引力牵引敌人的走位。",
        "三系卡牌同时开放，地图扩张、波次无尽，每一波都更重。" };

    private void OnGUI()
    {
        GglfUi.Ensure();
        // The original page is a responsive 1920x1080 composition. Scale the
        // whole IMGUI layout (including hit testing) to the current window.
        float uiScale = Mathf.Min(Screen.width / UiWidth, Screen.height / UiHeight);
        float uiOffsetX = (Screen.width - UiWidth * uiScale) * 0.5f;
        float uiOffsetY = (Screen.height - UiHeight * uiScale) * 0.5f;
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(uiOffsetX, uiOffsetY, 0f), Quaternion.identity, new Vector3(uiScale, uiScale, 1f));
        HandleShortcuts();
        if (codexOpen)
        {
            DrawCodex();
            GUI.matrix = previousMatrix;
            return;
        }
        if (canonMode && !onTitle)
        {
            DrawCanonicalGame();
            if (showHelp) DrawHelp();
            GUI.matrix = previousMatrix;
            return;
        }
        if (onTitle)
        {
            bool wasEnabled = GUI.enabled;
            if (showHelp) GUI.enabled = false;
            DrawTitle();
            GUI.enabled = wasEnabled;
        }
        else DrawGame();
        if (showHelp) DrawHelp();
        GUI.matrix = previousMatrix;
    }

    private void HandleShortcuts()
    {
        var e = Event.current;
        if (e == null) return;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.M)
        {
            bool nowMuted = GglfAudio.ToggleMute();
            feed.Add(nowMuted ? "已静音。按 M 重新开启音效。" : "已开启程序化音效。");
            e.Use();
            return;
        }
        if (canonMode && !onTitle) { HandleCanonicalShortcuts(e); return; }
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Escape)
            {
                if (showHelp) { showHelp = false; e.Use(); return; }
                if (onTitle) return;
                if (paused) { paused = false; e.Use(); return; }
                if (sim.Phase == Phase.Playing) { paused = true; e.Use(); }
                return;
            }
            if (onTitle || showHelp) return;
            if (e.keyCode == KeyCode.Space)
            {
                if (sim.Phase == Phase.Playing) { paused = !paused; e.Use(); }
                return;
            }
            if (e.keyCode == KeyCode.F)
            {
                if (!paused && sim.Phase == Phase.Playing) { speed = speed >= 8 ? 1 : speed * 2; e.Use(); }
                return;
            }
            if (paused || sim.Phase != Phase.Playing) return;
            int slot = -1;
            if (e.keyCode >= KeyCode.Alpha1 && e.keyCode <= KeyCode.Alpha6) slot = e.keyCode - KeyCode.Alpha1;
            else if (e.keyCode >= KeyCode.Keypad1 && e.keyCode <= KeyCode.Keypad6) slot = e.keyCode - KeyCode.Keypad1;
            if (slot >= 0)
            {
                int n = 0;
                foreach (CardId c in System.Enum.GetValues(typeof(CardId)))
                {
                    if (!Simulation.CardInMode(mode, c)) continue;
                    if (n == slot)
                    {
                        selected = c; selectedMod = -1; recallMode = false; cardArmed = true;
                        e.Use(); break;
                    }
                    n++;
                }
            }
            return;
        }
        if (e.type == EventType.MouseDown && e.button == 1
            && !onTitle && !paused && !showHelp && sim.Phase == Phase.Playing)
        {
            selectedMod = -1; recallMode = false; cardArmed = false;
            e.Use();
        }
    }

    private void DrawTitleCorruptionCrack(float x, float y, int level)
    {
        for (int k = 0; k < level; k++)
        {
            float sx = x + 12f + k * 13f, sy = y + 8f + (k % 3) * 9f;
            for (int j = 0; j < 26; j++)
            {
                float t = j / 25f;
                float px = sx + t * 22f + Mathf.Sin(t * 9f + k * 1.7f) * 4f;
                float py = sy + t * 62f;
                GglfUi.Fill(new Rect(px, py, 3f, 3.5f), new Color(.96f, .22f, .16f, .70f));
            }
            float bx = x + 34f + k * 7f, by = y + 30f + k * 7f;
            for (int j = 0; j < 16; j++)
            {
                float t = j / 15f;
                GglfUi.Fill(new Rect(bx + t * 24f, by + t * 28f, 2.5f, 3f),
                    new Color(.96f, .22f, .16f, .58f));
            }
        }
    }

    private void DrawTitle()
    {
        float W = UiWidth, H = UiHeight;
        string currentSlot = TitleProgress.CurrentSlot;
        GglfUi.Fill(new Rect(0, 0, W, H), GglfUi.Bg);
        // header
        GglfUi.Box(new Rect(28, 22, 44, 44), GglfUi.Panel, GglfUi.Plant);
        GUI.Label(new Rect(28, 32, 44, 24), "GG", Center(GglfUi.Label, GglfUi.Plant));
        GUI.Label(new Rect(84, 24, 300, 22), "GENE GEAR", Bold(GglfUi.Label));
        GUI.Label(new Rect(84, 46, 340, 18), "PRIONGEAR INCIDENT / FIELD SIM", GglfUi.Small);
        GUI.Label(new Rect(W - 560, 22, 150, 16), "GUI 风格 / LAYOUT", GglfUi.Small);
        Seg(new Rect(W - 560, 40, 64, 26), "横屏", true); Seg(new Rect(W - 492, 40, 64, 26), "竖屏", false);
        GUI.Label(new Rect(W - 410, 22, 170, 16), "显示方向 / ROTATE", GglfUi.Small);
        string[] rots = { "0°", "↻90°", "180°", "↺90°" };
        for (int i = 0; i < 4; i++) Seg(new Rect(W - 410 + i * 46, 40, 42, 26), rots[i], i == 0);
        GglfUi.Box(new Rect(W - 210, 22, 182, 102), GglfUi.Panel, GglfUi.Line);
        GUI.Label(new Rect(W - 196, 27, 160, 16), "守备者档案 / SAVE", GglfUi.Small);
        var nameStyle = new GUIStyle(GglfUi.Small) { fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = false };
        nameStyle.normal.textColor = GglfUi.Text;
        nameStyle.focused.textColor = GglfUi.Text;
        nameStyle.hover.textColor = GglfUi.Text;
        GglfUi.Fill(new Rect(W - 196, 43, 160, 20), new Color(.055f, .075f, .08f, .98f));
        string editedName = GUI.TextField(new Rect(W - 194, 43, 156, 20), TitleProgress.NameFor(currentSlot), 16, nameStyle);
        if (editedName != TitleProgress.NameFor(currentSlot)) TitleProgress.SetNameFor(currentSlot, editedName);
        GUI.Label(new Rect(W - 196, 65, 160, 16),
            TitleProgress.LawnNumberFor(currentSlot) + " 号草坪 · "
            + (CanonicalSaveSystem.HasSave(currentSlot) ? "已登记" : "未登记"), GglfUi.Small);
        for (int s = 0; s < TitleProgress.Slots.Length; s++)
        {
            var slotRect = new Rect(W - 196 + s * 57, 84, 52, 17);
            bool activeSlot = currentSlot == TitleProgress.Slots[s];
            GglfUi.Box(slotRect, activeSlot ? GglfUi.Panel2 : GglfUi.Panel,
                activeSlot ? GglfUi.Plant : GglfUi.Line);
            if (GUI.Button(slotRect, "0" + (s + 1), activeSlot ? GglfUi.Primary : GglfUi.Ghost))
            {
                TitleProgress.SetCurrentSlot(TitleProgress.Slots[s]);
                currentSlot = TitleProgress.CurrentSlot;
                if (titleMode == 3 && !TitleProgress.ChaosUnlocked) titleMode = 0;
                GglfAudio.Play("select");
            }
        }

        // hero
        float hx = 48, hy = H * 0.17f;
        GUI.Label(new Rect(hx, hy, 420, 20),
            "— 草坪碎片 · 第 " + TitleProgress.LawnNumberFor(currentSlot) + " 号观测区",
            Colored(GglfUi.DimS, GglfUi.Plant));
        GUI.Label(new Rect(hx, hy + 26, 460, 44), "基因齿轮", Sized(GglfUi.H2, 34));
        string[] titleChars = { "草", "坪", "碎", "片" };
        string[] titleSeats = { "plant", "human", "third", "chaos" };
        for (int i = 0; i < 4; i++)
        {
            int fails = Mathf.Min(5, TitleProgress.FailsFor(currentSlot, titleSeats[i]));
            Color glyphColor = fails >= 5 ? Color.Lerp(GglfUi.Text, GglfUi.Danger, .62f)
                : Color.Lerp(GglfUi.Text, GglfUi.Danger, fails * .05f);
            float gx = hx + (i % 2) * 84f;
            float gy = hy + 68f + (i / 2) * 92f;
            GUI.Label(new Rect(gx, gy, 88f, 90f), titleChars[i],
                Colored(Sized(GglfUi.H1, 84), glyphColor));
            if (fails > 0) DrawTitleCorruptionCrack(gx, gy, fails);
        }
        GUI.Label(new Rect(hx, hy + 300, 460, 22), "GENEGEAR : LAWN FRAGMENTS", Colored(GglfUi.Label, GglfUi.Dim));
        GUI.Label(new Rect(hx, hy + 328, 470, 72),
            "方舟坠毁后的第七个周期，灰腐从被改造的生态中苏醒。\n你是最后一批回到 "
            + TitleProgress.LawnNumberFor(currentSlot) + " 号草坪的守备者，把基因与机械嵌进残存单位。\n替这颗星球守住最后一层播种权——但每一次改造，都会成为病毒的战利品。", GglfUi.DimS);
        string[,] facts = { { "10", "波次" }, { "49→121", "菱形方阵格" }, { "10–16", "分钟" } };
        for (int i = 0; i < 3; i++)
        {
            var r = new Rect(hx + i * 150, hy + 388, 138, 58);
            GglfUi.Box(r, GglfUi.Panel, GglfUi.Line);
            GUI.Label(new Rect(r.x + 12, r.y + 6, 120, 28), facts[i, 0], Sized(GglfUi.H2, 22));
            GUI.Label(new Rect(r.x + 12, r.y + 36, 120, 18), facts[i, 1], GglfUi.Small);
        }
        var startRect = new Rect(hx, hy + 452, 250, 50);
        GglfUi.Fill(startRect, GglfUi.FactionColor(titleMode));
        if (GUI.Button(startRect, "以" + FactionNames[titleMode] + "开始  →", GglfUi.Primary))
        {
            onTitle = false; paused = false; acc = 0f; feed.Clear();
            StartCanonicalGame((ProtocolMode)titleMode);
        }
        var helpRect = new Rect(hx + 266, hy + 452, 130, 50);
        GglfUi.Box(helpRect, GglfUi.Panel, GglfUi.Line);
        if (GUI.Button(helpRect, "玩法简报", GglfUi.Ghost)) showHelp = true;
        var codexRect = new Rect(hx + 404, hy + 452, 130, 50);
        GglfUi.Box(codexRect, GglfUi.Panel, GglfUi.Line);
        if (GUI.Button(codexRect, "图鉴演练", GglfUi.Ghost)) OpenCodexCard(codexCardId);
        if (CanonicalSaveSystem.HasSave(currentSlot))
        {
            var continueRect = new Rect(hx, hy + 514, 250, 38);
            GglfUi.Box(continueRect, GglfUi.Panel2, GglfUi.Plant);
            if (GUI.Button(continueRect, "继续上局  ↻", GglfUi.Ghost)) LoadCanonicalSave();
        }
        GUI.Label(new Rect(hx, hy + 560, 460, 18), "鼠标/触控    零依赖 Canvas    独立分支 · feature/lawn-fragments", GglfUi.Small);

        // faction cards
        float fx = W * 0.52f, fw = W - fx - 40;
        GUI.Label(new Rect(fx, hy + 26, 300, 24), "选择起点", GglfUi.H2);
        GUI.Label(new Rect(fx + 160, hy + 32, 260, 18), "CHOOSE A STARTING POINT", GglfUi.Small);
        float cw = (fw - 12) / 2, ch = 168;
        for (int i = 0; i < 4; i++)
        {
            var r = new Rect(fx + (i % 2) * (cw + 12), hy + 62 + (i / 2) * (ch + 12), cw, ch);
            bool sel = titleMode == i;
            bool chaosLocked = i == 3 && !TitleProgress.ChaosUnlocked;
            GglfUi.Box(r, sel ? GglfUi.Panel2 : GglfUi.Panel, sel ? GglfUi.FactionColor(i) : GglfUi.Line);
            GglfUi.Sigil(new Rect(r.x + 14, r.y + 12, 44, 44), i);
            GUI.Label(new Rect(r.x + 66, r.y + 12, cw - 76, 26), FactionNames[i], Sized(GglfUi.H2, 20));
            GUI.Label(new Rect(r.x + 66, r.y + 40, cw - 76, 16), FactionTags[i], GglfUi.Small);
            string progressId = i == 0 ? "plant" : i == 1 ? "human" : i == 2 ? "third" : "chaos";
            GUI.Label(new Rect(r.x + 14, r.y + 64, cw - 28, 18),
                FactionStyle[i] + "   ·   胜 " + TitleProgress.Wins(progressId)
                + "   最佳 " + TitleProgress.Best(progressId)
                + "   最远 " + TitleProgress.Waves(progressId) + " 波", Colored(GglfUi.DimS, GglfUi.FactionColor(i)));
            GUI.Label(new Rect(r.x + 14, r.y + 86, cw - 28, 36), FactionTagline[i], GglfUi.Label);
            if (chaosLocked)
                GUI.Label(new Rect(r.x + 14, r.y + 118, cw - 28, 40), "未解锁 · 三种协议各通关 1 次", Colored(GglfUi.Small, GglfUi.Danger));
            else
                GUI.Label(new Rect(r.x + 14, r.y + 118, cw - 28, 40), FactionBrief[i], GglfUi.Small);
            if (GUI.Button(r, "", GUIStyle.none) && !chaosLocked) titleMode = i;
        }
        var note = new Rect(fx, hy + 62 + 2 * (ch + 12) + 4, fw, 74);
        GglfUi.Box(note, GglfUi.Panel, GglfUi.Line);
        GUI.Label(new Rect(note.x + 12, note.y + 8, 80, 18), "生存协议", Colored(GglfUi.Label, GglfUi.Chaos));
        GUI.Label(new Rect(note.x + 12, note.y + 30, fw - 24, 42),
            "十波结束后核心仍存活即通关。三种协议各通关 1 次后渗入第四张【混沌协议】：三系卡池同场、无尽扩张，地图最大 15×15。每次失败还会让标题的一个字角腐化。", GglfUi.Small);
        GUI.Label(new Rect(28, H - 30, W - 56, 18),
            "GENE-GEAR // LAWN FRAGMENTS        独立小游戏 · 非对称 RTS 世界观切片        核心机制：食脑 / 继承 / 切除 / 动态灰腐", GglfUi.Small);
    }

    private void Seg(Rect r, string text, bool active)
    {
        GglfUi.Box(r, active ? GglfUi.Panel2 : GglfUi.Panel, active ? GglfUi.Plant : GglfUi.Line);
        GUI.Label(r, text, Center(GglfUi.Small, active ? GglfUi.Text : GglfUi.Dim));
    }
    private static GUIStyle Center(GUIStyle s, Color c) { var n = new GUIStyle(s); n.alignment = TextAnchor.MiddleCenter; n.normal.textColor = c; return n; }
    private static GUIStyle Bold(GUIStyle s) { var n = new GUIStyle(s); n.fontStyle = FontStyle.Bold; return n; }
    private static GUIStyle Sized(GUIStyle s, int size) { var n = new GUIStyle(s); n.fontSize = size; return n; }
    private static GUIStyle Colored(GUIStyle s, Color c) { var n = new GUIStyle(s); n.normal.textColor = c; return n; }

    // A drawn overlay does not stop IMGUI controls underneath it. Main-screen
    // buttons route through this guard so pause/help/end are real input blockers.
    private bool GameButton(Rect rect, string text, GUIStyle style)
    {
        if (paused || showHelp || sim.Phase != Phase.Playing) return false;
        return GUI.Button(rect, text, style);
    }

    private void DrawGame()
    {
        float W = UiWidth, H = UiHeight;
        var bg = Icon("Art/Background/canyon_wetland");
        if (bg != null) GUI.DrawTexture(new Rect(0, 0, W, H), bg, ScaleMode.StretchToFill);
        else GglfUi.Fill(new Rect(0, 0, W, H), GglfUi.Bg);

        // topbar
        GglfUi.Fill(new Rect(0, 0, W, 62), new Color(0.04f, 0.06f, 0.07f, 0.94f));
        GglfUi.Border(new Rect(0, 0, W, 62), GglfUi.Line);
        GglfUi.Box(new Rect(14, 13, 36, 36), GglfUi.Panel, GglfUi.FactionColor((int)mode));
        GUI.Label(new Rect(14, 21, 36, 20), "GG", Center(GglfUi.Label, GglfUi.FactionColor((int)mode)));
        GUI.Label(new Rect(60, 10, 240, 20), "LAWN FRAGMENTS", Bold(GglfUi.Label));
        GUI.Label(new Rect(60, 32, 280, 16), "FIELD OPERATION / " + FactionTags[(int)mode], GglfUi.Small);
        Resource(new Rect(330, 8, 170, 48), "能量变化 ENERGY FLOW", sim.Energy.ToString("0"), "", GglfUi.Plant);
        Resource(new Rect(512, 8, 170, 48), "核心 CORE", sim.Core.ToString(), "/100", GglfUi.Chaos);
        int grey = 0; foreach (bool g in sim.Grey) if (g) grey++;
        Resource(new Rect(694, 8, 170, 48), "灰腐 GREY ROT", grey.ToString(), "格", GglfUi.Danger);
        GUI.Label(new Rect(880, 10, 220, 20), "零件 " + sim.Parts + "   E " + sim.ELevel + "   备战席 " + sim.Bench.Count + " / 5", GglfUi.Label);
        GUI.Label(new Rect(W - 330, 10, 120, 22), (sim.Phase == Phase.Playing ? "交战" : "结算") + "  " + sim.Wave.ToString("00") + " / " + sim.TotalWaves.ToString("00"), Bold(GglfUi.Label));
        if (GameButton(new Rect(W - 200, 12, 40, 38), paused ? "▶" : "Ⅱ", GglfUi.Ghost)) paused = !paused;
        if (GameButton(new Rect(W - 154, 12, 48, 38), speed + "×", GglfUi.Ghost)) speed = speed >= 8 ? 1 : speed * 2;
        if (GameButton(new Rect(W - 100, 12, 40, 38), "?", GglfUi.Ghost)) showHelp = true;
        if (GameButton(new Rect(W - 54, 12, 40, 38), "⌂", GglfUi.Ghost)) { onTitle = true; paused = false; }

        DrawBoard(W, H);
        DrawRightRail(W, H);
        DrawBenchAndCoach(W, H);
        if (inspected != null && inspected.Alive) DrawInspector(W, H);
        if (paused && !showHelp) DrawPause(W, H);
        if (sim.Phase != Phase.Playing) DrawEnd(W, H);
    }

    private void Resource(Rect r, string label, string value, string suffix, Color c)
    {
        GglfUi.Box(r, GglfUi.Panel, GglfUi.Line);
        GUI.Label(new Rect(r.x + 10, r.y + 4, r.width - 20, 14), label, GglfUi.Small);
        GUI.Label(new Rect(r.x + 10, r.y + 20, r.width - 20, 24), value + " " + suffix, Colored(Sized(GglfUi.H2, 20), c));
    }

    private void DrawBoard(float W, float H)
    {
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
                var u = sim.UnitAt(c, r);
                string label = sim.Grey[c, r] ? "灰腐\n" : "";
                if (u != null)
                {
                    var icon = Icon(ArtMap.IconPath(u.Card));
                    if (icon != null) GUI.DrawTexture(new Rect(rect.x + w / 2 - 16, rect.y + 2, 32, 32), icon);
                    label += Short[u.Card] + (u.Phased ? "·虚化" : "") + "\n" + u.Hp.ToString("0")
                        + (u.Shield > 1 ? "+" + u.Shield.ToString("0") : "")
                        + (u.ModG != null ? "\nG" : "") + (u.ModM != null ? " M" : "");
                }
                var prev = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, u != null ? 0.8f : 0.22f);
                bool clicked = GameButton(rect, label, GglfUi.Cell);
                GUI.color = prev;
                if (clicked)
                {
                    if (u != null) inspected = u;
                    if (recallMode) sim.Apply(Command.Recall(sim.Tick, c, r));
                    else if (selectedMod >= 0) sim.Apply(Command.Equip(sim.Tick, selectedMod, c, r));
                    else if (cardArmed && sim.Apply(Command.Deploy(sim.Tick, selected, c, r)))
                        feed.Add("部署 " + Names[selected] + " @ " + (c + 1) + "," + (r + 1));
                }
            }
        foreach (var e in sim.Enemies)
        {
            var ec = CellCenter(Mathf.Clamp((int)e.X, 0, Simulation.Cols - 1), e.Row);
            float frac = (float)e.X - Mathf.Floor((float)e.X);
            var ec2 = CellCenter(Mathf.Clamp((int)e.X + 1, 0, Simulation.Cols - 1), e.Row);
            float x = Mathf.Lerp(ec.x, ec2.x, frac) - 18, y = ec.y - 20;
            var icon = Icon(ArtMap.IconPath(e.Kind));
            if (icon != null) GUI.DrawTexture(new Rect(x, y, 36, 36), icon);
            GglfUi.Box(new Rect(x, y + 34, 54, 30), new Color(0.05f, 0.05f, 0.06f, 0.85f), GglfUi.Danger);
            GUI.Label(new Rect(x + 3, y + 36, 50, 26),
                (e.Kind == EnemyKind.Prion ? "朊粒" : e.Kind == EnemyKind.Virus ? "噬脑" : "齿轮")
                + (e.MarkLeft > 0 ? "◎" : "") + (e.StunLeft > 0 ? "眩" : "") + "\n" + e.Hp.ToString("0"), GglfUi.Small);
        }
    }

    private void DrawRightRail(float W, float H)
    {
        float rw = 252, rx = W - rw - 10, ry = 72;
        var rail = new Rect(rx, ry, rw, H - ry - 10);
        GglfUi.Box(rail, new Color(0.05f, 0.07f, 0.08f, 0.94f), GglfUi.Line);
        GUI.Label(new Rect(rx + 12, ry + 8, rw - 24, 20), "卡牌库  CARD LIBRARY", Bold(GglfUi.Label));
        float y = ry + 36;
        foreach (CardId c in System.Enum.GetValues(typeof(CardId)))
        {
            if (!Simulation.CardInMode(mode, c)) continue;
            var rect = new Rect(rx + 10, y, rw - 20, 44);
            bool sel = cardArmed && selected == c && selectedMod < 0 && !recallMode;
            GglfUi.Box(rect, sel ? GglfUi.Panel2 : GglfUi.Panel, sel ? GglfUi.FactionColor((int)mode) : GglfUi.Line);
            var icon = Icon(ArtMap.IconPath(c));
            if (icon != null) GUI.DrawTexture(new Rect(rect.x + 5, rect.y + 6, 32, 32), icon);
            GUI.Label(new Rect(rect.x + 44, rect.y + 4, 130, 20), Names[c], GglfUi.Label);
            string cd = sim.CardCooldown[c] > 0 ? "冷却 " + sim.CardCooldown[c].ToString("0") + "s" : "就绪";
            GUI.Label(new Rect(rect.x + 44, rect.y + 24, 130, 16), cd, GglfUi.Small);
            GUI.Label(new Rect(rect.xMax - 62, rect.y + 10, 52, 22), Simulation.Cost(c).ToString("0"), Colored(Bold(GglfUi.Label), GglfUi.Plant));
            if (GameButton(rect, "", GUIStyle.none)) { selected = c; selectedMod = -1; recallMode = false; cardArmed = true; }
            y += 50;
            if (y > H - 190) break;
        }
        GUI.Label(new Rect(rx + 12, H - 178, rw - 24, 18), "改造齿轮  GEARS · 零件 " + sim.Parts, Bold(GglfUi.Label));
        string[] mods = { "光合皮肤 G", "神经加速 G", "隔离装甲 M", "自复制齿轮 M" };
        for (int i = 0; i < 4; i++)
        {
            var rect = new Rect(rx + 10 + (i % 2) * ((rw - 26) / 2 + 6), H - 154 + (i / 2) * 42, (rw - 26) / 2, 36);
            GglfUi.Box(rect, selectedMod == i ? GglfUi.Panel2 : GglfUi.Panel, selectedMod == i ? GglfUi.Chaos : GglfUi.Line);
            GUI.Label(rect, mods[i], Center(GglfUi.Small, GglfUi.Text));
            if (GameButton(rect, "", GUIStyle.none)) { selectedMod = i; recallMode = false; cardArmed = false; }
        }
        var recall = new Rect(rx + 10, H - 64, rw - 20, 38);
        GglfUi.Box(recall, recallMode ? GglfUi.Panel2 : GglfUi.Panel, recallMode ? GglfUi.Human : GglfUi.Line);
        GUI.Label(recall, "回收重部署（备战席）", Center(GglfUi.Label, GglfUi.Text));
        if (GameButton(recall, "", GUIStyle.none)) { recallMode = true; selectedMod = -1; cardArmed = false; }
    }

    private void DrawBenchAndCoach(float W, float H)
    {
        var bench = new Rect(14, H - 118, 330, 104);
        GglfUi.Box(bench, new Color(0.05f, 0.07f, 0.08f, 0.92f), GglfUi.Line);
        GUI.Label(new Rect(bench.x + 12, bench.y + 8, 200, 18), "备战席  BENCH", Bold(GglfUi.Label));
        GUI.Label(new Rect(bench.xMax - 70, bench.y + 8, 58, 18), sim.Bench.Count + " / 5", GglfUi.DimS);
        for (int i = 0; i < 5; i++)
        {
            var slot = new Rect(bench.x + 12 + i * 62, bench.y + 34, 54, 54);
            GglfUi.Box(slot, GglfUi.Panel, GglfUi.Line);
            if (i < sim.Bench.Count)
            {
                var icon = Icon(ArtMap.IconPath(sim.Bench[i].Card));
                if (icon != null) GUI.DrawTexture(new Rect(slot.x + 11, slot.y + 4, 32, 32), icon);
                GUI.Label(new Rect(slot.x, slot.y + 36, 54, 16), Short[sim.Bench[i].Card], Center(GglfUi.Small, GglfUi.Text));
            }
        }
        var coach = new Rect(360, H - 64, W - 360 - 280, 50);
        GglfUi.Box(coach, new Color(0.05f, 0.07f, 0.08f, 0.92f), GglfUi.Line);
        GglfUi.Fill(new Rect(coach.x + 12, coach.y + 20, 9, 9), GglfUi.Plant);
        string last = feed.Count > 0 ? feed[feed.Count - 1] : "选择下方一张卡，再点击草坪空格部署单位。冷却中的卡也可以先预选。";
        GUI.Label(new Rect(coach.x + 32, coach.y + 8, coach.width - 44, 38), last, GglfUi.Label);
    }

    private void DrawInspector(float W, float H)
    {
        var r = new Rect(14, 76, 250, 190);
        GglfUi.Box(r, new Color(0.05f, 0.07f, 0.08f, 0.95f), GglfUi.FactionColor((int)mode));
        GUI.Label(new Rect(r.x + 12, r.y + 10, 180, 22), Names[inspected.Card], GglfUi.H2);
        if (GameButton(new Rect(r.xMax - 36, r.y + 8, 26, 26), "×", GglfUi.Ghost)) { inspected = null; return; }
        GUI.Label(new Rect(r.x + 12, r.y + 42, r.width - 24, 130),
            "生命 " + inspected.Hp.ToString("0") + " / " + inspected.MaxHp.ToString("0") +
            "\n护盾 " + inspected.Shield.ToString("0") +
            "\n稳定性 " + inspected.Stability + (inspected.Stability <= 30 ? "（过载）" : "") +
            "\n基因槽 " + (inspected.ModG ?? "空") + "\n机械槽 " + (inspected.ModM ?? "空") +
            "\n位置 " + (inspected.Col + 1) + "," + (inspected.Row + 1) + (inspected.Phased ? "\n虚化中" : ""), GglfUi.Label);
    }

    private void DrawPause(float W, float H)
    {
        GglfUi.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.62f));
        var r = new Rect(W / 2 - 190, H / 2 - 130, 380, 260);
        GglfUi.Box(r, GglfUi.Panel, GglfUi.Line);
        GUI.Label(new Rect(r.x + 28, r.y + 24, 320, 16), "SIMULATION PAUSED", GglfUi.Small);
        GUI.Label(new Rect(r.x + 28, r.y + 46, 320, 36), "时间冻结", GglfUi.H2);
        GUI.Label(new Rect(r.x + 28, r.y + 90, 324, 22), "松开按钮，草坪不会自己长回来。", GglfUi.DimS);
        if (GUI.Button(new Rect(r.x + 28, r.y + 132, 324, 42), "继续", GglfUi.Primary)) paused = false;
        if (GUI.Button(new Rect(r.x + 28, r.y + 184, 156, 38), "返回主菜单", GglfUi.Ghost)) { onTitle = true; paused = false; }
        if (GUI.Button(new Rect(r.x + 196, r.y + 184, 156, 38), "玩法", GglfUi.Ghost)) showHelp = true;
    }

    private void DrawEnd(float W, float H)
    {
        GglfUi.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.66f));
        var r = new Rect(W / 2 - 320, H / 2 - 240, 640, 480);
        GglfUi.Box(r, GglfUi.Panel, sim.Phase == Phase.Won ? GglfUi.Plant : GglfUi.Danger);
        GUI.Label(new Rect(r.x + 32, r.y + 26, 560, 44), sim.Phase == Phase.Won ? "✓" : "✕", Colored(Sized(GglfUi.H1, 40), sim.Phase == Phase.Won ? GglfUi.Plant : GglfUi.Danger));
        GUI.Label(new Rect(r.x + 32, r.y + 78, 560, 16), sim.Phase == Phase.Won ? "SECTOR SECURED" : "SECTOR LOST", GglfUi.Small);
        GUI.Label(new Rect(r.x + 32, r.y + 98, 560, 38), sim.Phase == Phase.Won ? "草坪守住了" : "核心失守", GglfUi.H2);
        GUI.Label(new Rect(r.x + 32, r.y + 144, 576, 250), Review.Generate(sim), GglfUi.Label);
        var again = new Rect(r.x + 32, r.yMax - 66, 220, 44);
        GglfUi.Fill(again, GglfUi.Plant);
        if (GUI.Button(again, "再守一次  ↻", GglfUi.Primary)) NewGame(mode);
        if (GUI.Button(new Rect(r.x + 268, r.yMax - 66, 220, 44), "更换起点", GglfUi.Ghost)) onTitle = true;
    }

    private void DrawHelp()
    {
        float W = UiWidth, H = UiHeight;
        GglfUi.Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.72f));
        var r = new Rect(W * 0.08f, H * 0.07f, W * 0.84f, H * 0.86f);
        GglfUi.Box(r, GglfUi.Panel, GglfUi.Line);
        GUI.Label(new Rect(r.x + 28, r.y + 20, 400, 16), "FIELD MANUAL / 90 SECONDS", GglfUi.Small);
        GUI.Label(new Rect(r.x + 28, r.y + 40, 400, 36), "玩法简报", GglfUi.H2);
        if (GUI.Button(new Rect(r.xMax - 56, r.y + 22, 36, 36), "×", GglfUi.Ghost)) showHelp = false;
        string[,] secs = {
            { "01 布防", "点击右侧卡牌库里的卡牌，再点草坪格部署。冷却中的卡也能预选；能量不足或冷却中卡面变灰。共生靠相邻提高共生等级，方舟靠电能增幅器共享强化等级 E，观测靠节点光束与标记。点击或让鼠标扫过发光的能量孢可拾取能量。" },
            { "02 改造齿轮", "每波肃清后 3 个改造零件进入战术区。点击零件再点单位安装；双槽贴满稳定性跌到 30 触发过载，每秒损失 10% 最大生命，过载阵亡回收零件、不留残骸。" },
            { "03 备战席", "回收单位进入备战席（5 席），保留生命与改造；重新部署同卡单位时优先从备战席取出。过载单位不可进备战席。" },
            { "04 食脑与继承", "病毒扑向低生命单位，带改造者更早被盯上；读条完成单位死亡、改造被敌人继承。击杀携带改造的敌人可夺回零件。" },
            { "05 地形与精英", "灰腐格扩散并压制能量，净化粉末等手段可清理。无尽模式从 5×5 起，随 2 的幂次波次逐圈扩张，直到 15×15。" },
            { "06 胜负", "撑过全部波次即胜利；敌人漏过核心扣完整度，核心归零即失败。" },
            { "07 隐藏协议", "三协议各通关一次后解锁混沌协议：三系卡池同场、无尽波次。失败会让标题字角逐渐腐化；完整腐化协议入口尚未移植。" },
            { "08 界面", "顶栏暂停/速度/简报/返回标题；右侧卡牌库与改造齿轮；左下备战席与回收；左侧战报；点单位打开检查器。" },
        };
        float cw = (r.width - 84) / 2, chh = (r.height - 170) / 4;
        for (int i = 0; i < 8; i++)
        {
            var cell = new Rect(r.x + 28 + (i % 2) * (cw + 28), r.y + 92 + (i / 2) * chh, cw, chh - 10);
            GglfUi.Box(cell, GglfUi.Panel2, GglfUi.Line);
            GUI.Label(new Rect(cell.x + 14, cell.y + 10, cw - 28, 22), secs[i, 0], Bold(GglfUi.Label));
            GUI.Label(new Rect(cell.x + 14, cell.y + 36, cw - 28, chh - 50), secs[i, 1], GglfUi.DimS);
        }
        GUI.Label(new Rect(r.x + 28, r.yMax - 40, r.width - 56, 20),
            "右键 取消    Space 暂停    F 切速    Enter 提前开战    1-6 选卡    M 静音", GglfUi.Small);
    }
}
