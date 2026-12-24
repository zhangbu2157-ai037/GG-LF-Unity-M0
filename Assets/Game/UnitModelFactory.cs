using UnityEngine;

// 单位 3D 模型工厂（提案版占位，待评审）：程序化低多边形模型，
// Idle/Attack/Wounded 三姿态由参数生成，运行时按状态切换。
public static class UnitModelFactory
{
    public enum Pose { Idle, Attack, Wounded }


    private struct ModelSpec { public Color Main; public Color Accent; public int Kind; }
    public static GameObject Build(string faction, Pose pose) { return Build(Spec(faction), pose); }
    private static ModelSpec Spec(string faction)
    {
        switch (faction)
        {
            case "plant": return S(0.37f,0.82f,0.48f, 0.09f,0.23f,0.16f, 0);
            case "human": return S(0.38f,0.66f,1f, 0.09f,0.17f,0.27f, 1);
            case "third": return S(0.71f,0.55f,1f, 0.16f,0.11f,0.27f, 2);
            case "chaos": return S(0.95f,0.76f,0.31f, 0.23f,0.16f,0.06f, 1);
            default: return S(0.88f,0.35f,0.31f, 0.29f,0.09f,0.08f, 3);
        }
    }
    private static ModelSpec S(float r,float g,float b,float r2,float g2,float b2,int kind)
    { return new ModelSpec{Main=new Color(r,g,b), Accent=new Color(r2,g2,b2), Kind=kind}; }

    private static GameObject Build(ModelSpec spec, Pose pose)
    {
        var g = new GameObject("UnitModel");
        float lean = pose == Pose.Attack ? 18f : pose == Pose.Wounded ? -24f : 0f;
        float squash = pose == Pose.Wounded ? 0.78f : 1f;
        Color main = pose == Pose.Wounded ? Color.Lerp(spec.Main, Color.red, 0.35f) : spec.Main;
        Part(g, PrimitiveType.Capsule, new Vector3(0, 0.55f*squash, 0), new Vector3(0.55f,0.55f*squash,0.55f), main, lean);
        Part(g, PrimitiveType.Sphere, new Vector3(pose==Pose.Attack?0.18f:pose==Pose.Wounded?-0.15f:0f, 1.15f*squash, 0), Vector3.one*0.42f, spec.Accent, lean);
        if (spec.Kind == 0) Part(g, PrimitiveType.Cylinder, new Vector3(0.35f,0.85f*squash,0), new Vector3(0.16f, pose==Pose.Attack?0.55f:0.35f,0.16f), spec.Accent, 70f);
        else if (spec.Kind == 1) Part(g, PrimitiveType.Cylinder, new Vector3(0.42f,0.8f*squash,0), new Vector3(0.09f, pose==Pose.Attack?0.7f:0.5f,0.09f), Color.gray, 90f);
        else if (spec.Kind == 2) Part(g, PrimitiveType.Sphere, new Vector3(0,1.5f*squash,0), Vector3.one*(pose==Pose.Attack?0.85f:0.65f), spec.Accent, pose==Pose.Wounded?35f:0f);
        else Part(g, PrimitiveType.Cylinder, new Vector3(0.3f,0.7f*squash,0), new Vector3(0.3f, pose==Pose.Attack?0.8f:0.55f,0.3f), spec.Accent, -70f);
        Part(g, PrimitiveType.Cylinder, new Vector3(0,0.05f,0), new Vector3(0.8f,0.05f,0.8f), new Color(0.3f,0.3f,0.3f), 0f);
        return g;
    }
    private static void Part(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, float tiltZ)
    {
        var p = GameObject.CreatePrimitive(type);
        p.transform.SetParent(parent.transform);
        p.transform.localPosition = pos;
        p.transform.localScale = scale;
        p.transform.localRotation = Quaternion.Euler(0f,0f,tiltZ);
        var col = p.GetComponent<Collider>(); if (col != null) Object.Destroy(col);
        var mat = new Material(Shader.Find("Standard"));
        mat.color = color; mat.SetFloat("_Glossiness", 0.35f);
        p.GetComponent<Renderer>().sharedMaterial = mat;
    }
}
