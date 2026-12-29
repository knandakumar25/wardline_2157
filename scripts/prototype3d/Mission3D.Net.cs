using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;
using Array = Godot.Collections.Array;

namespace Wardline;

/// <summary>
/// Online play in the missions. The server runs the mission as usual and describes it; a game runs none of it
/// and only shows what it is told. Every mission builds the same objects in the same order on both ends, so
/// the server only has to say which of them changed. Sentries, shots, bosses and the pylons a boss raises
/// come and go, and are matched by number instead.
/// </summary>
public abstract partial class Mission3D
{
    /// <summary>What can change about one of the objects a mission built.</summary>
    private record struct Look(bool Exists, bool Visible, Vector3 Position, int Flags, float Value, Color Colour, string Text);

    private readonly Dictionary<Node, int> _ids = new();
    private readonly Dictionary<int, SentryRobot> _shownSentries = new();
    private readonly Dictionary<int, EnergyBolt> _shownBolts = new();
    private readonly Dictionary<int, Node3D> _shownBosses = new();
    private readonly Dictionary<int, ShieldBeacon> _shownPylons = new();
    private readonly Dictionary<int, Look> _sent = new();
    private List<Node3D> _built;
    private int _nextId;

    /// <summary>True in a game that only shows what a server runs.</summary>
    private bool Following => Net is { Server: false };

    /// <summary>
    /// True when this mission's own logic must not run: in a game that follows a server, or on a server still
    /// waiting for player 1, whose position drives the mission.
    /// </summary>
    protected bool Standing => Net != null && (Following || !Net.HasPlayerOne);

    /// <summary>The guardian this mission's boss fight uses, for a game to draw; null if it has none.</summary>
    protected virtual GuardianStats BossStats => null;

    /// <summary>The objects the mission built, listed once, before anything is added while it runs.</summary>
    private List<Node3D> Built => _built ??= GetChildren().OfType<Node3D>()
        .Where(n => n is not (StreetHero or SentryRobot or EnergyBolt or GuardianBoss or VossBoss or Camera3D) && n != _rain)
        .ToList();

    /// <summary>How many objects are matched by their place in the list.</summary>
    public int BuiltCount => Built.Count;

    /// <summary>Server: forgets what was sent, so a game that just joined is told everything.</summary>
    public void ResendScenery() => _sent.Clear();

    /// <summary>Server: the built objects that changed since the last call.</summary>
    public Array SceneryChanges()
    {
        var changes = new Array();
        for (int i = 0; i < Built.Count; i++)
        {
            Look look = LookOf(Built[i]);
            if (_sent.TryGetValue(i, out Look last) && last == look)
                continue;
            _sent[i] = look;
            changes.Add(new Array { i, look.Exists, look.Visible, look.Position, look.Flags, look.Value, look.Colour, look.Text });
        }
        return changes;
    }

    /// <summary>Game: applies the server's changes to the built objects.</summary>
    public void ShowScenery(Array changes)
    {
        foreach (Variant item in changes)
        {
            Array c = item.AsGodotArray();
            int i = c[0].AsInt32();
            if (i < 0 || i >= Built.Count || !IsInstanceValid(Built[i]))
                continue;
            Show(Built[i], new Look(c[1].AsBool(), c[2].AsBool(), c[3].AsVector3(), c[4].AsInt32(), c[5].AsSingle(), c[6].AsColor(), c[7].AsString()));
        }
    }

    /// <summary>Reads an object's changeable parts.</summary>
    private static Look LookOf(Node3D node)
    {
        if (!IsInstanceValid(node) || node.IsQueuedForDeletion())
            return default;
        var look = new Look(true, node.Visible, node.Position, 0, 0, default, "");
        switch (node)
        {
            case StreetGate gate:
                look.Flags = (gate.Cleared ? 1 : 0) | (gate.Secured ? 2 : 0);
                break;
            case ShieldBeacon beacon:
                (look.Flags, look.Value) = (beacon.Charges, beacon.Integrity);
                break;
            case StreetHazard hazard:
                look.Flags = hazard.Offline ? 1 : 0;
                break;
            case StreetShelter shelter:
                (look.Value, look.Flags) = (shelter.Walked, shelter.Arrived ? 1 : 0);
                break;
            case Label3D label:
                (look.Text, look.Colour) = (label.Text, label.Modulate);
                break;
            case MeshInstance3D { MaterialOverride: StandardMaterial3D material }:
                look.Colour = material.AlbedoColor;
                break;
        }
        return look;
    }

