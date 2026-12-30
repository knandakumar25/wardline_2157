using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;

namespace Wardline;

/// <summary>
/// Shared plumbing for the C# scene tests: the running scene tree, adding and freeing nodes, waiting
/// for frames, and reflection for the members a test must reach that the game keeps private.
/// </summary>
public static class SceneTest
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly List<Node> Owned = new();

    /// <summary>The scene tree the tests run in.</summary>
    public static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

    /// <summary>The root window.</summary>
    public static Window Root => Tree.Root;

    /// <summary>An autoload by name.</summary>
    public static T Autoload<T>(string name) where T : Node => Root.GetNode<T>(name);

    /// <summary>Adds a node to the tree; <see cref="Cleanup"/> frees it.</summary>
    public static T Add<T>(T node, Node parent = null) where T : Node
    {
        (parent ?? Root).AddChild(node);
        Owned.Add(node);
        return node;
    }

    /// <summary>Remembers a node that was never added, so <see cref="Cleanup"/> frees it.</summary>
    public static T Own<T>(T node) where T : Node
    {
        Owned.Add(node);
        return node;
    }

    /// <summary>Instantiates a scene and adds it to the tree.</summary>
    public static T Load<T>(string path) where T : Node => Add(GD.Load<PackedScene>(path).Instantiate<T>());

    /// <summary>Instantiates a scene and adds it to the tree.</summary>
    public static Node Load(string path) => Load<Node>(path);

    /// <summary>True for a campaign level, 2D or 3D. A leftover one has solid walls that later tests would hit.</summary>
    public static bool IsLevel(Node node) => node.SceneFilePath.StartsWith("res://scenes/gameplay/")
        || node.SceneFilePath.StartsWith("res://scenes/prototype3d/mission");

    /// <summary>Frees every node these helpers own, and any campaign level left loaded.</summary>
    public static void Cleanup()
    {
        for (int i = Owned.Count - 1; i >= 0; i--)
            if (GodotObject.IsInstanceValid(Owned[i]))
                Owned[i].Free();
        Owned.Clear();
        foreach (Node node in Root.GetChildren())
            if (IsLevel(node))
                node.Free();
        Tree.Paused = false;
    }

    /// <summary>Waits for process frames.</summary>
    /// <remarks>Use two or more after anything deferred: the first frame signal can come before deferred calls run.</remarks>
    public static async Task Frames(int count = 1)
    {
        for (int i = 0; i < count; i++)
            await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>Waits for physics frames.</summary>
    public static async Task Physics(int count = 1)
    {
        for (int i = 0; i < count; i++)
            await Tree.ToSignal(Tree, SceneTree.SignalName.PhysicsFrame);
    }

    /// <summary>Waits in real time, ignoring pause.</summary>
    public static async Task Seconds(double seconds) =>
        await Tree.ToSignal(Tree.CreateTimer(seconds), SceneTreeTimer.SignalName.Timeout);

    /// <summary>Reads a private field or property; a type as target reads a static one.</summary>
    public static T Get<T>(object target, string name)
    {
        var (type, instance) = Split(target);
        for (Type t = type; t != null; t = t.BaseType)
        {
            if (t.GetField(name, Members) is { } field) return (T)field.GetValue(instance);
            if (t.GetProperty(name, Members) is { } property) return (T)property.GetValue(instance);
        }
        throw new MissingMemberException(type.Name, name);
    }

    /// <summary>Writes a private field or property.</summary>
    public static void Set(object target, string name, object value)
    {
        var (type, instance) = Split(target);
        for (Type t = type; t != null; t = t.BaseType)
        {
            if (t.GetField(name, Members) is { } field) { field.SetValue(instance, value); return; }
            if (t.GetProperty(name, Members) is { } property) { property.SetValue(instance, value); return; }
        }
        throw new MissingMemberException(type.Name, name);
    }

    /// <summary>Calls a private method with exactly these arguments.</summary>
    public static object Call(object target, string name, params object[] args)
    {
        var (type, instance) = Split(target);
        for (Type t = type; t != null; t = t.BaseType)
            foreach (MethodInfo method in t.GetMethods(Members))
                if (method.Name == name && method.GetParameters().Length == args.Length)
                    return method.Invoke(instance, args);
        throw new MissingMethodException(type.Name, name);
    }

    /// <summary>The type and instance a target stands for.</summary>
    private static (Type, object) Split(object target) => target is Type type ? (type, null) : (target.GetType(), target);
}
