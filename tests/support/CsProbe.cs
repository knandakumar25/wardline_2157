using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Godot;

namespace Wardline;

/// <summary>
/// Test-only reflection bridge: lets the GDScript scene tests reach C# fields, static members, plain
/// objects, delegates and methods with optional arguments, none of which Godot exposes to GDScript.
/// A target is either an object, or the name of a class in this assembly for its static members.
/// A name that does not exist throws, so a renamed member fails the test instead of reading as null.
/// </summary>
public partial class CsProbe : RefCounted
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance
        | BindingFlags.Static | BindingFlags.FlattenHierarchy;

    /// <summary>Reads a field or property.</summary>
    public Variant Read(Variant target, string name)
    {
        var (type, instance) = Resolve(target);
        for (Type t = type; t != null; t = t.BaseType)
        {
            if (t.GetProperty(name, All | BindingFlags.DeclaredOnly) is { } property)
                return ToVariant(property.GetValue(instance));
            if (t.GetField(name, All | BindingFlags.DeclaredOnly) is { } field)
                return ToVariant(field.GetValue(instance));
        }
        throw new MissingMemberException(type.Name, name);
    }

    /// <summary>Writes a field or property; a Callable becomes the matching delegate.</summary>
    public void Write(Variant target, string name, Variant value)
    {
        var (type, instance) = Resolve(target);
        for (Type t = type; t != null; t = t.BaseType)
        {
            if (t.GetProperty(name, All | BindingFlags.DeclaredOnly) is { } property)
            {
                property.SetValue(instance, FromVariant(value, property.PropertyType));
                return;
            }
            if (t.GetField(name, All | BindingFlags.DeclaredOnly) is { } field)
            {
                field.SetValue(instance, FromVariant(value, field.FieldType));
                return;
            }
        }
        throw new MissingMemberException(type.Name, name);
    }

    /// <summary>Calls a method, filling optional arguments with their declared defaults.</summary>
    public Variant Invoke(Variant target, string name, Godot.Collections.Array args)
    {
        var (type, instance) = Resolve(target);
        for (Type t = type; t != null; t = t.BaseType)
        {
            MethodInfo method = t.GetMethods(All | BindingFlags.DeclaredOnly)
                .Where(m => m.Name == name && m.GetParameters().Length >= args.Count
                    && m.GetParameters().Skip(args.Count).All(p => p.IsOptional))
                .OrderBy(m => m.GetParameters().Length)
                .FirstOrDefault();
            if (method == null)
                continue;
            object[] values = method.GetParameters()
                .Select((p, i) => i < args.Count ? FromVariant(args[i], p.ParameterType) : p.DefaultValue)
                .ToArray();
            return ToVariant(method.Invoke(instance, values));
        }
        throw new MissingMethodException(type.Name, name);
    }

    /// <summary>The type and instance a target stands for.</summary>
    private static (Type, object) Resolve(Variant target)
    {
        if (target.VariantType == Variant.Type.String)
        {
            string name = target.AsString();
            return (typeof(CsProbe).Assembly.GetType("Wardline." + name) ?? throw new TypeLoadException(name), null);
        }
        GodotObject instance = target.AsGodotObject() ?? throw new ArgumentNullException(nameof(target));
        return (instance.GetType(), instance);
    }

    /// <summary>Converts a Godot value to the C# type a member expects.</summary>
    private static object FromVariant(Variant value, Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (value.VariantType == Variant.Type.Nil) return null;
        if (type == typeof(string)) return value.AsString();
        if (type == typeof(bool)) return value.AsBool();
        if (type == typeof(int)) return value.AsInt32();
        if (type == typeof(long)) return value.AsInt64();
        if (type == typeof(float)) return value.AsSingle();
        if (type == typeof(double)) return value.AsDouble();
        if (type == typeof(Vector2)) return value.AsVector2();
        if (type == typeof(StringName)) return value.AsStringName();
        if (type.IsEnum) return Enum.ToObject(type, value.AsInt64());
        if (type == typeof(WorldPoint)) return WorldPoint.FromVariant(value);
        if (type == typeof(Variant)) return value;
        if (type == typeof(Godot.Collections.Dictionary)) return value.AsGodotDictionary();
        if (type == typeof(Godot.Collections.Array)) return value.AsGodotArray();
        if (typeof(GodotObject).IsAssignableFrom(type)) return value.AsGodotObject();
        // C# cannot call a GDScript lambda, so a gate is given as a one-element array the test flips.
        if (type == typeof(Func<int, bool>))
        {
            Godot.Collections.Array gate = value.AsGodotArray();
            return (Func<int, bool>)(_ => gate[0].AsBool());
        }
        throw new NotSupportedException($"Cannot pass a {value.VariantType} as {type.Name}.");
    }

    /// <summary>Converts a C# value for GDScript; a plain object becomes a dictionary of its public members.</summary>
    private static Variant ToVariant(object value, int depth = 0)
    {
        switch (value)
        {
            case null: return default;
            case Variant v: return v;
            case bool b: return b;
            case string s: return s;
            case int i: return i;
            case long l: return l;
            case float f: return f;
            case double d: return d;
            case Enum e: return Convert.ToInt64(e);
            case Vector2 v2: return v2;
            case Color c: return c;
            case StringName n: return n;
            case GodotObject o: return o;
            case Godot.Collections.Dictionary dictionary: return dictionary;
            case Godot.Collections.Array array: return array;
        }
        if (depth > 3) return value.ToString();
        if (value is IDictionary map)
        {
            var result = new Godot.Collections.Dictionary();
            foreach (DictionaryEntry pair in map) result[ToVariant(pair.Key, depth + 1)] = ToVariant(pair.Value, depth + 1);
            return result;
        }
        var list = new Godot.Collections.Array();
        if (value is IEnumerable items)
        {
            foreach (object item in items) list.Add(ToVariant(item, depth + 1));
            return list;
        }
        var members = new Godot.Collections.Dictionary();
        foreach (PropertyInfo p in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            if (p.GetIndexParameters().Length == 0) members[p.Name] = ToVariant(p.GetValue(value), depth + 1);
        foreach (FieldInfo f in value.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            members[f.Name] = ToVariant(f.GetValue(value), depth + 1);
        return members;
    }
}