    /// <summary>Puts an object the way the server has it, without running anything the mission hangs on it.</summary>
    private static void Show(Node3D node, Look look)
    {
        if (!look.Exists)
        {
            node.QueueFree();
            return;
        }
        node.Visible = look.Visible;
        node.Position = look.Position;
        switch (node)
        {
            case StreetGate gate:
                gate.Show((look.Flags & 1) != 0, (look.Flags & 2) != 0);
                break;
            case ShieldBeacon beacon:
                beacon.Show(look.Flags, look.Value);
                break;
            case StreetHazard hazard:
                hazard.Offline = look.Flags != 0;
                break;
            case StreetShelter shelter:
                shelter.Show(look.Value, look.Flags != 0);
                break;
            case Label3D label:
                (label.Text, label.Modulate) = (look.Text, look.Colour);
                break;
            case MeshInstance3D { MaterialOverride: StandardMaterial3D material } mesh when material.AlbedoColor != look.Colour:
                var changed = (StandardMaterial3D)material.Duplicate();
                changed.AlbedoColor = changed.Emission = look.Colour;
                mesh.MaterialOverride = changed;
                break;
        }
    }

    /// <summary>Server: everything else a game needs to draw this tick, apart from where the heroes are.</summary>
    public Array NetState()
    {
        List<Node3D> built = Built;
        var sentries = new Array();
        foreach (SentryRobot sentry in GetChildren().OfType<SentryRobot>().Where(s => !s.IsQueuedForDeletion()))
            sentries.Add(new Array { Id(sentry), sentry.Position, sentry.Turn, sentry.Animation, sentry.Warning, sentry.Alive });
        var bolts = new Array();
        foreach (EnergyBolt bolt in GetChildren().OfType<EnergyBolt>().Where(b => !b.IsQueuedForDeletion()))
            bolts.Add(new Array { Id(bolt), bolt.Position, bolt.Deflected });
        var bosses = new Array();
        foreach (Node child in GetChildren().Where(c => !c.IsQueuedForDeletion()))
            if (child is GuardianBoss guardian)
                bosses.Add(new Array { Id(guardian), false, guardian.Position, guardian.Alive, false, false, Vector3.Zero });
            else if (child is VossBoss voss)
                bosses.Add(new Array { Id(voss), true, voss.Position, voss.Alive, voss.RingShown, voss.LaneShown, voss.LanePosition });
        var pylons = new Array();
        foreach (ShieldBeacon pylon in GetChildren().OfType<ShieldBeacon>().Where(p => !p.IsQueuedForDeletion() && !built.Contains(p)))
            pylons.Add(new Array { Id(pylon), pylon.Position, pylon.Scale, pylon.Integrity });
        var clocks = new Array();
        foreach (StreetHazard hazard in built.Where(IsInstanceValid).OfType<StreetHazard>())
            clocks.Add(hazard.Clock);
        return new Array
        {
            sentries, bolts, bosses, pylons, clocks, Checkpoint.X, MissionComplete, Vitals(Hero), Vitals(Partner ?? Hero), Objective(),
        };
    }

    /// <summary>Game: shows what the server described.</summary>
    public void ShowNetState(Array state)
    {
        List<Node3D> built = Built;
        ShowSentries(state[0].AsGodotArray());
        ShowBolts(state[1].AsGodotArray());
        ShowBosses(state[2].AsGodotArray());
        ShowPylons(state[3].AsGodotArray());
        Array clocks = state[4].AsGodotArray();
        int i = 0;
        foreach (StreetHazard hazard in built.Where(IsInstanceValid).OfType<StreetHazard>())
            if (i < clocks.Count)
                hazard.Clock = clocks[i++].AsSingle();
        Checkpoint = new Vector3(state[5].AsSingle(), 0, 0);
        ShowVitals(Hero, state[7].AsGodotArray());
        if (Partner != null)
            ShowVitals(Partner, state[8].AsGodotArray());
        _objective.Text = OwnKeys(state[9].AsString());
        if (state[6].AsBool() && !MissionComplete)
        {
            MissionComplete = true;
            ShowSpeechSubtitle("Mission complete", 60);
        }
    }

