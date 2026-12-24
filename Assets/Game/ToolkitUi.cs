using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;

// GG-LF 原版 UI 复刻（原生 UI Toolkit 版，2026-12-24 用户决策：
// 移动端未来要支持，弃 WebView/IMGUI 路线，战场保持 3D 模型+透视投影）。
//
// 实现选择（说明）：
// - 运行时代码构建界面（UIDocument + PanelSettings 全部代码创建），
//   不用 UXML/USS 资产，避免资产引用与 .meta 同步问题；样式全部走
//   代码 style（VisualElement.style），色板/文案取自 gg-lf-github
//   index.html + styles.css + src/data.js。
// - 战场点击：UI Toolkit 全屏透明层（boardLayer）捕获 PointerDown，
//   按现有透视投影逆换算格子；所有面板都在该层之上，先收到事件，
//   战场区域无面板遮挡时点击落到透明层。触摸与鼠标统一走指针事件。
// - 单位/敌人标签与血条保留 IMGUI 绘制层（GameBootstrap.OnGUI 只画
//   不收点击）：标签每帧跟随投影坐标，IMGUI 即时绘制最简单；
//   迁 Toolkit 需每帧改 transform 且元素数随敌人增减，收益低。
// - 移动端预留：PanelSettings ScaleWithScreenSize（参考分辨率
//   1600x900，match 0.5），按钮最小触控高度 44，根容器按
//   Screen.safeArea 做 padding 占位（刘海/手势条）。
public sealed class ToolkitUi : MonoBehaviour
{
    // ---- 原版色板（styles.css :root）----
    public static readonly Color Bg = Hex(0x07, 0x0A, 0x0B);
    public static readonly Color Panel = Hex(0x11, 0x17, 0x1A);
    public static readonly Color Panel2 = Hex(0x17, 0x1F, 0x23);
    public static readonly Color Line = Hex(0x26, 0x32, 0x38);
    public static readonly Color TextCol = Hex(0xEC, 0xF0, 0xF4);
    public static readonly Color Dim = Hex(0x96, 0xA0, 0xAE);
    public static readonly Color Plant = Hex(0x5F, 0xD0, 0x7A);
    public static readonly Color Human = Hex(0x62, 0xA8, 0xFF);
    public static readonly Color Third = Hex(0xB5, 0x8C, 0xFF);
    public static readonly Color Chaos = Hex(0xF2, 0xC1, 0x4E);
    public static readonly Color Danger = Hex(0xE0, 0x5A, 0x4F);
    private static Color Hex(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f); }
    public static Color FactionColor(int i) { return i == 0 ? Plant : i == 1 ? Human : i == 2 ? Third : Chaos; }
    private static Color Alpha(Color c, float a) { c.a = a; return c; }

    private GameBootstrap host;
    private VisualElement root, safeRoot, titleScreen, gameScreen, pauseOverlay, endOverlay, helpOverlay;
    private VisualElement inspectorPanel;
    private Label titleStartLabel, resEnergy, resCore, resGrey, topMeta, waveLabel, coachLabel;
    private Label inspectorTitle, inspectorBody, endSeal, endKicker, endTitle, endBody, gearTitle;
    private Button pauseBtn, speedBtn;
    private readonly List<Button> factionCards = new List<Button>();
    private readonly List<VisualElement> benchSlots = new List<VisualElement>();
    private ScrollView cardScrollView;
    private readonly Dictionary<CardId, Button> cardRows = new Dictionary<CardId, Button>();
    private readonly Dictionary<CardId, Label> cardCdLabels = new Dictionary<CardId, Label>();
    private readonly List<Button> modBtns = new List<Button>();
    private Button recallBtn;
    private ProtocolMode builtMode;
    private bool built;

    public void Init(GameBootstrap h)
    {
        host = h;
        var doc = gameObject.AddComponent<UIDocument>();
        var ps = ScriptableObject.CreateInstance<PanelSettings>();
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1600, 900);
        ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        ps.match = 0.5f;
        ps.sortingOrder = 10f;
        doc.panelSettings = ps;
        root = doc.rootVisualElement;
        root.style.flexGrow = 1f;
        // 根容器不拦截点击；只有显式面板/透明战场层接收指针事件。
        root.pickingMode = PickingMode.Ignore;

        safeRoot = new VisualElement();
        safeRoot.style.position = Position.Absolute;
        safeRoot.style.left = 0; safeRoot.style.top = 0;
        safeRoot.style.right = 0; safeRoot.style.bottom = 0;
        safeRoot.pickingMode = PickingMode.Ignore;
        root.Add(safeRoot);

        BuildGameScreen();
        BuildTitleScreen();
        BuildPauseOverlay();
        BuildEndOverlay();
        BuildHelpOverlay();
        built = true;
        Refresh();
    }

    // ---------- 小工具 ----------
    private static Label L(string text, int size, Color color, bool bold = false)
    {
        var l = new Label(text);
        l.style.fontSize = size;
        l.style.color = color;
        if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
        l.style.whiteSpace = WhiteSpace.Normal;
        l.pickingMode = PickingMode.Ignore;
        return l;
    }
    private static VisualElement Box(Color bg, Color border)
    {
        var v = new VisualElement();
        v.style.backgroundColor = bg;
        SetBorder(v, border, 1f);
        return v;
    }
    private static void SetBorder(VisualElement v, Color c, float w)
    {
        v.style.borderLeftWidth = w; v.style.borderRightWidth = w;
        v.style.borderTopWidth = w; v.style.borderBottomWidth = w;
        v.style.borderLeftColor = c; v.style.borderRightColor = c;
        v.style.borderTopColor = c; v.style.borderBottomColor = c;
    }
    private static void Pad(VisualElement v, float t, float r, float b, float l)
    {
        v.style.paddingTop = t; v.style.paddingRight = r;
        v.style.paddingBottom = b; v.style.paddingLeft = l;
    }
    private static Button Btn(string text, int size, Color fg, Color bg, Color border, Action onClick)
    {
        var b = new Button(onClick);
        b.text = text;
        b.style.fontSize = size;
        b.style.color = fg;
        b.style.backgroundColor = bg;
        b.style.minHeight = 44f; // 移动端最小触控尺寸
        b.style.unityFontStyleAndWeight = FontStyle.Bold;
        SetBorder(b, border, 1f);
        Pad(b, 6, 14, 6, 14);
        return b;
    }
    private static VisualElement Row()
    {
        var v = new VisualElement();
        v.style.flexDirection = FlexDirection.Row;
        v.style.alignItems = Align.Center;
        v.pickingMode = PickingMode.Ignore;
        return v;
    }
    private static VisualElement BrandMark(Color c, float size)
    {
        var v = Box(Panel, c);
        v.style.width = size; v.style.height = size;
        v.style.alignItems = Align.Center; v.style.justifyContent = Justify.Center;
        v.pickingMode = PickingMode.Ignore;
        v.Add(L("GG", (int)(size * 0.42f), c, true));
        return v;
    }
    // 阵营符文：共生圆 / 方舟方 / 观测三角 / 混沌菱（原版 icons.js factionMark 的字形近似）
    private static Label Sigil(int faction, int size)
    {
        string g = faction == 0 ? "◎" : faction == 1 ? "▣" : faction == 2 ? "△" : "◇";
        return L(g, size, FactionColor(faction), true);
    }

    // ---------- 开始界面 ----------
    private void BuildTitleScreen()
    {
        titleScreen = new VisualElement();
        titleScreen.style.position = Position.Absolute;
        titleScreen.style.left = 0; titleScreen.style.top = 0;
        titleScreen.style.right = 0; titleScreen.style.bottom = 0;
        titleScreen.style.backgroundColor = Bg;
        Pad(titleScreen, 22, 28, 18, 28);
        safeRoot.Add(titleScreen);

        // header
        var header = Row();
        header.style.justifyContent = Justify.SpaceBetween;
        var brand = Row();
        brand.Add(BrandMark(Plant, 44));
        var brandCopy = new VisualElement(); brandCopy.pickingMode = PickingMode.Ignore;
        brandCopy.style.marginLeft = 12;
        brandCopy.Add(L("GENE GEAR", 16, TextCol, true));
        brandCopy.Add(L("PRIONGEAR INCIDENT / FIELD SIM", 11, Dim));
        brand.Add(brandCopy);
        header.Add(brand);
        var tools = Row();
        tools.Add(L("GUI 风格 / LAYOUT  横屏 · 竖屏    显示方向 / ROTATE  0° ↻90° 180° ↺90°", 11, Dim));
        var save = Box(Panel, Line); Pad(save, 6, 12, 6, 12); save.style.marginLeft = 18;
        save.pickingMode = PickingMode.Ignore;
        save.Add(L("守备者档案 / SAVE", 11, Dim));
        save.Add(L("未登记 · 03 号草坪", 14, TextCol, true));
        tools.Add(save);
        header.Add(tools);
        titleScreen.Add(header);

        // content: hero + faction cards
        var content = Row();
        content.style.flexGrow = 1f;
        content.style.alignItems = Align.FlexStart;
        content.style.marginTop = 28;
        titleScreen.Add(content);

        var hero = new VisualElement(); hero.pickingMode = PickingMode.Ignore;
        hero.style.width = Length.Percent(46f);
        hero.Add(L("— 草坪碎片 · 第 03 号观测区", 13, Plant));
        hero.Add(L("基因齿轮", 34, TextCol, true));
        var big = L("草坪\n碎片", 88, TextCol, true);
        big.style.lineHeight = 92f;
        hero.Add(big);
        hero.Add(L("GENEGEAR : LAWN FRAGMENTS", 15, Dim, true));
        var desc = L("方舟坠毁后的第七个周期，灰腐从被改造的生态中苏醒。\n" +
                     "你是最后一批回到 03 号草坪的守备者，把基因与机械嵌进残存单位。\n" +
                     "替这颗星球守住最后一层播种权——但每一次改造，都会成为病毒的战利品。", 13, Dim);
        desc.style.marginTop = 14;
        hero.Add(desc);
        var facts = Row(); facts.style.marginTop = 18;
        string[,] factData = { { "10", "波次" }, { "49→121", "菱形方阵格" }, { "10–16", "分钟" } };
        for (int i = 0; i < 3; i++)
        {
            var f = Box(Panel, Line); Pad(f, 8, 14, 8, 14);
            f.style.marginRight = 12; f.pickingMode = PickingMode.Ignore;
            f.Add(L(factData[i, 0], 22, TextCol, true));
            f.Add(L(factData[i, 1], 11, Dim));
            facts.Add(f);
        }
        hero.Add(facts);
        var actions = Row(); actions.style.marginTop = 22;
        var start = Btn("", 17, Hex(0x0B, 0x22, 0x0F), Plant, Plant, () => host.StartFromTitle());
        start.style.minWidth = 260f; start.style.minHeight = 52f;
        titleStartLabel = L("", 17, Hex(0x0B, 0x22, 0x0F), true);
        start.Add(titleStartLabel);
        actions.Add(start);
        var help = Btn("玩法简报", 15, TextCol, Panel, Line, () => host.SetHelp(true));
        help.style.marginLeft = 14; help.style.minHeight = 52f;
        actions.Add(help);
        hero.Add(actions);
        var foot = L("鼠标/触控    零依赖 Canvas    独立分支 · feature/lawn-fragments", 11, Dim);
        foot.style.marginTop = 16;
        hero.Add(foot);
        content.Add(hero);

        var points = new VisualElement(); points.pickingMode = PickingMode.Ignore;
        points.style.flexGrow = 1f; points.style.marginLeft = 36;
        var heading = Row();
        heading.Add(L("选择起点", 24, TextCol, true));
        var headingEn = L("  CHOOSE A STARTING POINT", 11, Dim);
        heading.Add(headingEn);
        points.Add(heading);
        var grid = new VisualElement();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        grid.style.marginTop = 14;
        grid.pickingMode = PickingMode.Ignore;
        points.Add(grid);
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var card = new Button(() => host.SelectTitleMode(idx));
            card.style.width = Length.Percent(49f);
            card.style.minHeight = 168f;
            card.style.marginRight = Length.Percent(1f);
            card.style.marginBottom = 12f;
            card.style.backgroundColor = Panel;
            card.style.alignItems = Align.FlexStart;
            SetBorder(card, Line, 1f);
            Pad(card, 14, 16, 14, 16);
            var top = Row();
            top.Add(Sigil(i, 36));
            var names = new VisualElement(); names.pickingMode = PickingMode.Ignore;
            names.style.marginLeft = 12;
            names.Add(L(GameBootstrap.FactionNames[i], 20, TextCol, true));
            names.Add(L(GameBootstrap.FactionTags[i], 11, Dim));
            top.Add(names);
            card.Add(top);
            var style = L(GameBootstrap.FactionStyle[i], 13, FactionColor(i));
            style.style.marginTop = 10; card.Add(style);
            var tagline = L(GameBootstrap.FactionTagline[i], 14, TextCol);
            tagline.style.marginTop = 6; card.Add(tagline);
            var brief = L(GameBootstrap.FactionBrief[i], 11, Dim);
            brief.style.marginTop = 6; card.Add(brief);
            grid.Add(card);
            factionCards.Add(card);
        }
        var note = Box(Panel, Line); Pad(note, 10, 14, 10, 14);
        note.pickingMode = PickingMode.Ignore;
        note.Add(L("生存协议", 13, Chaos, true));
        note.Add(L("十波结束后核心仍存活即通关。三种协议各通关 1 次后渗入第四张【混沌协议】：" +
                   "三系卡池同场、无尽扩张，地图最大 15×15。每次失败还会让标题的一个字角腐化。", 11, Dim));
        points.Add(note);
        content.Add(points);

        var footer = L("GENE-GEAR // LAWN FRAGMENTS        独立小游戏 · 非对称 RTS 世界观切片        " +
                       "核心机制：食脑 / 继承 / 切除 / 动态灰腐", 11, Dim);
        titleScreen.Add(footer);
    }

    // ---------- 对局界面 ----------
    private void BuildGameScreen()
    {
        gameScreen = new VisualElement();
        gameScreen.style.position = Position.Absolute;
        gameScreen.style.left = 0; gameScreen.style.top = 0;
        gameScreen.style.right = 0; gameScreen.style.bottom = 0;
        gameScreen.pickingMode = PickingMode.Ignore;
        safeRoot.Add(gameScreen);

        // 透明战场层：最先加入（在所有面板之下），捕获战场指针。
        var boardLayer = new VisualElement();
        boardLayer.style.position = Position.Absolute;
        boardLayer.style.left = 0; boardLayer.style.top = 0;
        boardLayer.style.right = 0; boardLayer.style.bottom = 0;
        boardLayer.RegisterCallback<PointerDownEvent>(OnBoardPointerDown);
        gameScreen.Add(boardLayer);

        // 顶栏
        var topbar = Row();
        topbar.style.position = Position.Absolute;
        topbar.style.left = 0; topbar.style.top = 0; topbar.style.right = 0;
        topbar.style.height = 64f;
        topbar.style.backgroundColor = Alpha(Hex(0x0A, 0x0F, 0x12), 0.94f);
        topbar.style.borderBottomWidth = 1f;
        topbar.style.borderBottomColor = Line;
        Pad(topbar, 8, 14, 8, 14);
        topbar.pickingMode = PickingMode.Position;
        topbar.Add(BrandMark(Plant, 38));
        var brandCopy = new VisualElement(); brandCopy.pickingMode = PickingMode.Ignore;
        brandCopy.style.marginLeft = 10; brandCopy.style.marginRight = 22;
        brandCopy.Add(L("LAWN FRAGMENTS", 15, TextCol, true));
        brandCopy.Add(L("FIELD OPERATION", 10, Dim));
        topbar.Add(brandCopy);
        resEnergy = ResourceBlock(topbar, "能量变化 ENERGY FLOW", Plant);
        resCore = ResourceBlock(topbar, "核心 CORE", Chaos);
        resGrey = ResourceBlock(topbar, "灰腐 GREY ROT", Danger);
        topMeta = L("", 14, TextCol);
        topMeta.style.marginLeft = 16;
        topbar.Add(topMeta);
        var spacer = new VisualElement(); spacer.style.flexGrow = 1f;
        spacer.pickingMode = PickingMode.Ignore;
        topbar.Add(spacer);
        waveLabel = L("", 15, TextCol, true);
        waveLabel.style.marginRight = 14;
        topbar.Add(waveLabel);
        pauseBtn = Btn("Ⅱ", 15, TextCol, Panel, Line, () => host.TogglePause());
        pauseBtn.style.minWidth = 48f;
        topbar.Add(pauseBtn);
        speedBtn = Btn("1×", 15, TextCol, Panel, Line, () => host.CycleSpeed());
        speedBtn.style.minWidth = 56f; speedBtn.style.marginLeft = 8;
        topbar.Add(speedBtn);
        var helpBtn = Btn("?", 15, TextCol, Panel, Line, () => host.SetHelp(true));
        helpBtn.style.minWidth = 48f; helpBtn.style.marginLeft = 8;
        topbar.Add(helpBtn);
        var homeBtn = Btn("⌂", 15, TextCol, Panel, Line, () => host.BackToTitle());
        homeBtn.style.minWidth = 48f; homeBtn.style.marginLeft = 8;
        topbar.Add(homeBtn);
        gameScreen.Add(topbar);

        BuildRightRail();
        BuildBenchAndCoach();
        BuildInspector();
    }

    private Label ResourceBlock(VisualElement parent, string label, Color valueColor)
    {
        var box = Box(Panel, Line); Pad(box, 4, 12, 4, 12);
        box.style.marginRight = 10; box.style.minWidth = 150f;
        box.pickingMode = PickingMode.Ignore;
        box.Add(L(label, 10, Dim));
        var value = L("0", 20, valueColor, true);
        box.Add(value);
        parent.Add(box);
        return value;
    }

    private void BuildRightRail()
    {
        var rail = Box(Alpha(Hex(0x0D, 0x13, 0x16), 0.94f), Line);
        rail.style.position = Position.Absolute;
        rail.style.right = 10; rail.style.top = 74; rail.style.bottom = 10;
        rail.style.width = 264f;
        Pad(rail, 10, 10, 10, 10);
        gameScreen.Add(rail);

        rail.Add(L("卡牌库  CARD LIBRARY", 15, TextCol, true));
        // 可滚动卡牌库：混合模式 16 张卡全部可达（保留 IMGUI 版滚动修复语义）。
        cardScrollView = new ScrollView(ScrollViewMode.Vertical);
        cardScrollView.style.flexGrow = 1f;
        cardScrollView.style.marginTop = 8;
        cardScrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        rail.Add(cardScrollView);

        gearTitle = L("改造齿轮  GEARS", 14, TextCol, true);
        gearTitle.style.marginTop = 12;
        rail.Add(gearTitle);
        string[] mods = { "光合皮肤 G", "神经加速 G", "隔离装甲 M", "自复制齿轮 M" };
        var modGrid = new VisualElement();
        modGrid.style.flexDirection = FlexDirection.Row;
        modGrid.style.flexWrap = Wrap.Wrap;
        modGrid.pickingMode = PickingMode.Ignore;
        rail.Add(modGrid);
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var b = Btn(mods[i], 12, TextCol, Panel, Line, () => host.SelectMod(idx));
            b.style.width = Length.Percent(49f);
            b.style.marginRight = Length.Percent(1f);
            b.style.marginTop = 8;
            modGrid.Add(b);
            modBtns.Add(b);
        }
        recallBtn = Btn("回收重部署（备战席）", 14, TextCol, Panel, Line, () => host.ToggleRecall());
        recallBtn.style.marginTop = 10;
        rail.Add(recallBtn);
    }

    private void RebuildCardRows()
    {
        builtMode = host.Mode;
        cardScrollView.Clear();
        cardRows.Clear();
        cardCdLabels.Clear();
        foreach (CardId c in Enum.GetValues(typeof(CardId)))
        {
            if (!Simulation.CardInMode(host.Mode, c)) continue;
            CardId card = c;
            var row = new Button(() => host.SelectCard(card));
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 56f; // 触控友好
            row.style.marginBottom = 6f;
            row.style.backgroundColor = Panel;
            SetBorder(row, Line, 1f);
            Pad(row, 6, 10, 6, 8);
            var icon = new VisualElement();
            icon.style.width = 38f; icon.style.height = 38f;
            icon.pickingMode = PickingMode.Ignore;
            var tex = host.IconTexture(ArtMap.IconPath(c));
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
            row.Add(icon);
            var texts = new VisualElement(); texts.pickingMode = PickingMode.Ignore;
            texts.style.marginLeft = 10; texts.style.flexGrow = 1f;
            texts.Add(L(GameBootstrap.CardName(c), 15, TextCol, true));
            var cd = L("就绪", 11, Dim);
            texts.Add(cd);
            row.Add(texts);
            row.Add(L(Simulation.Cost(c).ToString("0"), 16, Plant, true));
            cardScrollView.Add(row);
            cardRows[c] = row;
            cardCdLabels[c] = cd;
        }
    }

    private void BuildBenchAndCoach()
    {
        var bench = Box(Alpha(Hex(0x0D, 0x13, 0x16), 0.92f), Line);
        bench.style.position = Position.Absolute;
        bench.style.left = 14; bench.style.bottom = 14;
        Pad(bench, 10, 12, 10, 12);
        gameScreen.Add(bench);
        var head = Row();
        head.Add(L("备战席  BENCH", 14, TextCol, true));
        bench.Add(head);
        var slots = Row(); slots.style.marginTop = 8;
        bench.Add(slots);
        for (int i = 0; i < 5; i++)
        {
            var slot = Box(Panel, Line);
            slot.style.width = 58f; slot.style.height = 58f;
            slot.style.marginRight = 8f;
            slot.style.alignItems = Align.Center;
            slot.style.justifyContent = Justify.Center;
            slot.pickingMode = PickingMode.Ignore;
            slots.Add(slot);
            benchSlots.Add(slot);
        }

        var coach = Box(Alpha(Hex(0x0D, 0x13, 0x16), 0.92f), Line);
        coach.style.position = Position.Absolute;
        coach.style.left = 380; coach.style.right = 290; coach.style.bottom = 14;
        coach.style.minHeight = 54f;
        Pad(coach, 10, 14, 10, 14);
        coach.pickingMode = PickingMode.Ignore;
        coachLabel = L("", 14, TextCol);
        coach.Add(coachLabel);
        gameScreen.Add(coach);
    }

    private void BuildInspector()
    {
        inspectorPanel = Box(Alpha(Panel, 0.96f), Plant);
        inspectorPanel.style.position = Position.Absolute;
        inspectorPanel.style.left = 14; inspectorPanel.style.top = 76;
        inspectorPanel.style.width = 260f;
        Pad(inspectorPanel, 12, 14, 12, 14);
        var head = Row();
        head.style.justifyContent = Justify.SpaceBetween;
        inspectorTitle = L("", 20, TextCol, true);
        head.Add(inspectorTitle);
        head.Add(Btn("×", 15, TextCol, Panel, Line, () => host.CloseInspector()));
        inspectorPanel.Add(head);
        inspectorBody = L("", 14, TextCol);
        inspectorBody.style.marginTop = 10;
        inspectorBody.style.lineHeight = 22f;
        inspectorPanel.Add(inspectorBody);
        gameScreen.Add(inspectorPanel);
    }

    // ---------- 弹窗 ----------
    private VisualElement Overlay()
    {
        var o = new VisualElement();
        o.style.position = Position.Absolute;
        o.style.left = 0; o.style.top = 0; o.style.right = 0; o.style.bottom = 0;
        o.style.backgroundColor = Alpha(Color.black, 0.66f);
        o.style.alignItems = Align.Center;
        o.style.justifyContent = Justify.Center;
        safeRoot.Add(o);
        return o;
    }

    private void BuildPauseOverlay()
    {
        pauseOverlay = Overlay();
        var card = Box(Panel, Line); Pad(card, 26, 30, 26, 30);
        card.style.width = 400f;
        card.Add(L("SIMULATION PAUSED", 11, Dim));
        card.Add(L("时间冻结", 28, TextCol, true));
        var sub = L("松开按钮，草坪不会自己长回来。", 13, Dim);
        sub.style.marginTop = 8; sub.style.marginBottom = 18;
        card.Add(sub);
        card.Add(Btn("继续", 16, Hex(0x0B, 0x22, 0x0F), Plant, Plant, () => host.TogglePause()));
        var row = Row(); row.style.marginTop = 12;
        var back = Btn("返回主菜单", 14, TextCol, Panel, Line, () => host.BackToTitle());
        back.style.flexGrow = 1f;
        row.Add(back);
        var help = Btn("玩法", 14, TextCol, Panel, Line, () => host.SetHelp(true));
        help.style.flexGrow = 1f; help.style.marginLeft = 12;
        row.Add(help);
        card.Add(row);
        pauseOverlay.Add(card);
    }

    private void BuildEndOverlay()
    {
        endOverlay = Overlay();
        var card = Box(Panel, Plant); Pad(card, 28, 34, 28, 34);
        card.style.width = 660f;
        card.style.maxHeight = Length.Percent(92f);
        endSeal = L("✓", 42, Plant, true);
        card.Add(endSeal);
        endKicker = L("SECTOR SECURED", 11, Dim);
        card.Add(endKicker);
        endTitle = L("草坪守住了", 30, TextCol, true);
        card.Add(endTitle);
        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.style.flexGrow = 1f;
        scroll.style.marginTop = 14;
        scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        endBody = L("", 14, TextCol);
        endBody.style.lineHeight = 22f;
        scroll.Add(endBody);
        card.Add(scroll);
        var row = Row(); row.style.marginTop = 18;
        var again = Btn("再守一次  ↻", 16, Hex(0x0B, 0x22, 0x0F), Plant, Plant, () => host.Restart());
        again.style.minWidth = 220f;
        row.Add(again);
        var change = Btn("更换起点", 15, TextCol, Panel, Line, () => host.BackToTitle());
        change.style.minWidth = 200f; change.style.marginLeft = 14;
        row.Add(change);
        card.Add(row);
        endOverlay.Add(card);
    }

    private void BuildHelpOverlay()
    {
        helpOverlay = Overlay();
        var card = Box(Panel, Line); Pad(card, 24, 30, 24, 30);
        card.style.width = Length.Percent(86f);
        card.style.maxHeight = Length.Percent(92f);
        var head = Row();
        head.style.justifyContent = Justify.SpaceBetween;
        var titles = new VisualElement(); titles.pickingMode = PickingMode.Ignore;
        titles.Add(L("FIELD MANUAL / 90 SECONDS", 11, Dim));
        titles.Add(L("玩法简报", 28, TextCol, true));
        head.Add(titles);
        head.Add(Btn("×", 16, TextCol, Panel, Line, () => host.SetHelp(false)));
        card.Add(head);
        var scroll = new ScrollView(ScrollViewMode.Vertical);
        scroll.style.flexGrow = 1f;
        scroll.style.marginTop = 16;
        scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        var grid = new VisualElement();
        grid.style.flexDirection = FlexDirection.Row;
        grid.style.flexWrap = Wrap.Wrap;
        grid.pickingMode = PickingMode.Ignore;
        scroll.Add(grid);
        string[,] secs = {
            { "01 布防", "点击右侧卡牌库里的卡牌，再点草坪格部署。冷却中的卡也能预选；能量不足或冷却中卡面变灰。共生靠相邻提高共生等级，方舟靠电能增幅器共享强化等级 E，观测靠节点光束与标记。" },
            { "02 改造齿轮", "每波肃清后 3 个改造零件进入战术区。点击零件再点单位安装；双槽贴满稳定性跌到 30 触发过载，每秒损失 10% 最大生命，过载阵亡回收零件、不留残骸。" },
            { "03 备战席", "回收单位进入备战席（5 席），保留生命与改造；重新部署同卡单位时优先从备战席取出。过载单位不可进备战席。" },
            { "04 食脑与继承", "病毒扑向低生命单位，带改造者更早被盯上；读条完成单位死亡、改造被敌人继承。击杀携带改造的敌人可夺回零件。" },
            { "05 地形与精英", "灰腐格扩散并压制能量，净化粉末等手段可清理。无尽地图从 5×7 扩张到 15×15 锁定。" },
            { "06 胜负", "撑过全部波次即胜利；敌人漏过核心扣完整度，核心归零即失败。" },
            { "07 隐藏协议", "三协议各通关一次后解锁混沌协议：三系卡池同场、无尽波次。失败会让标题字角腐化，最终出现腐化协议入口。" },
            { "08 界面", "顶栏暂停/速度/简报/返回标题；右侧卡牌库与改造齿轮；左下备战席与教练提示；点单位打开检查器。" },
        };
        for (int i = 0; i < 8; i++)
        {
            var cell = Box(Panel2, Line); Pad(cell, 12, 16, 12, 16);
            cell.style.width = Length.Percent(49f);
            cell.style.marginRight = Length.Percent(1f);
            cell.style.marginBottom = 12f;
            cell.pickingMode = PickingMode.Ignore;
            cell.Add(L(secs[i, 0], 15, TextCol, true));
            var body = L(secs[i, 1], 12, Dim);
            body.style.marginTop = 6;
            cell.Add(body);
            grid.Add(cell);
        }
        card.Add(scroll);
        var foot = L("右键 取消    Space 暂停    F 加速    滚轮 缩放    中键 拖动    M 静音", 11, Dim);
        foot.style.marginTop = 12;
        card.Add(foot);
        helpOverlay.Add(card);
    }

    // ---------- 战场指针 → 格子（透视投影逆换算，与 IMGUI 版同一组参数）----------
    private void OnBoardPointerDown(PointerDownEvent evt)
    {
        if (host.OnTitle || host.Paused || host.ShowHelp) return;
        if (host.Sim.Phase != Phase.Playing) return;
        float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
        if (w <= 0 || h <= 0) return;
        float nx = evt.position.x / w, ny = evt.position.y / h;
        float[] rowEdge = { 0.320f, 0.385f, 0.455f, 0.535f, 0.635f, 0.825f };
        if (ny < rowEdge[0] || ny > rowEdge[Simulation.Rows]) return;
        int row = -1;
        for (int r = 0; r < Simulation.Rows; r++)
            if (ny >= rowEdge[r] && ny < rowEdge[r + 1]) row = r;
        if (row < 0) row = Simulation.Rows - 1;
        float v = (ny - 0.320f) / 0.505f;
        float a = Mathf.Lerp(0.303f, 0.103f, v);
        float b = Mathf.Lerp(0.708f - 0.303f, 0.874f - 0.103f, v);
        float u = (nx - a) / b;
        if (u < 0f || u >= 1f) return;
        int col = Mathf.Clamp((int)(u * Simulation.Cols), 0, Simulation.Cols - 1);
        host.BoardClicked(col, row);
    }

    // ---------- 状态刷新 ----------
    public void Refresh()
    {
        if (!built || host == null) return;
        ApplySafeArea();
        titleScreen.style.display = host.OnTitle ? DisplayStyle.Flex : DisplayStyle.None;
        gameScreen.style.display = host.OnTitle ? DisplayStyle.None : DisplayStyle.Flex;
        pauseOverlay.style.display = !host.OnTitle && host.Paused && !host.ShowHelp
            ? DisplayStyle.Flex : DisplayStyle.None;
        endOverlay.style.display = !host.OnTitle && host.Sim.Phase != Phase.Playing
            ? DisplayStyle.Flex : DisplayStyle.None;
        helpOverlay.style.display = host.ShowHelp ? DisplayStyle.Flex : DisplayStyle.None;

        // 开始界面选中态
        for (int i = 0; i < factionCards.Count; i++)
        {
            bool sel = host.TitleMode == i;
            factionCards[i].style.backgroundColor = sel ? Panel2 : Panel;
            SetBorder(factionCards[i], sel ? FactionColor(i) : Line, sel ? 2f : 1f);
        }
        titleStartLabel.text = "以" + GameBootstrap.FactionNames[host.TitleMode] + "开始  →";

        if (host.OnTitle) return;
        var sim = host.Sim;
        if (builtMode != host.Mode || cardRows.Count == 0) RebuildCardRows();

        resEnergy.text = sim.Energy.ToString("0");
        resCore.text = sim.Core + " /100";
        int grey = 0; foreach (bool g in sim.Grey) if (g) grey++;
        resGrey.text = grey + " 格";
        topMeta.text = "零件 " + sim.Parts + "   E " + sim.ELevel + "   备战席 " + sim.Bench.Count + " / 5";
        waveLabel.text = (sim.Phase == Phase.Playing ? "交战" : "结算") + "  " +
                         sim.Wave.ToString("00") + " / " + sim.TotalWaves.ToString("00");
        pauseBtn.text = host.Paused ? "▶" : "Ⅱ";
        speedBtn.text = host.Speed + "×";
        coachLabel.text = host.CoachText;
        gearTitle.text = "改造齿轮  GEARS · 零件 " + sim.Parts;

        foreach (var kv in cardRows)
        {
            bool sel = host.Selected == kv.Key && host.SelectedMod < 0 && !host.RecallMode;
            kv.Value.style.backgroundColor = sel ? Panel2 : Panel;
            SetBorder(kv.Value, sel ? FactionColor((int)host.Mode) : Line, sel ? 2f : 1f);
            double cd = sim.CardCooldown[kv.Key];
            cardCdLabels[kv.Key].text = cd > 0 ? "冷却 " + cd.ToString("0") + "s" : "就绪";
        }
        for (int i = 0; i < modBtns.Count; i++)
        {
            bool sel = host.SelectedMod == i;
            modBtns[i].style.backgroundColor = sel ? Panel2 : Panel;
            SetBorder(modBtns[i], sel ? Chaos : Line, sel ? 2f : 1f);
        }
        recallBtn.style.backgroundColor = host.RecallMode ? Panel2 : Panel;
        SetBorder(recallBtn, host.RecallMode ? Human : Line, host.RecallMode ? 2f : 1f);

        for (int i = 0; i < benchSlots.Count; i++)
        {
            benchSlots[i].Clear();
            if (i < sim.Bench.Count)
            {
                var icon = new VisualElement();
                icon.style.width = 34f; icon.style.height = 34f;
                icon.pickingMode = PickingMode.Ignore;
                var tex = host.IconTexture(ArtMap.IconPath(sim.Bench[i].Card));
                if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
                benchSlots[i].Add(icon);
                benchSlots[i].Add(L(GameBootstrap.CardShort(sim.Bench[i].Card), 11, TextCol));
            }
        }

        var insp = host.Inspected;
        if (insp != null && insp.Alive)
        {
            inspectorPanel.style.display = DisplayStyle.Flex;
            SetBorder(inspectorPanel, FactionColor((int)host.Mode), 1f);
            inspectorTitle.text = GameBootstrap.CardName(insp.Card);
            inspectorBody.text =
                "生命 " + insp.Hp.ToString("0") + " / " + insp.MaxHp.ToString("0") +
                "\n护盾 " + insp.Shield.ToString("0") +
                "\n稳定性 " + insp.Stability + (insp.Stability <= 30 ? "（过载）" : "") +
                "\n基因槽 " + (insp.ModG ?? "空") + "\n机械槽 " + (insp.ModM ?? "空") +
                "\n位置 " + (insp.Col + 1) + "," + (insp.Row + 1) + (insp.Phased ? "\n虚化中" : "");
        }
        else inspectorPanel.style.display = DisplayStyle.None;

        if (sim.Phase != Phase.Playing)
        {
            bool won = sim.Phase == Phase.Won;
            endSeal.text = won ? "✓" : "✕";
            endSeal.style.color = won ? Plant : Danger;
            endKicker.text = won ? "SECTOR SECURED" : "SECTOR LOST";
            endTitle.text = won ? "草坪守住了" : "核心失守";
            endBody.text = Review.Generate(sim);
        }
    }

    private void ApplySafeArea()
    {
        // 移动端安全区占位：把 Screen.safeArea 换算成面板坐标 padding。
        float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
        if (w <= 0 || h <= 0 || Screen.width <= 0 || Screen.height <= 0) return;
        Rect sa = Screen.safeArea;
        safeRoot.style.paddingLeft = sa.xMin / Screen.width * w;
        safeRoot.style.paddingRight = (Screen.width - sa.xMax) / Screen.width * w;
        safeRoot.style.paddingTop = (Screen.height - sa.yMax) / Screen.height * h;
        safeRoot.style.paddingBottom = sa.yMin / Screen.height * h;
    }
}
