using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Unity 辅助创建单位 3D 模型（提案版，待评审、可推翻）：
// 菜单 GeneGear/Build Unit Models (Idle/Attack/Wounded)
// 为每个单位程序化搭建低多边形写实向模型（躯干/头部/武器/协议特征件），
// 并生成 Idle / Attack / Wounded 三个姿态变体节点，可在 Scene 视图逐个评审。
// 删除 UnitModels 根节点即全部推翻，不影响模拟逻辑。
public static class UnitModelBuilder
{
    private struct Spec { public string Name; public Color Main; public Color Accent; public int Kind; }
    // Kind: 0 植物 1 机械 2 观测 3 敌人
    private static readonly Spec[] Units =
    {
        new Spec{Name="SymAmp_光合增幅器", Main=new Color(0.25f,0.55f,0.25f), Accent=new Color(0.9f,0.85f,0.4f), Kind=0},
        new Spec{Name="Sprout_芽孢射手", Main=new Color(0.3f,0.65f,0.3f), Accent=new Color(0.6f,0.9f,0.5f), Kind=0},
        new Spec{Name="WoodWall_实木壁垒", Main=new Color(0.45f,0.32f,0.2f), Accent=new Color(0.3f,0.5f,0.25f), Kind=0},
        new Spec{Name="Purge_净化粉末", Main=new Color(0.7f,0.85f,0.6f), Accent=new Color(1f,1f,0.9f), Kind=0},
        new Spec{Name="Vine_藤网编织者", Main=new Color(0.2f,0.5f,0.3f), Accent=new Color(0.5f,0.8f,0.4f), Kind=0},
        new Spec{Name="OilWell_石油矿井", Main=new Color(0.35f,0.35f,0.4f), Accent=new Color(0.9f,0.6f,0.2f), Kind=1},
        new Spec{Name="Infantry_动员步兵", Main=new Color(0.4f,0.45f,0.55f), Accent=new Color(0.85f,0.7f,0.3f), Kind=1},
        new Spec{Name="Sniper_狙击手", Main=new Color(0.3f,0.35f,0.45f), Accent=new Color(0.9f,0.3f,0.25f), Kind=1},
        new Spec{Name="ElecAmp_电能增幅器", Main=new Color(0.3f,0.4f,0.6f), Accent=new Color(0.4f,0.8f,1f), Kind=1},
        new Spec{Name="Shield_电磁护盾兵", Main=new Color(0.35f,0.5f,0.65f), Accent=new Color(0.5f,0.9f,1f), Kind=1},
        new Spec{Name="SpaceAcc_空间蓄能器", Main=new Color(0.4f,0.3f,0.6f), Accent=new Color(0.8f,0.6f,1f), Kind=2},
        new Spec{Name="Marker_标记观察者", Main=new Color(0.45f,0.35f,0.65f), Accent=new Color(1f,0.5f,0.8f), Kind=2},
        new Spec{Name="Frequency_频域观察者", Main=new Color(0.35f,0.3f,0.55f), Accent=new Color(0.6f,0.9f,1f), Kind=2},
        new Spec{Name="PhaseAnchor_相位锚", Main=new Color(0.5f,0.45f,0.7f), Accent=new Color(0.9f,0.9f,1f), Kind=2},
        new Spec{Name="Prion_朊粒幂虫", Main=new Color(0.55f,0.4f,0.35f), Accent=new Color(0.8f,0.3f,0.3f), Kind=3},
        new Spec{Name="Virus_噬脑病毒", Main=new Color(0.5f,0.3f,0.55f), Accent=new Color(0.9f,0.4f,0.9f), Kind=3},
        new Spec{Name="GearHost_齿轮宿主", Main=new Color(0.4f,0.38f,0.35f), Accent=new Color(0.85f,0.65f,0.3f), Kind=3},
    };

