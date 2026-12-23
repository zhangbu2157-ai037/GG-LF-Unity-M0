using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using GeneGearSim;

public sealed class GameBootstrapTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    private static void InvokePrivate(object target, string method)
    {
        var info = target.GetType().GetMethod(method, PrivateInstance, null, System.Type.EmptyTypes, null);
        Assert.IsNotNull(info, "missing method " + method);
        info.Invoke(target, null);
    }

    private static T GetField<T>(object target, string name)
    {
        var info = target.GetType().GetField(name, PrivateInstance);
        Assert.IsNotNull(info, "missing field " + name);
        return (T)info.GetValue(target);
    }

    private static void SetField(object target, string name, object value)
    {
        var info = target.GetType().GetField(name, PrivateInstance);
        Assert.IsNotNull(info, "missing field " + name);
        info.SetValue(target, value);
    }

    [Test]
    public void BootstrapAddsBackbufferClearingCamera()
    {
        var go = new GameObject("GameBootstrapCameraTest");
        try
        {
            var bootstrap = go.AddComponent<GameBootstrap>();
            InvokePrivate(bootstrap, "Awake");

            var camera = go.GetComponentInChildren<Camera>();
            Assert.IsNotNull(camera, "IMGUI needs a camera to clear the backbuffer every frame");
            Assert.AreEqual(CameraClearFlags.SolidColor, camera.clearFlags);
            Assert.AreEqual(-1, camera.cullingMask);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void NewGameResetsSelectionAndAccumulator()
    {
        var go = new GameObject("GameBootstrapRestartTest");
        try
        {
            var bootstrap = go.AddComponent<GameBootstrap>();
            var oldSimulation = new Simulation(9u);
            SetField(bootstrap, "sim", oldSimulation);
            SetField(bootstrap, "selectedMod", 3);
            SetField(bootstrap, "selected", CardId.WoodWall);
            SetField(bootstrap, "acc", 0.5f);

            InvokePrivate(bootstrap, "NewGame");

            var freshSimulation = GetField<Simulation>(bootstrap, "sim");
            Assert.AreNotSame(oldSimulation, freshSimulation);
            Assert.AreEqual(Phase.Playing, freshSimulation.Phase);
            Assert.AreEqual(0, freshSimulation.Tick);
            Assert.AreEqual(CardId.SymAmp, GetField<CardId>(bootstrap, "selected"));
            Assert.AreEqual(-1, GetField<int>(bootstrap, "selectedMod"));
            Assert.AreEqual(0f, GetField<float>(bootstrap, "acc"), 1e-9f);
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}
