using System.Collections.Generic;
using UnityEngine;
using GeneGearSim;

// M1 placeholder presentation: IMGUI board. Art assets are redesigned from
// scratch in later milestones (proposal, pending review); this layer never
// mutates simulation state except through commands. Icons resolve through
// ArtMap so art direction can be replaced without touching logic.
public sealed class GameBootstrap : MonoBehaviour
{
    private Simulation sim;
    private ProtocolMode mode = ProtocolMode.Symbiosis;
    private CardId selected = CardId.Sprout;
    private int selectedMod = -1;
    private bool recallMode;
    private float acc;
    private int unlockedWave = 1;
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
        NewGame(mode);
    }

    private void NewGame(ProtocolMode m)
    {
        mode = m;
        sim = new Simulation((uint)(12345 + System.Environment.TickCount % 100000), m);
        foreach (CardId c in System.Enum.GetValues(typeof(CardId)))
            if (Simulation.CardInMode(m, c) && c != CardId.PurgeSpore) { selected = c; break; }
        selectedMod = -1; recallMode = false;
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
        modelTimer += Time.deltaTime;
        if (modelTimer > 0.4f) { modelTimer = 0f; SyncModels(); }
        acc += Time.deltaTime;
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

    private void OnGUI()
    {
        var bg = Icon("Art/Background/canyon_wetland");
        if (bg != null) GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), bg, ScaleMode.StretchToFill);
        string[] modeNames = { "共生", "方舟", "观测", "混合" };
        for (int i = 0; i < 4; i++)
            if (GUI.Button(new Rect(10 + i * 90, 8, 82, 26), (mode == (ProtocolMode)i ? "▶" : "") + modeNames[i]))
                NewGame((ProtocolMode)i);
        GUI.Label(new Rect(390, 10, 700, 24),
            "基因齿轮 M1  波次 " + sim.Wave + "/" + sim.TotalWaves +
            "  能量 " + sim.Energy.ToString("0") + "  核心 " + sim.Core +
            "  零件 " + sim.Parts + "  E " + sim.ELevel + "  备战席 " + sim.Bench.Count);

        int idx = 0;
        foreach (CardId c in System.Enum.GetValues(typeof(CardId)))
        {
            if (!Simulation.CardInMode(mode, c)) continue;
            int col = idx % 7, row = idx / 7; idx++;
            string label = Names[c] + " " + Simulation.Cost(c).ToString("0")
                + (sim.CardCooldown[c] > 0 ? " (" + sim.CardCooldown[c].ToString("0") + ")" : "");
            var rect = new Rect(10 + col * 150, 40 + row * 36, 140, 32);
            var icon = Icon(ArtMap.IconPath(c));
            if (icon != null) GUI.DrawTexture(new Rect(rect.x + 2, rect.y + 2, 28, 28), icon);
            if (GUI.Button(rect, (selected == c && selectedMod < 0 && !recallMode ? "▶" : "") + label))
            { selected = c; selectedMod = -1; recallMode = false; }
        }
        float modsY = 40 + ((idx + 6) / 7) * 36 + 4;
        string[] mods = { "光合皮肤G", "神经加速G", "隔离装甲M", "自复制齿轮M" };
        for (int i = 0; i < 4; i++)
            if (GUI.Button(new Rect(10 + i * 150, modsY, 140, 28), (selectedMod == i ? "▶" : "") + mods[i]))
            { selectedMod = i; recallMode = false; }
        if (GUI.Button(new Rect(610, modsY, 140, 28), (recallMode ? "▶" : "") + "回收重部署"))
        { recallMode = true; selectedMod = -1; }

        // 投影渲染：背景图不动，棋盘按原图石砖平台的透视梯形投影。
        // 平台四角（归一化）：TL(.303,.299) TR(.708,.299) BR(.874,.820) BL(.103,.820)
        // 行边界按透视非线性分布，列在每行内线性插值。
        float[] rowEdge = { 0.320f, 0.385f, 0.455f, 0.535f, 0.635f, 0.825f };
        System.Func<float, float, Vector2> Proj = (u, v) =>
        {
            float topX = Mathf.Lerp(0.303f, 0.708f, u);
            float botX = Mathf.Lerp(0.103f, 0.874f, u);
            float x = Mathf.Lerp(topX, botX, v) * Screen.width;
            float y = Mathf.Lerp(0.320f, 0.825f, v) * Screen.height;
            return new Vector2(x, y);
        };
        System.Func<int, int, Vector2> CellCenter = (c, r) =>
        {
            float v = (rowEdge[r] + rowEdge[r + 1]) * 0.5f;
            float vv = (v - 0.320f) / (0.825f - 0.320f);
            return Proj((c + 0.5f) / Simulation.Cols, vv);
        };
        for (int r = 0; r < Simulation.Rows; r++)
            for (int c = 0; c < Simulation.Cols; c++)
            {
                var center = CellCenter(c, r);
                float scale = 0.55f + 0.45f * r / (Simulation.Rows - 1); // 近大远小
                float w = Screen.width * 0.085f * scale, h = Screen.height * 0.085f * scale;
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
                var prevColor = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, u != null ? 0.75f : 0.25f);
                bool clicked = GUI.Button(rect, label);
                GUI.color = prevColor;
                if (clicked)
                {
                    if (recallMode) sim.Apply(Command.Recall(sim.Tick, c, r));
                    else if (selectedMod >= 0) sim.Apply(Command.Equip(sim.Tick, selectedMod, c, r));
                    else sim.Apply(Command.Deploy(sim.Tick, selected, c, r));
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
            GUI.Box(new Rect(x, y + 8, 54, 40),
                (e.Kind == EnemyKind.Prion ? "朊粒" : e.Kind == EnemyKind.Virus ? "噬脑" : "齿轮")
                + (e.MarkLeft > 0 ? "◎" : "") + (e.StunLeft > 0 ? "眩" : "")
                + "\n" + e.Hp.ToString("0"));
        }
        if (sim.Phase != Phase.Playing)
        {
            float sy = Screen.height * 0.84f;
            GUI.Label(new Rect(10, sy, 500, 30),
                sim.Phase == Phase.Won ? "通关！已解锁下一关（存档已写入）" : "核心失守");
            GUI.TextArea(new Rect(10, sy + 32, 640, 220), Review.Generate(sim));
            if (GUI.Button(new Rect(670, sy + 32, 160, 34), "再来一局")) NewGame(mode);
        }
    }
}
