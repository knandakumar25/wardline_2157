using System;
using System.Collections.Generic;
using Godot;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>
/// Autoload: per-operative progression (levels 1-10, Hero Sparks, skill points, three upgrade tracks
/// of ranks 0-5), saved as the account document "operative_progression".
/// </summary>
public partial class CharacterProgressionManager : Node
{
    public const int MaxLevel = 10;
    public const int MaxUpgradeRank = 5;
    public const string StorageKey = "operative_progression";

    /// <summary>One operative's progression. It is live: edit it, then save.</summary>
    public sealed class OperativeData
    {
        public int Level = 1;
        public int Sparks;
        public int Points;
        public readonly int[] Ranks = new int[3];
    }

    /// <summary>Gameplay modifiers from level and upgrade ranks.</summary>
    public readonly record struct Modifiers(float Health, float Speed, float Damage, float CooldownReduction);

    /// <summary>The running autoload.</summary>
    public static CharacterProgressionManager Instance { get; private set; }

    private int _bank = 250; // starter reserve
    private OrderedDictionary<string, OperativeData> _operatives = new();
    private bool _storageLoaded;

    /// <summary>Registers the singleton, loads and reloads whenever the account loads.</summary>
    public override void _Ready()
    {
        if (Instance != null && Instance != this)
        {
            QueueFree();
            return;
        }
        Instance = this;
        LoadProgression();
        Callable.From(ConnectAccount).CallDeferred();
    }

    /// <summary>Follows account loads once every autoload exists.</summary>
    private void ConnectAccount()
    {
        if (SessionManager.Instance != null)
            SessionManager.Instance.AccountLoaded += OnAccountLoaded;
    }

    /// <summary>Reloads for the newly loaded account.</summary>
    private void OnAccountLoaded(bool signedIn) => LoadProgression();

    /// <summary>Stops following the account and clears the singleton.</summary>
    public override void _ExitTree()
    {
        if (SessionManager.Instance != null)
            SessionManager.Instance.AccountLoaded -= OnAccountLoaded;
        if (Instance == this)
            Instance = null;
    }

    /// <summary>Sparks needed for the next level, or 0 at the maximum.</summary>
    public static int GetRequiredSparksForLevel(int currentLevel) => currentLevel >= MaxLevel
        ? 0 : 100 + (currentLevel - 1) * 140 + (currentLevel - 1) * (currentLevel - 1) * 10;

    /// <summary>An operative's record, created with defaults when missing.</summary>
    public OperativeData GetOperativeData(string operativeName)
    {
        if (operativeName == "Phoenicia")
            operativeName = "Aura Phoenicia";
        if (!_operatives.TryGetValue(operativeName, out OperativeData data))
            _operatives[operativeName] = data = new OperativeData();
        return data;
    }

    /// <summary>The shared sparks bank; setting it (never below 0) saves.</summary>
    public int GlobalSparksBank
    {
        get => _bank;
        set
        {
            _bank = Math.Max(0, value);
            SaveProgression();
        }
    }

    /// <summary>Adds sparks to an operative's meter and the shared bank.</summary>
    public void AddSparks(string operativeName, int amount)
    {
        if (amount <= 0)
            return;
        GetOperativeData(operativeName).Sparks += amount;
        _bank += amount;
        SaveProgression();
    }

    /// <summary>True when the operative has enough sparks to level up.</summary>
    public bool CanLevelUp(string operativeName)
    {
        OperativeData hero = GetOperativeData(operativeName);
        return hero.Level < MaxLevel && hero.Sparks >= GetRequiredSparksForLevel(hero.Level);
    }

    /// <summary>Levels up, spending sparks and awarding one skill point.</summary>
    public bool LevelUp(string operativeName)
    {
        if (!CanLevelUp(operativeName))
            return false;
        OperativeData hero = GetOperativeData(operativeName);
        hero.Sparks -= GetRequiredSparksForLevel(hero.Level);
        hero.Level += 1;
        hero.Points += 1;
        SaveProgression();
        return true;
    }

    /// <summary>Buys one rank of track 0, 1 or 2 with a skill point.</summary>
    public bool PurchaseUpgrade(string operativeName, int trackIndex)
    {
        if (trackIndex is < 0 or >= 3)
            return false;
        OperativeData hero = GetOperativeData(operativeName);
        if (hero.Points <= 0 || hero.Ranks[trackIndex] >= MaxUpgradeRank)
            return false;
        hero.Points -= 1;
        hero.Ranks[trackIndex] += 1;
        SaveProgression();
        return true;
    }

    /// <summary>Resets an operative's upgrades and refunds the skill points.</summary>
    public void RespecUpgrades(string operativeName)
    {
        OperativeData hero = GetOperativeData(operativeName);
        for (int i = 0; i < 3; i++)
        {
            hero.Points += hero.Ranks[i];
            hero.Ranks[i] = 0;
        }
        SaveProgression();
    }