    /// <summary>Puts this player's own key or button names where the server left a place for them.</summary>
    private string OwnKeys(string text) => Regex.Replace(text, @"\{key:(\w+)\}", match => Binding(match.Groups[1].Value));

    /// <summary>Game: speaks or shows a line the server's mission said.</summary>
    public void SayFromServer(string text, float seconds) => Say(OwnKeys(text), seconds);

    /// <summary>Game: the dialogue and the bars of this player's own hero.</summary>
    private void UpdateFollowingHud(float step)
    {
        StreetHero own = Net.Slot == 2 && Partner != null ? Partner : Hero;
        _dialogueLeft -= step;
        _dialogue.Visible = _dialogueLeft > 0;
        _health.MaxValue = own.MaxHealth;
        _shield.MaxValue = own.MaxShield;
        _health.Value = own.Health;
        _shield.Value = own.Shield;
    }

    /// <summary>The number both ends use for a thing that comes and goes.</summary>
    private int Id(Node node)
    {
        if (!_ids.TryGetValue(node, out int id))
            _ids[node] = id = ++_nextId;
        return id;
    }

    /// <summary>Health and shield.</summary>
    private static Array Vitals(StreetHero hero) => new() { hero.Health, hero.Shield };

    /// <summary>Takes on the server's health and shield.</summary>
    private static void ShowVitals(StreetHero hero, Array vitals) => hero.ShowVitals(vitals[0].AsSingle(), vitals[1].AsSingle());

    /// <summary>Makes a game's copies match the server's list: adds new ones, updates all, drops the rest.</summary>
    private void Match<T>(Array items, Dictionary<int, T> shown, System.Func<Array, T> make, System.Action<T, Array> show) where T : Node
    {
        var seen = new HashSet<int>();
        foreach (Variant item in items)
        {
            Array data = item.AsGodotArray();
            int id = data[0].AsInt32();
            seen.Add(id);
            if (!shown.TryGetValue(id, out T node))
            {
                node = make(data);
                if (node == null)
                    continue;
                shown[id] = node;
                AddChild(node);
            }
            show(node, data);
        }
        foreach (int gone in shown.Keys.Where(id => !seen.Contains(id)).ToList())
        {
            shown[gone].QueueFree();
            shown.Remove(gone);
        }
    }

    /// <summary>The server's sentries.</summary>
    private void ShowSentries(Array items) => Match(items, _shownSentries,
        s => new SentryRobot { Puppet = true, Hero = Hero, Position = s[1].AsVector3() },
        (sentry, s) => sentry.Show(s[1].AsVector3(), s[2].AsVector3(), s[3].AsString(), s[4].AsBool(), s[5].AsBool()));

    /// <summary>The server's shots.</summary>
    private void ShowBolts(Array items) => Match(items, _shownBolts,
        b =>
        {
            NeonCity.PlayOnce(this, StandInAssets.BeamShot, -12);
            return new EnergyBolt { Puppet = true, Hero = Hero, Position = b[1].AsVector3() };
        },
        (bolt, b) => bolt.Show(b[1].AsVector3(), b[2].AsBool()));

    /// <summary>The server's boss.</summary>
    private void ShowBosses(Array items) => Match<Node3D>(items, _shownBosses,
        b => b[1].AsBool() ? new VossBoss { Puppet = true, Hero = Hero }
            : BossStats is { } stats ? new GuardianBoss { Puppet = true, Stats = stats, Hero = Hero } : null,
        (boss, b) =>
        {
            if (boss is VossBoss voss)
                voss.Show(b[2].AsVector3(), b[3].AsBool(), b[4].AsBool(), b[5].AsBool(), b[6].AsVector3());
            else
                ((GuardianBoss)boss).Show(b[2].AsVector3(), b[3].AsBool());
        });

    /// <summary>The pylons the server's boss has raised.</summary>
    private void ShowPylons(Array items) => Match(items, _shownPylons,
        p => new ShieldBeacon { Charges = 0, Position = p[1].AsVector3(), Scale = p[2].AsVector3() },
        (pylon, p) => pylon.Show(0, p[3].AsSingle()));
}
