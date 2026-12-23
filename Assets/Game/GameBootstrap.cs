using UnityEngine;
using GeneGearSim;

// M0 placeholder presentation: IMGUI board. Art assets are redesigned from
// scratch in later milestones; this layer never mutates simulation state
// except through commands.
public sealed class GameBootstrap : MonoBehaviour
{
    private Simulation sim;
    private CardId selected = CardId.Sprout;
    private int selectedMod = -1;
    private float acc;
    private int unlockedWave = 1;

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
        sim = new Simulation(12345u);
    }

    private void Update()
    {
        acc += Time.deltaTime;
        while (acc >= Simulation.Dt) { sim.Step(); acc -= (float)Simulation.Dt; }
        if (sim.Phase == Phase.Won && unlockedWave < 2)
        {
            unlockedWave = 2;
            PlayerPrefs.SetInt("gg_m0_unlocked", unlockedWave);
            PlayerPrefs.Save();
        }
    }

    private void OnGUI()
    {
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
        for (int i = 0; i < 4; i++)
            if (GUI.Button(new Rect(10 + i * 150, 78, 140, 28), (selectedMod == i ? "▶" : "") + mods[i]))
                selectedMod = i;

        float ox = 60, oy = 130, cell = 72;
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
                + "\n" + e.Hp.ToString("0"));
        }
        if (sim.Phase != Phase.Playing)
        {
            GUI.Label(new Rect(10, 660, 500, 30),
                sim.Phase == Phase.Won ? "通关！已解锁下一关（存档已写入）" : "核心失守");
            if (GUI.Button(new Rect(10, 695, 160, 34), "再来一局"))
                sim = new Simulation((uint)(12345 + System.Environment.TickCount));
        }
    }
}