    /// <summary>
    /// Level scaling per level above 1 is +3% health, +1.5% speed, +2.5% damage; each track feeds the
    /// stat its label names. Cooldown reduction is capped at 50%.
    /// </summary>
    public Modifiers GetEffectiveModifiers(string operativeName)
    {
        OperativeData hero = GetOperativeData(operativeName);
        int bonusLevels = Math.Max(0, hero.Level - 1);
        float health = bonusLevels * 0.03f, speed = bonusLevels * 0.015f, damage = bonusLevels * 0.025f, cooldown = 0.0f;
        var defs = CharacterUpgradeDefs.GetDefs(operativeName);
        for (int i = 0; i < Math.Min(3, defs.Count); i++)
        {
            if (hero.Ranks[i] <= 0)
                continue;
            float bonus = hero.Ranks[i] * defs[i].StatBonusPerRank;
            string label = defs[i].StatLabel;
            bool Names(params string[] words) => Array.Exists(words, word => label.Contains(word, StringComparison.Ordinal));
            if (Names("DMG", "Damage"))
                damage += bonus;
            else if (Names("Cooldown"))
                cooldown += bonus;
            else if (Names("Speed"))
                speed += bonus;
            else if (Names("HP", "Shield", "Resistance"))
                health += bonus;
            else
                damage += bonus * 0.5f;
        }
        return new Modifiers(health, speed, damage, Math.Min(0.50f, cooldown));
    }

    /// <summary>
    /// Writes progression only after it was loaded from the account, so defaults can never overwrite a
    /// real save.
    /// </summary>
    public void SaveProgression()
    {
        if (!IsInsideTree() || !_storageLoaded)
            return;
        if (SessionManager.Instance == null || !SessionManager.Instance.WriteStateJson(StorageKey, Json.Stringify(ToDoc())))
            GD.PushError("Progression was not saved: no account is ready.");
    }

    /// <summary>Loads from the account documents; without an account shows defaults with saving off.</summary>
    public void LoadProgression()
    {
        if (!IsInsideTree())
            return;
        if (SessionManager.Instance is not { AccountReady: true })
        {
            Reset();
            _storageLoaded = false;
            return;
        }
        string json = AccountDocs.GetDoc(StorageKey);
        if (json.Length == 0)
        {
            Reset();
            _storageLoaded = true;
            return;
        }
        var parser = new Json();
        if (parser.Parse(json) != Error.Ok || parser.Data.VariantType != Variant.Type.Dictionary)
        {
            _storageLoaded = false;
            GD.PushError("Account progression could not be read.");
            return;
        }
        FromDoc(parser.Data.AsGodotDictionary());
        _storageLoaded = true;
    }

    /// <summary>Back to the starter state.</summary>
    private void Reset()
    {
        _bank = 250;
        _operatives = new OrderedDictionary<string, OperativeData>();
    }

    /// <summary>The saved JSON shape, unchanged since the first C# version.</summary>
    private Dict ToDoc()
    {
        var ops = new Dict();
        foreach (var (name, hero) in _operatives)
        {
            ops[name] = new Dict
            {
                { "Level", hero.Level }, { "CurrentSparks", hero.Sparks }, { "SkillPoints", hero.Points },
                { "UpgradeRanks", new Godot.Collections.Array { hero.Ranks[0], hero.Ranks[1], hero.Ranks[2] } },
            };
        }
        return new Dict { { "GlobalSparksBank", _bank }, { "Operatives", ops } };
    }

    /// <summary>Reads the saved shape, tolerating missing fields.</summary>
    private void FromDoc(Dict doc)
    {
        static int Number(Dict from, string key, int fallback) => from.TryGetValue(key, out Variant value) ? value.AsInt32() : fallback;
        _bank = Number(doc, "GlobalSparksBank", 250);
        _operatives = new OrderedDictionary<string, OperativeData>();
        if (!doc.TryGetValue("Operatives", out Variant ops))
            return;
        foreach (var (key, value) in ops.AsGodotDictionary())
        {
            Dict stored = value.AsGodotDictionary();
            var hero = new OperativeData
            {
                Level = Number(stored, "Level", 1),
                Sparks = Number(stored, "CurrentSparks", 0),
                Points = Number(stored, "SkillPoints", 0),
            };
            if (stored.TryGetValue("UpgradeRanks", out Variant ranks))
            {
                var list = ranks.AsGodotArray();
                for (int i = 0; i < Math.Min(3, list.Count); i++)
                    hero.Ranks[i] = list[i].AsInt32();
            }
            _operatives[key.AsString()] = hero;
        }
    }
}
