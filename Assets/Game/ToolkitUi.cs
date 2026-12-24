using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using GeneGearSim;
using GeneGearSim.Canonical;

// GG-LF 原版 UI 复刻（原生 UI Toolkit 版，2026-12-24 用户决策：
// 移动端未来要支持，弃 WebView/IMGUI 路线，战场保持 3D 模型+透视投影）。
// 本版接 Canonical 全规则模拟（GeneGearSim.Canonical.CanonicalSimulation），
// 旧 M1 Simulation 已删，界面只读 host.Sim 并通过 host 方法回传操作。
//
// 实现选择（说明）：
// - 运行时代码构建界面（UIDocument + PanelSettings 全部代码创建），
//   不用 UXML/USS 资产，避免资产引用与 .meta 同步问题；样式全部走
//   代码 style（VisualElement.style），色板/文案取自 gg-lf-github
//   index.html + styles.css + src/data.js。
// - 战场点击：UI Toolkit 全屏透明层（boardLayer）捕获 PointerDown，
//   换算成 Unity 屏幕坐标（原点左下，与 Input.mousePosition 一致）后
//   交 GameBootstrap.ScreenToCell 做与渲染相同的投影逆换算，再
//   host.BoardClicked(col, row)。所有面板都在该层之上，先收到事件，
//   战场区域无面板遮挡时点击落到透明层。触摸与鼠标统一走指针事件。
// - 单位/敌人标签与血条保留 IMGUI 绘制层（GameBootstrap.OnGUI 只画
//   不收点击）：标签每帧跟随投影坐标，IMGUI 即时绘制最简单。
// - 移动端预留：PanelSettings ScaleWithScreenSize（参考分辨率
//   1600x900，match 0.5），按钮最小触控高度 44，根容器按
//   Screen.safeArea 做 padding 占位（刘海/手势条）。
// - Refresh() 由 host 每帧（或状态变化时）调用：顶栏/卡牌冷却等
//   文本直接刷新；卡牌库、改造仓库、备战席只在内容签名变化时重建，
//   避免每帧 Clear 打断点击与滚动。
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

    // CardDef.Faction 字符串 → 阵营色（plant/human/third/其余按混沌金）。
    private static Color CardFactionColor(string faction)
    {
        if (faction == "plant") return Plant;
        if (faction == "human") return Human;
        if (faction == "third") return Third;
        return Chaos;
    }

    private sealed class CardRowRefs
    {
        public Button Btn;
        public Label Sub;
        public Label Cost;
    }

    private GameBootstrap host;
    private VisualElement root, safeRoot, titleScreen, gameScreen, pauseOverlay, endOverlay, helpOverlay;
    private VisualElement inspectorPanel, modGrid;
    private Label titleStartLabel, resEnergy, resCore, resParts, topMeta, waveLabel;
    private Label coachLabel, errorLabel;
    private Label inspectorTitle, inspectorBody, endSeal, endKicker, endTitle, endBody, gearTitle;
    private Button pauseBtn, speedBtn, recallBtn, startWaveBtn;
    private readonly List<Button> factionCards = new List<Button>();
    private readonly List<Button> benchSlots = new List<Button>();
    private readonly int[] benchSlotUnitIds = new int[5];
    private ScrollView cardScrollView;
    private readonly Dictionary<string, CardRowRefs> cardRows = new Dictionary<string, CardRowRefs>();
    private readonly Dictionary<string, Button> modBtns = new Dictionary<string, Button>();
    private string builtCardSignature = "";
    private string builtModSignature = "";
    private string builtBenchSignature = "";
    private string builtEndSignature = "";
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
        var l = new Label(text ?? "");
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
        b.style.whiteSpace = WhiteSpace.Normal;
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
    private int Mode() { return Mathf.Clamp(host.ModeIndex, 0, 3); }
    private static string ModDisplayName(string modId)
    {
        if (string.IsNullOrEmpty(modId)) return "空";
        ModDef def;
        if (GameData.Mods.TryGetValue(modId, out def) && def != null)
            return def.Name + " " + def.Slot;
        return modId;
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
        string[,] factData = { { "10", "波次 · 混沌无尽" }, { "备战", "部署后开波" }, { "5", "备战席" } };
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
        var foot = L("鼠标/触控    Canonical 全规则模拟    独立分支 · feature/lawn-fragments", 11, Dim);
        foot.style.marginTop = 16;
        hero.Add(foot);
        content.Add(hero);

        var points = new VisualElement(); points.pickingMode = PickingMode.Ignore;
        points.style.flexGrow = 1f; points.style.marginLeft = 36;
        var heading = Row();
        heading.Add(L("选择起点", 24, TextCol, true));
        heading.Add(L("  CHOOSE A STARTING POINT", 11, Dim));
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
        note.Add(L("每波前有备战阶段，布防完成后可提前开波；十波结束后核心仍存活即通关。" +
                   "三种协议各通关 1 次后渗入第四张【混沌协议】：三系卡池同场、无尽扩张，地图最大 15×15。" +
                   "每次失败还会让标题的一个字角腐化。", 11, Dim));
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
        resEnergy = ResourceBlock(topbar, "能量 ENERGY", Plant);
        resCore = ResourceBlock(topbar, "核心 CORE", Chaos);
        resParts = ResourceBlock(topbar, "改造零件 PARTS", Danger);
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
        // 可滚动卡牌库：Canonical 卡池（混沌三系同场）全部可达。
        cardScrollView = new ScrollView(ScrollViewMode.Vertical);
        cardScrollView.style.flexGrow = 1f;
        cardScrollView.style.marginTop = 8;
        cardScrollView.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
        rail.Add(cardScrollView);

        gearTitle = L("改造仓库  GEARS", 14, TextCol, true);
        gearTitle.style.marginTop = 12;
        rail.Add(gearTitle);
        // 仓库改造按钮区：内容随 Warehouse 去重计数重建（见 RebuildModButtons）。
        modGrid = new VisualElement();
        modGrid.style.flexDirection = FlexDirection.Row;
        modGrid.style.flexWrap = Wrap.Wrap;
        modGrid.style.flexShrink = 0f;
        modGrid.pickingMode = PickingMode.Ignore;
        rail.Add(modGrid);
        recallBtn = Btn("回收重部署（备战席）", 14, TextCol, Panel, Line, () => host.ToggleRecall());
        recallBtn.style.marginTop = 10;
        rail.Add(recallBtn);
    }

    private void RebuildCardRows(CanonicalSimulation sim)
    {
        cardScrollView.Clear();
        cardRows.Clear();
        foreach (CardSlot slot in sim.Cards)
        {
            if (slot == null || slot.Def == null || string.IsNullOrEmpty(slot.DefId)) continue;
            string defId = slot.DefId;
            CardDef def = slot.Def;
            var row = new Button(() => host.SelectCard(defId));
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 56f; // 触控友好
            row.style.marginBottom = 6f;
            row.style.backgroundColor = Panel;
            row.tooltip = def.Desc ?? "";
            SetBorder(row, Line, 1f);
            Pad(row, 6, 10, 6, 8);
            var icon = new VisualElement();
            icon.style.width = 38f; icon.style.height = 38f;
            icon.style.flexShrink = 0f;
            icon.style.alignItems = Align.Center;
            icon.style.justifyContent = Justify.Center;
            icon.pickingMode = PickingMode.Ignore;
            var tex = host.IconTexture("Art/Placeholder/" + defId);
            if (tex != null) icon.style.backgroundImage = new StyleBackground(tex);
            else icon.Add(L("◆", 20, CardFactionColor(def.Faction), true));
            row.Add(icon);
            var texts = new VisualElement(); texts.pickingMode = PickingMode.Ignore;
            texts.style.marginLeft = 10; texts.style.flexGrow = 1f;
            texts.Add(L(def.Name, 15, TextCol, true));
            var sub = L("就绪", 11, Dim);
            texts.Add(sub);
            row.Add(texts);
            var cost = L(def.Cost.ToString("0"), 16, Plant, true);
            row.Add(cost);
            cardScrollView.Add(row);
            cardRows[defId] = new CardRowRefs { Btn = row, Sub = sub, Cost = cost };
        }
    }

    private void RebuildModButtons(CanonicalSimulation sim)
    {
        modGrid.Clear();
        modBtns.Clear();
        // 去重计数，保持仓库中首次出现的顺序。
        var order = new List<string>();
        var counts = new Dictionary<string, int>();
        foreach (string modId in sim.Warehouse)
        {
            if (string.IsNullOrEmpty(modId)) continue;
            int n;
            if (counts.TryGetValue(modId, out n)) counts[modId] = n + 1;
            else { counts[modId] = 1; order.Add(modId); }
        }
        if (order.Count == 0)
        {
            var empty = L("暂无改造零件 · 肃清波次、回收残骸或击杀继承者获得", 11, Dim);
            empty.style.marginTop = 8;
            modGrid.Add(empty);
            return;
        }
        foreach (string modId in order)
        {
            string id = modId;
            var b = Btn(ModDisplayName(id) + " ×" + counts[id], 12, TextCol, Panel, Line,
                        () => host.SelectMod(id));
            b.style.width = Length.Percent(49f);
            b.style.marginRight = Length.Percent(1f);
            b.style.marginTop = 8;
            ModDef def;
            if (GameData.Mods.TryGetValue(id, out def) && def != null)
                b.tooltip = def.Desc ?? "";
            modGrid.Add(b);
            modBtns[id] = b;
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
            int idx = i;
            benchSlotUnitIds[i] = -1;
            // 槽位本身是按钮（58×58 触控尺寸）；点击已占用槽选中该单位，
            // 再点战场格重新部署。空槽点击无操作。
            var slot = new Button(() =>
            {
                int unitId = benchSlotUnitIds[idx];
                if (unitId > 0) host.SelectBench(unitId);
            });
            slot.style.width = 58f; slot.style.height = 58f;
            slot.style.minHeight = 44f;
            slot.style.marginRight = 8f;
            slot.style.alignItems = Align.Center;
            slot.style.justifyContent = Justify.Center;
            slot.style.backgroundColor = Panel;
            SetBorder(slot, Line, 1f);
            Pad(slot, 4, 4, 4, 4);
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
        errorLabel = L("", 13, Danger, true);
        coach.Add(errorLabel);
        gameScreen.Add(coach);

        // 开始波次：仅备战（Prep）阶段显示，位于教练条上方右侧。
        startWaveBtn = Btn("开始波次  ▶", 16, Hex(0x0B, 0x22, 0x0F), Plant, Plant,
                           () => host.StartWaveNow());
        startWaveBtn.style.position = Position.Absolute;
        startWaveBtn.style.right = 290; startWaveBtn.style.bottom = 88;
        startWaveBtn.style.minWidth = 220f; startWaveBtn.style.minHeight = 52f;
        gameScreen.Add(startWaveBtn);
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
        var close = Btn("×", 15, TextCol, Panel, Line, () => host.CloseInspector());
        close.style.minWidth = 44f;
        head.Add(close);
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
        var restart = Btn("重新开始", 14, TextCol, Panel, Line, () => host.Restart());
        restart.style.flexGrow = 1f;
        row.Add(restart);
        var help = Btn("玩法", 14, TextCol, Panel, Line, () => host.SetHelp(true));
        help.style.flexGrow = 1f; help.style.marginLeft = 12;
        row.Add(help);
        card.Add(row);
        var back = Btn("返回主菜单", 14, TextCol, Panel, Line, () => host.BackToTitle());
        back.style.marginTop = 12;
        card.Add(back);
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
        var close = Btn("×", 16, TextCol, Panel, Line, () => host.SetHelp(false));
        close.style.minWidth = 44f;
        head.Add(close);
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
            { "01 备战与布防", "每波前进入备战阶段：点击右侧卡牌库里的卡牌，再点草坪格部署；布防完成后点「开始波次」提前开波，倒计时结束也会自动开波。冷却中的卡也能预选，能量不足或冷却中卡面变灰。" },
            { "02 三系打法", "共生靠相邻提高共生等级，方舟靠电能增幅器共享强化等级 E，观测靠节点光束与标记。顶栏显示能量与每秒变化、核心、改造零件数和 E。" },
            { "03 改造仓库", "肃清波次、回收残骸、击杀继承者可把改造零件收进仓库（右侧按种类计数）。点击零件再点单位安装到基因槽 G / 机械槽 M；双槽贴满稳定性跌破 40 触发过载，生命持续流失至 10%。" },
            { "04 备战席与回收", "点「回收重部署」再点场上单位，单位进入备战席（5 席），保留生命与改造；点备战席槽位选中，再点草坪格重新部署。过载单位不可进备战席。" },
            { "05 食脑与继承", "病毒扑向低生命单位，带改造者更早被盯上；读条完成单位死亡、改造被敌人继承。击杀携带改造的敌人可夺回零件。" },
            { "06 地形与扩张", "灰腐格扩散并压制能量，净化手段可清理。无尽模式地图随波次扩张，最大 15×15 锁定。" },
            { "07 胜负与结算", "撑过全部波次即胜利；敌人漏过核心扣完整度，核心归零即失败。结算页给出得分、击杀、漏怪与复盘。" },
            { "08 界面", "顶栏暂停/速度/简报/返回标题；右侧卡牌库与改造仓库；左下备战席与教练提示；点场上单位打开检查器查看生命、护盾、稳定性与改造。" },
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

    // ---------- 战场指针 → 格子（投影逆换算由 GameBootstrap 提供）----------
    private void OnBoardPointerDown(PointerDownEvent evt)
    {
        if (host == null || host.OnTitle || host.Paused || host.ShowHelp) return;
        var sim = host.Sim;
        if (sim == null) return;
        if (sim.Phase != SimPhase.Prep && sim.Phase != SimPhase.Wave) return;
        if (evt.button != 0) return; // 只处理主键/触摸；右键取消由 host 处理
        float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
        if (w <= 0 || h <= 0 || Screen.width <= 0 || Screen.height <= 0) return;
        // evt.position 是面板坐标（原点左上）；换算为 Unity 屏幕坐标
        // （原点左下，与 Input.mousePosition 一致）再交给 ScreenToCell。
        var screenPos = new Vector2(
            evt.position.x / w * Screen.width,
            Screen.height - evt.position.y / h * Screen.height);
        int col, row;
        if (GameBootstrap.ScreenToCell(screenPos, sim.Rows, sim.Cols, out col, out row))
            host.BoardClicked(col, row);
    }

    // ---------- 状态刷新 ----------
    public void Refresh()
    {
        if (!built || host == null) return;
        ApplySafeArea();
        var sim = host.Sim;
        bool ended = sim != null && (sim.Phase == SimPhase.Won || sim.Phase == SimPhase.Lost);
        titleScreen.style.display = host.OnTitle ? DisplayStyle.Flex : DisplayStyle.None;
        gameScreen.style.display = host.OnTitle ? DisplayStyle.None : DisplayStyle.Flex;
        pauseOverlay.style.display = !host.OnTitle && host.Paused && !host.ShowHelp && !ended
            ? DisplayStyle.Flex : DisplayStyle.None;
        endOverlay.style.display = !host.OnTitle && ended && !host.ShowHelp
            ? DisplayStyle.Flex : DisplayStyle.None;
        helpOverlay.style.display = host.ShowHelp ? DisplayStyle.Flex : DisplayStyle.None;

        // 开始界面选中态
        int mode = Mode();
        for (int i = 0; i < factionCards.Count; i++)
        {
            bool sel = mode == i;
            factionCards[i].style.backgroundColor = sel ? Panel2 : Panel;
            SetBorder(factionCards[i], sel ? FactionColor(i) : Line, sel ? 2f : 1f);
        }
        titleStartLabel.text = "以" + GameBootstrap.FactionNames[mode] + "开始  →";

        if (host.OnTitle || sim == null) return;

        // 卡牌库：卡池签名（模式+卡 id 序列）变化才重建，冷却/费用逐帧刷新。
        string cardSig = mode + "|" + string.Join(",", CardIds(sim));
        if (cardSig != builtCardSignature)
        {
            builtCardSignature = cardSig;
            RebuildCardRows(sim);
        }
        string modSig = ModSignature(sim);
        if (modSig != builtModSignature)
        {
            builtModSignature = modSig;
            RebuildModButtons(sim);
        }
        string benchSig = BenchSignature(sim);
        if (benchSig != builtBenchSignature)
        {
            builtBenchSignature = benchSig;
            RebuildBenchSlots(sim);
        }

        double eps = sim.EnergyPerSecond();
        resEnergy.text = sim.Energy.ToString("0") + "  (" + (eps >= 0 ? "+" : "") + eps.ToString("0.0") + "/s)";
        resCore.text = sim.Core.ToString("0") + " / " + sim.CoreMax.ToString("0");
        resParts.text = sim.Warehouse.Count.ToString();
        topMeta.text = "E " + sim.ELevel + "   备战席 " + sim.Bench.Count + " / 5" +
                       "   单位 " + sim.Units.Count + "   敌人 " + sim.Enemies.Count +
                       "   得分 " + sim.Score;
        waveLabel.text = WaveText(sim);
        pauseBtn.text = host.Paused ? "▶" : "Ⅱ";
        speedBtn.text = host.Speed + "×";
        coachLabel.text = host.CoachText ?? "";
        errorLabel.text = string.IsNullOrEmpty(sim.LastError) ? "" : "⚠ " + sim.LastError;
        errorLabel.style.display = string.IsNullOrEmpty(sim.LastError)
            ? DisplayStyle.None : DisplayStyle.Flex;
        gearTitle.text = "改造仓库  GEARS · 零件 " + sim.Warehouse.Count;

        bool prep = sim.Phase == SimPhase.Prep;
        startWaveBtn.style.display = prep ? DisplayStyle.Flex : DisplayStyle.None;
        if (prep)
            startWaveBtn.text = "开始第 " + (sim.WaveIndex + 1) + " 波  ▶  剩 " +
                                Math.Max(0, sim.PrepRemaining).ToString("0") + "s";

        foreach (CardSlot slot in sim.Cards)
        {
            if (slot == null || slot.Def == null) continue;
            CardRowRefs refs;
            if (!cardRows.TryGetValue(slot.DefId, out refs)) continue;
            bool sel = host.SelectedCardId == slot.DefId &&
                       string.IsNullOrEmpty(host.SelectedModId) && !host.RecallMode &&
                       host.BenchSelectedId <= 0;
            refs.Btn.style.backgroundColor = sel ? Panel2 : Panel;
            SetBorder(refs.Btn, sel ? CardFactionColor(slot.Def.Faction) : Line, sel ? 2f : 1f);
            double cost = sim.EffectiveCost(slot.Def);
            bool affordable = sim.Energy >= cost;
            bool ready = slot.Cooldown <= 0;
            refs.Cost.text = cost.ToString("0");
            refs.Cost.style.color = affordable ? Plant : Danger;
            refs.Btn.style.opacity = ready && affordable ? 1f : 0.6f;
            string kind = string.IsNullOrEmpty(slot.Def.Kind) ? "" : " · " + slot.Def.Kind;
            string costNote = Math.Abs(cost - slot.Def.Cost) > 0.5
                ? " · 原价 " + slot.Def.Cost.ToString("0") : "";
            refs.Sub.text = !ready
                ? "冷却 " + slot.Cooldown.ToString("0") + "s" + kind + costNote
                : affordable ? "就绪" + kind + costNote : "能量不足" + kind + costNote;
        }
        foreach (var kv in modBtns)
        {
            bool sel = host.SelectedModId == kv.Key;
            kv.Value.style.backgroundColor = sel ? Panel2 : Panel;
            SetBorder(kv.Value, sel ? Chaos : Line, sel ? 2f : 1f);
        }
        recallBtn.text = host.RecallMode ? "回收中 · 点场上单位（再点取消）" : "回收重部署（备战席）";
        recallBtn.style.backgroundColor = host.RecallMode ? Panel2 : Panel;
        SetBorder(recallBtn, host.RecallMode ? Human : Line, host.RecallMode ? 2f : 1f);

        RefreshInspector(sim);
        if (ended) RefreshEnd(sim);
    }

    private static List<string> CardIds(CanonicalSimulation sim)
    {
        var ids = new List<string>();
        foreach (CardSlot slot in sim.Cards)
            if (slot != null && !string.IsNullOrEmpty(slot.DefId)) ids.Add(slot.DefId);
        return ids;
    }

    private static string ModSignature(CanonicalSimulation sim)
    {
        var counts = new Dictionary<string, int>();
        var order = new List<string>();
        foreach (string modId in sim.Warehouse)
        {
            if (string.IsNullOrEmpty(modId)) continue;
            int n;
            if (counts.TryGetValue(modId, out n)) counts[modId] = n + 1;
            else { counts[modId] = 1; order.Add(modId); }
        }
        var parts = new List<string>();
        foreach (string id in order) parts.Add(id + "x" + counts[id]);
        return string.Join(",", parts.ToArray());
    }

    private string BenchSignature(CanonicalSimulation sim)
    {
        var parts = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            if (i < sim.Bench.Count && sim.Bench[i] != null)
            {
                var u = sim.Bench[i];
                parts.Add(u.Id + ":" + u.Hp.ToString("0") + ":" +
                          (host.BenchSelectedId == u.Id ? "1" : "0"));
            }
            else parts.Add("-");
        }
        return string.Join(",", parts.ToArray());
    }

    private void RebuildBenchSlots(CanonicalSimulation sim)
    {
        for (int i = 0; i < benchSlots.Count; i++)
        {
            var slotBtn = benchSlots[i];
            slotBtn.Clear();
            benchSlotUnitIds[i] = -1;
            if (i < sim.Bench.Count && sim.Bench[i] != null)
            {
                var u = sim.Bench[i];
                benchSlotUnitIds[i] = u.Id;
                bool sel = host.BenchSelectedId == u.Id;
                slotBtn.style.backgroundColor = sel ? Panel2 : Panel;
                SetBorder(slotBtn, sel ? FactionColor(Mode()) : Line, sel ? 2f : 1f);
                string name = u.Def != null && !string.IsNullOrEmpty(u.Def.Name) ? u.Def.Name : "?";
                slotBtn.Add(L(name.Length > 4 ? name.Substring(0, 4) : name, 12, TextCol, true));
                slotBtn.Add(L(u.Hp.ToString("0") + " HP", 10, Dim));
            }
            else
            {
                slotBtn.style.backgroundColor = Panel;
                SetBorder(slotBtn, Line, 1f);
                slotBtn.Add(L("空", 12, Dim));
            }
        }
    }

    private void RefreshInspector(CanonicalSimulation sim)
    {
        var insp = host.Inspected;
        if (insp == null || insp.Hp <= 0)
        {
            inspectorPanel.style.display = DisplayStyle.None;
            return;
        }
        inspectorPanel.style.display = DisplayStyle.Flex;
        SetBorder(inspectorPanel,
                  insp.Def != null ? CardFactionColor(insp.Def.Faction) : FactionColor(Mode()), 1f);
        inspectorTitle.text = insp.Def != null ? insp.Def.Name : "单位";
        bool onBench = sim.Bench.Contains(insp);
        string where = onBench ? "备战席"
            : insp.Row >= 0 && insp.Col >= 0
                ? "位置 " + (insp.Col + 1) + "," + (insp.Row + 1) : "场上";
        inspectorBody.text =
            (insp.Def != null && !string.IsNullOrEmpty(insp.Def.En) ? insp.Def.En + "\n" : "") +
            "生命 " + insp.Hp.ToString("0") + " / " + insp.MaxHp.ToString("0") +
            "\n护盾 " + insp.Shield.ToString("0") +
            "\n稳定性 " + insp.Stability.ToString("0") + (insp.Stability < 40 ? "（过载）" : "") +
            "\n基因槽 " + ModDisplayName(insp.ModG) +
            "\n机械槽 " + ModDisplayName(insp.ModM) +
            "\n" + where +
            (insp.Def != null && !string.IsNullOrEmpty(insp.Def.Desc) ? "\n\n" + insp.Def.Desc : "");
    }

    private static string WaveText(CanonicalSimulation sim)
    {
        string total = sim.WaveIndex < sim.TotalWaves ? sim.TotalWaves.ToString("00") : "∞";
        switch (sim.Phase)
        {
            case SimPhase.Prep:
                return "备战  第 " + (sim.WaveIndex + 1).ToString("00") + " / " + total +
                       " 波 · " + Math.Max(0, sim.PrepRemaining).ToString("0") + "s";
            case SimPhase.Wave:
                return "交战  " + (sim.WaveIndex + 1).ToString("00") + " / " + total;
            case SimPhase.Won:
                return "结算  胜利";
            default:
                return "结算  失守";
        }
    }

    private void RefreshEnd(CanonicalSimulation sim)
    {
        bool won = sim.Phase == SimPhase.Won;
        string sig = Mode() + "|" + sim.Phase + "|" + sim.Score + "|" + sim.StatKills + "|" + sim.StatLeaks;
        if (sig == builtEndSignature) return;
        builtEndSignature = sig;
        endSeal.text = won ? "✓" : "✕";
        endSeal.style.color = won ? Plant : Danger;
        endKicker.text = won ? "SECTOR SECURED" : "SECTOR LOST";
        endTitle.text = won ? "草坪守住了" : "核心失守";
        var lines = new List<string>
        {
            "协议：" + GameBootstrap.FactionNames[Mode()],
            "得分：" + sim.Score,
            "肃清波次：" + sim.ClearedWave + " / " + sim.TotalWaves,
            "击杀：" + sim.StatKills + "    漏怪：" + sim.StatLeaks,
            "核心完整度：" + sim.Core.ToString("0") + " / " + sim.CoreMax.ToString("0") +
                "    剩余能量：" + sim.Energy.ToString("0"),
            "场上单位：" + sim.Units.Count + "    备战席：" + sim.Bench.Count +
                "    仓库零件：" + sim.Warehouse.Count + "    E：" + sim.ELevel,
            "",
            "复盘：",
        };
        if (won)
        {
            lines.Add(sim.StatLeaks == 0
                ? "零漏怪通关，防线完整。可以挑战更高协议或混沌无尽，冲击得分。"
                : "核心守住了，但有 " + sim.StatLeaks + " 次漏怪。下次在备战阶段先补齐漏怪的行，再提前开波换取节奏。");
            if (sim.Warehouse.Count > 0)
                lines.Add("仓库还剩 " + sim.Warehouse.Count + " 个改造零件未用——更早安装能把优势滚起来，注意双槽稳定性别跌破 40。");
        }
        else
        {
            lines.Add("在第 " + (sim.WaveIndex + 1) + " 波失守，已肃清 " + sim.ClearedWave + " 波。");
            lines.Add(sim.StatLeaks > 0
                ? "漏怪 " + sim.StatLeaks + " 次是核心掉血的主因：检查每行前排与减速/控制覆盖，备战阶段优先补空行。"
                : "没有漏怪却失守，多半是精英直接拆核心：提前留能量与战术卡应对精英波。");
            if (sim.Bench.Count > 0)
                lines.Add("备战席还有 " + sim.Bench.Count + " 个单位没上场——回收后记得及时重新部署。");
            if (sim.Warehouse.Count > 0)
                lines.Add("仓库积压 " + sim.Warehouse.Count + " 个零件：改造装到主力身上才有价值，单槽安装不会触发过载。");
        }
        endBody.text = string.Join("\n", lines.ToArray());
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