    [MenuItem("GeneGear/Build Unit Models (Idle/Attack/Wounded)")]
    public static void Build()
    {
        var old = GameObject.Find("UnitModels");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("UnitModels");
        string[] states = { "Idle", "Attack", "Wounded" };
        for (int i = 0; i < Units.Length; i++)
        {
            var unitRoot = new GameObject(Units[i].Name);
            unitRoot.transform.SetParent(root.transform);
            unitRoot.transform.position = new Vector3((i % 6) * 2.2f - 5.5f, 0f, (i / 6) * 2.6f);
            for (int s = 0; s < 3; s++)
            {
                var node = BuildOne(Units[i], s);
                node.name = states[s];
                node.transform.SetParent(unitRoot.transform);
                node.transform.localPosition = new Vector3((s - 1) * 0.75f, 0f, 0f);
            }
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        Debug.Log("Unit models built: " + Units.Length + " units x Idle/Attack/Wounded. Save scene to keep.");
    }

    private static GameObject BuildOne(Spec spec, int state)
    {
        var g = new GameObject("model");
        float lean = state == 1 ? 18f : state == 2 ? -24f : 0f;      // Attack 前倾 / Wounded 后仰
        float squash = state == 2 ? 0.78f : 1f;                       // Wounded 压扁
        Color main = state == 2 ? Color.Lerp(spec.Main, Color.red, 0.35f) : spec.Main;

        Part(g, PrimitiveType.Capsule, "Body", new Vector3(0, 0.55f * squash, 0),
             new Vector3(0.55f, 0.55f * squash, 0.55f), main, lean);
        Part(g, PrimitiveType.Sphere, "Head", new Vector3(state == 1 ? 0.18f : state == 2 ? -0.15f : 0f, 1.15f * squash, 0),
             Vector3.one * 0.42f, spec.Accent, lean);
        // 武器/特征件：植物=芽炮 机械=枪管 观测=悬浮环 敌人=尖刺
        if (spec.Kind == 0)
            Part(g, PrimitiveType.Cylinder, "SproutCannon", new Vector3(0.35f, 0.85f * squash, 0),
                 new Vector3(0.16f, state == 1 ? 0.55f : 0.35f, 0.16f), spec.Accent, 70f);
        else if (spec.Kind == 1)
            Part(g, PrimitiveType.Cylinder, "Barrel", new Vector3(0.42f, 0.8f * squash, 0),
                 new Vector3(0.09f, state == 1 ? 0.7f : 0.5f, 0.09f), Color.gray, 90f);
        else if (spec.Kind == 2)
            Part(g, PrimitiveType.Sphere, "ObserverRing", new Vector3(0, 1.5f * squash, 0),
                 Vector3.one * (state == 1 ? 0.85f : 0.65f), spec.Accent, state == 2 ? 35f : 0f);
        else
            Part(g, PrimitiveType.Cylinder, "Spike", new Vector3(0.3f, 0.7f * squash, 0),
                 new Vector3(0.3f, state == 1 ? 0.8f : 0.55f, 0.3f), spec.Accent, -70f);
        // 底座
        Part(g, PrimitiveType.Cylinder, "Base", new Vector3(0, 0.05f, 0),
             new Vector3(0.8f, 0.05f, 0.8f), new Color(0.3f, 0.3f, 0.3f), 0f);
        return g;
    }

    private static void Part(GameObject parent, PrimitiveType type, string name,
                             Vector3 pos, Vector3 scale, Color color, float tiltZ)
    {
        // Torus/Cone 在部分 Unity 版本不可用时回退 Sphere/Cylinder
        GameObject p;
        try { p = GameObject.CreatePrimitive(type); }
        catch { p = GameObject.CreatePrimitive(PrimitiveType.Sphere); }
        p.name = name;
        p.transform.SetParent(parent.transform);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.transform.localRotation = Quaternion.Euler(0f, 0f, tiltZ);
        var col = p.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        var mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        mat.SetFloat("_Glossiness", 0.35f);
        p.GetComponent<Renderer>().sharedMaterial = mat;
    }
}
