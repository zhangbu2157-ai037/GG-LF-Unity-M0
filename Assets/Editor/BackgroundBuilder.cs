using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Unity 辅助创建背景地图：菜单 GeneGear/Build Canyon Wetland Background
// 在当前场景生成峡谷湿地背景面 + 中央 5 行 7 列石砖格子（藤蔓苔藓色调变化），
// 美术可推翻：删除 CanyonWetlandBackground 根节点即可，不影响模拟逻辑。
public static class BackgroundBuilder
{
    [MenuItem("GeneGear/Build Canyon Wetland Background")]
    public static void Build()
    {
        var old = GameObject.Find("CanyonWetlandBackground");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("CanyonWetlandBackground");

        var bgTex = Resources.Load<Texture2D>("Art/Background/canyon_wetland");
        var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
        bg.name = "WetlandBackdrop";
        bg.transform.SetParent(root.transform);
        bg.transform.position = new Vector3(0f, 0f, 10f);
        bg.transform.localScale = new Vector3(17.8f, 10f, 1f);
        Object.DestroyImmediate(bg.GetComponent<Collider>());
        var bgMat = new Material(Shader.Find("Unlit/Texture"));
        if (bgTex != null) bgMat.mainTexture = bgTex;
        bg.GetComponent<Renderer>().sharedMaterial = bgMat;

        // 中央石砖：5 行 7 列，与模拟格子对应；苔藓绿度逐格变化
        var rng = new System.Random(20261223);
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 7; c++)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Quad);
                tile.name = "StoneTile_" + r + "_" + c;
                tile.transform.SetParent(root.transform);
                tile.transform.position = new Vector3((c - 3) * 1.02f, (2 - r) * 1.02f - 0.6f, 9f);
                tile.transform.localScale = new Vector3(0.98f, 0.98f, 1f);
                Object.DestroyImmediate(tile.GetComponent<Collider>());
                float moss = (float)rng.NextDouble();
                var mat = new Material(Shader.Find("Unlit/Color"));
                mat.color = Color.Lerp(new Color(0.42f, 0.44f, 0.42f, 0.55f),
                                       new Color(0.30f, 0.48f, 0.26f, 0.55f), moss);
                tile.GetComponent<Renderer>().sharedMaterial = mat;
            }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = root;
        Debug.Log("Canyon wetland background built: backdrop + 5x7 stone tiles. Save the scene to keep it.");
    }
}
