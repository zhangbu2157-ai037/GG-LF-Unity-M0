using UnityEngine;
using GeneGearSim;

// M0 placeholder presentation: IMGUI board. Art assets are redesigned from
// scratch in later milestones; this layer never mutates simulation state
// except through commands.
public sealed class GameBootstrap : MonoBehaviour
{
    private const string UnlockKey = "gg_m0_unlocked";
    private const float LayoutWidth = 720f;
    private const float BoardLeft = 60f, BoardTop = 130f, BoardCell = 72f;

    // The board is 7 columns x 5 rows in M0; keep the result controls just
    // below it so the layout still fits after the board was rotated.
    private static float LayoutHeight { get { return BoardTop + Simulation.Rows * BoardCell + 95f; } }

    private Simulation sim;
    private CardId selected = CardId.Sprout;
    private int selectedMod = -1;
    private float acc;
    private int unlockedWave = 1;

    private void Awake()
    {
        EnsureClearCamera();
    }

    private void Start()
    {
        unlockedWave = Mathf.Max(1, PlayerPrefs.GetInt(UnlockKey, 1));
        sim = new Simulation(12345u);
    }

    // The board is IMGUI and has no world geometry. A camera with an empty
    // culling mask is still required to clear the backbuffer every frame.
    // Without one, an editor/player build leaves old IMGUI pixels on screen
    // and the old board overlaps the live one.
    private void EnsureClearCamera()
    {
        if (GetComponentInChildren<Camera>() != null) return;
        var cameraObject = new GameObject("M0 Clear Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(transform, false);
        var clearCamera = cameraObject.AddComponent<Camera>();
        clearCamera.clearFlags = CameraClearFlags.SolidColor;
        clearCamera.backgroundColor = new Color(0.055f, 0.075f, 0.065f, 1f);
        clearCamera.cullingMask = 0;
        clearCamera.orthographic = true;
        clearCamera.depth = -100f;
        clearCamera.allowHDR = false;
        clearCamera.allowMSAA = false;
        if (FindAnyObjectByType<AudioListener>() == null) cameraObject.AddComponent<AudioListener>();
    }

    private void Update()
    {
        acc += Time.deltaTime;
        while (acc >= Simulation.Dt) { sim.Step(); acc -= (float)Simulation.Dt; }
        if (sim.Phase == Phase.Won && unlockedWave < 2)
        {
            unlockedWave = 2;
            PlayerPrefs.SetInt(UnlockKey, unlockedWave);
            PlayerPrefs.Save();
        }
    }

    private void NewGame()
    {
        sim = new Simulation((uint)(12345 + System.Environment.TickCount));
        acc = 0f;
        selected = CardId.Sprout;
        selectedMod = -1;
    }

    private void OnGUI()
    {
        // Keep the placeholder board readable on both a 1080p and a small
        // Game view. GUI.matrix scales IMGUI's hit testing together with pixels.
        float layoutHeight = LayoutHeight;
        float scale = Mathf.Clamp(Mathf.Min(Screen.width / LayoutWidth, Screen.height / layoutHeight), 0.6f, 2.5f);
        float offsetX = Mathf.Max(0f, (Screen.width - LayoutWidth * scale) * 0.5f);
        float offsetY = Mathf.Max(0f, (Screen.height - layoutHeight * scale) * 0.5f);
        Matrix4x4 previousMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3(offsetX, offsetY, 0f), Quaternion.identity, new Vector3(scale, scale, 1f));

        if (sim == null) { GUI.matrix = previousMatrix; return; }
        if (sim.Parts <= 0) selectedMod = -1;

        GUI.Label(new Rect(10, 10, 900, 24),
            "基因齿轮 M0 共生闭环  波次 " + sim.Wave + "/" + Simulation.TotalWaves +
            "  能量 " + sim.Energy.ToString("0") + "  核心 " + sim.Core +
            "  改造零件 " + sim.Parts + "  解锁 " + unlockedWave);
        string[] cards = { "光合增幅器 50", "芽孢射手 20", "实木壁垒 50", "净化粉末 50" };
        for (int i = 0; i < 4; i++)
        {
            var c = (CardId)i;
            string label = cards[i] + (sim.CardCooldown[c] > 0 ? " (" + sim.CardCooldown[c].ToString("0") + ")" : "");
            if (GUI.Button(new Rect(10 + i * 150, 40, 140, 32), (selected == c && selectedMod < 0 ? "▶" : "") + label))
            { selected = c; selectedMod = -1; }
        }
        string[] mods = { "光合皮肤G", "神经加速G", "隔离装甲M", "自复制齿轮M" };
        bool wasEnabled = GUI.enabled;
        GUI.enabled = sim.Parts > 0;
        for (int i = 0; i < 4; i++)
            if (GUI.Button(new Rect(10 + i * 150, 78, 140, 28), (selectedMod == i ? "▶" : "") + mods[i]))
                selectedMod = i;
        GUI.enabled = wasEnabled;

        float ox = BoardLeft, oy = BoardTop, cell = BoardCell;
        for (int r = 0; r < Simulation.Rows; r++)
            for (int c = 0; c < Simulation.Cols; c++)
            {
                var rect = new Rect(ox + c * cell, oy + r * cell, cell - 4, cell - 4);
                var u = sim.UnitAt(c, r);
                string label = sim.Grey[c, r] ? "灰腐\n" : "";
                if (u != null)
                    label += (u.Card == CardId.SymAmp ? "增幅" : u.Card == CardId.Sprout ? "芽孢" : "壁垒")
                        + "\n" + u.Hp.ToString("0")
                        + (u.ModG != null ? "\nG" : "") + (u.ModM != null ? " M" : "");
                if (GUI.Button(rect, label))
                {
                    if (selectedMod >= 0) sim.Apply(Command.Equip(sim.Tick, selectedMod, c, r));
                    else sim.Apply(Command.Deploy(sim.Tick, selected, c, r));
                }
            }
        foreach (var e in sim.Enemies)
        {
            float x = ox + (float)e.X * cell, y = oy + e.Row * cell;
            GUI.Box(new Rect(x, y + 8, 54, 40),
                (e.Kind == EnemyKind.Prion ? "朊粒" : e.Kind == EnemyKind.Virus ? "噬脑" : "齿轮")
                + "\n" + e.Hp.ToString("0") + (e.Inherited.Count > 0 ? " P" + e.Inherited.Count : ""));
        }
        if (sim.Phase != Phase.Playing)
        {
            float statusY = oy + Simulation.Rows * cell + 18f;
            GUI.Label(new Rect(10, statusY, 500, 30),
                sim.Phase == Phase.Won ? "通关！已解锁下一关（存档已写入）" : "核心失守");
            if (GUI.Button(new Rect(10, statusY + 35f, 160, 34), "再来一局")) NewGame();
        }

        GUI.matrix = previousMatrix;
    }
}
