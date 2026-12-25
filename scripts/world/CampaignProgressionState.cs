using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Dict = Godot.Collections.Dictionary;

namespace Wardline;

/// <summary>The stat a module changes.</summary>
public enum StatModifierType { MaxHealth, ShieldCapacity, SlashDamage, CounterForce, AbilityDamage, CooldownReduction, MoveSpeed }

/// <summary>A tactical module: a bonus and a penalty, bought with City Credits.</summary>
public sealed record TacticalModule(string Id, string Name, string Description, StatModifierType BonusType,
    double BonusValue, StatModifierType PenaltyType, double PenaltyValue, int CostCredits);

/// <summary>A tactical gadget, bought with City Credits.</summary>
public sealed record TacticalGadget(string Id, string Name, string Family, string Description, double Cooldown,
    double Radius, int CostCredits);

/// <summary>The four passive bonuses after the ceiling is applied.</summary>
public sealed record EffectiveModifiers(double HealthBonusPct, double ShieldBonusPct, double DamageBonusPct,
    double CooldownReductionPct);

/// <summary>An operative's two module and two gadget slots ("" means empty).</summary>
public sealed class OperativeLoadout
{
    /// <summary>The equipped ids.</summary>
    public string ModuleSlot1 = "", ModuleSlot2 = "", GadgetSlot1 = "", GadgetSlot2 = "";

    /// <summary>The save layout; an empty slot is null.</summary>
    public Dict ToDictionary()
    {
        static Variant OrNull(string id) => id.Length == 0 ? default : Variant.From(id);
        return new Dict
        {
            { "ModuleSlot1", OrNull(ModuleSlot1) }, { "ModuleSlot2", OrNull(ModuleSlot2) },
            { "GadgetSlot1", OrNull(GadgetSlot1) }, { "GadgetSlot2", OrNull(GadgetSlot2) },
        };
    }

    /// <summary>Reads the save layout; anything malformed gives an empty loadout.</summary>
    public static OperativeLoadout FromVariant(Variant data)
    {
        var loadout = new OperativeLoadout();
        if (data.VariantType != Variant.Type.Dictionary)
            return loadout;
        Dict d = data.AsGodotDictionary();
        string Read(string key) => d.TryGetValue(key, out Variant v) && v.VariantType != Variant.Type.Nil ? v.ToString() : "";
        loadout.ModuleSlot1 = Read("ModuleSlot1");
        loadout.ModuleSlot2 = Read("ModuleSlot2");
        loadout.GadgetSlot1 = Read("GadgetSlot1");
        loadout.GadgetSlot2 = Read("GadgetSlot2");
        return loadout;
    }
}

/// <summary>One operative's level, spark meter, skill points, augmentation ranks and loadout.</summary>
public sealed class HeroProgression
{
    /// <summary>Level, 1 to the cap.</summary>
    public int Level = 1;

    /// <summary>Sparks toward the next level.</summary>
    public int CurrentSparks;

    /// <summary>Unspent skill points.</summary>
    public int SkillPoints;

    /// <summary>Ranks of the three augmentation tracks.</summary>
    public int[] UpgradeRanks = new int[3];

    /// <summary>Equipped items.</summary>
    public OperativeLoadout Loadout = new();

    /// <summary>The save layout.</summary>
    public Dict ToDictionary() => new()
    {
        { "Level", Level }, { "CurrentSparks", CurrentSparks }, { "SkillPoints", SkillPoints },
        { "UpgradeRanks", new Godot.Collections.Array(UpgradeRanks.Select(r => Variant.From(r))) },
        { "Loadout", Loadout.ToDictionary() },
    };

    /// <summary>Reads the save layout, clamping to legal values.</summary>
    public static HeroProgression FromVariant(Variant data)
    {
        var hero = new HeroProgression();
        if (data.VariantType != Variant.Type.Dictionary)
            return hero;
        Dict d = data.AsGodotDictionary();
        int Read(string key, int fallback) => d.TryGetValue(key, out Variant v) ? (int)v.AsDouble() : fallback;
        hero.Level = Math.Clamp(Read("Level", 1), 1, CampaignProgressionState.MaxLevel);
        hero.CurrentSparks = Math.Max(0, Read("CurrentSparks", 0));
        hero.SkillPoints = Math.Max(0, Read("SkillPoints", 0));
        if (d.TryGetValue("UpgradeRanks", out Variant ranks) && ranks.VariantType == Variant.Type.Array)
        {
            var list = ranks.AsGodotArray();
            for (int i = 0; i < Math.Min(3, list.Count); i++)
                hero.UpgradeRanks[i] = Math.Clamp((int)list[i].AsDouble(), 0, CampaignProgressionState.MaxUpgradeRank);
        }
        if (d.TryGetValue("Loadout", out Variant loadout))
            hero.Loadout = OperativeLoadout.FromVariant(loadout);
        return hero;
    }
}

/// <summary>
/// Campaign-owned progression, stored in the save slot under "progression": Hero Sparks, City Credits,
/// per-operative data, modules, gadgets, faction reputation and headquarters amenities. Ids are
/// matched case-sensitively.
/// </summary>
public sealed class CampaignProgressionState
{
    /// <summary>Format version and limits.</summary>
    public const int Version = 1, MaxLevel = 10, MaxUpgradeRank = 5;

    /// <summary>Ceiling on passive bonuses, so operatives stay distinct.</summary>
    public const double PassiveStatCeiling = 0.20;

    /// <summary>Slot document key.</summary>
    public const string DocKey = "progression";

    /// <summary>The module catalog.</summary>
    public static readonly IReadOnlyList<TacticalModule> ModuleCatalog = new TacticalModule[]
    {
        new("mod_kinetic_coil", "Kinetic Flux Coil", "Increases melee slash damage by +10% at the cost of -5% max shield capacity.", StatModifierType.SlashDamage, 0.10, StatModifierType.ShieldCapacity, -0.05, 200),
        new("mod_aegis_plating", "Aegis Nano-Plating", "Reinforces shield capacity by +10% while reducing dash cooldown recovery by -5%.", StatModifierType.ShieldCapacity, 0.10, StatModifierType.CooldownReduction, -0.05, 200),
        new("mod_thermal_sink", "Thermal Siphon Heatsink", "Accelerates ability cooldowns by +8% with a -5% reduction in melee impact damage.", StatModifierType.CooldownReduction, 0.08, StatModifierType.SlashDamage, -0.05, 250),
        new("mod_hull_reinforce", "Composite Hull Lattice", "Expands operative maximum health by +12% at the cost of -4% movement speed.", StatModifierType.MaxHealth, 0.12, StatModifierType.MoveSpeed, -0.04, 250),
        new("mod_courier_booster", "Courier Kinetic Booster", "Independent Couriers specialty: +10% movement agility with -5% max shield capacity.", StatModifierType.MoveSpeed, 0.10, StatModifierType.ShieldCapacity, -0.05, 300),
        new("mod_reclamation_mesh", "Reclamation Reinforced Mesh", "Reclamation Guild specialty: +10% max shield capacity with -5% slash impact damage.", StatModifierType.ShieldCapacity, 0.10, StatModifierType.SlashDamage, -0.05, 300),
        new("mod_free_signal_tuner", "Signal Resonance Tuner", "Free Signal Collective specialty: +10% cooldown recovery with -5% max health.", StatModifierType.CooldownReduction, 0.10, StatModifierType.MaxHealth, -0.05, 300),
        new("mod_civic_nanobound", "Civic Nano-Restorative", "Civic Recovery Network specialty: +10% max health with -5% cooldown recovery.", StatModifierType.MaxHealth, 0.10, StatModifierType.CooldownReduction, -0.05, 300),
    };

    /// <summary>The gadget catalog.</summary>
    public static readonly IReadOnlyList<TacticalGadget> GadgetCatalog = new TacticalGadget[]
    {
        new("gadget_sonar_pulse", "Echo-Sonar Beacon", "Reconnaissance", "Emits an ultrasonic pulse that tags all hostiles through cover within 25 metres.", 12.0, 25.0, 150),
        new("gadget_decoy_emitter", "Prism Decoy Projector", "Decoy", "Projects a holographic double that draws enemy gunfire and sensor locks for 6 seconds.", 18.0, 15.0, 200),
        new("gadget_smoke_screen", "Nanite Aerosol Shroud", "Smoke", "Deploys a dense infrared-opaque smoke cloud granting instant evasion and stealth.", 15.0, 12.0, 150),
        new("gadget_emp_disruptor", "Static EMP Mine", "Localized Disruption", "Detonates an electromagnetic burst disabling security cameras and robotic shields for 5 seconds.", 20.0, 10.0, 250),
    };

    /// <summary>Format version of this record.</summary>
    public int SchemaVersion = Version;

    /// <summary>Shared Hero Sparks.</summary>
    public int GlobalSparksBank = 250;

    /// <summary>City Credits.</summary>
    public int CityCredits = 500;

    /// <summary>Operative name to progression.</summary>
    public readonly Dictionary<string, HeroProgression> Operatives = new();

    /// <summary>Sets of ids (id to true), kept in the order unlocked.</summary>
    public readonly Dict UnlockedModules = new(), UnlockedGadgets = new(), UnlockedHqAmenities = new();

    /// <summary>Faction id to reputation.</summary>
    public Dict FactionReputation = new();

    /// <summary>Progression of an operative, creating level 1 defaults when missing.</summary>
    public HeroProgression GetHero(string operativeName)
    {
        string key = OperativeRoster.Normalize(operativeName);
        if (!Operatives.TryGetValue(key, out HeroProgression hero))
            Operatives[key] = hero = new HeroProgression();
        return hero;
    }

    /// <summary>Sparks needed to leave a level (0 at the cap).</summary>
    public static int GetRequiredSparks(int level) =>
        level >= MaxLevel ? 0 : 100 + (level - 1) * 140 + (level - 1) * (level - 1) * 10;

    /// <summary>Reputation with a faction.</summary>
    public int GetFactionReputation(string factionId) =>
        FactionReputation.TryGetValue(factionId, out Variant points) ? (int)points.AsDouble() : 0;

    /// <summary>Relationship tier with a faction.</summary>
    public FactionTier GetFactionTier(string factionId) => DistrictState.CalculateTier(GetFactionReputation(factionId));

    /// <summary>Adds reputation; blank ids and non-positive points are ignored.</summary>
    public void AddFactionReputation(string factionId, int points)
    {
        if (factionId.Trim().Length == 0 || points <= 0)
            return;
        FactionReputation[factionId] = GetFactionReputation(factionId) + points;
    }

    /// <summary>Unlocks an amenity for credits; false when blank, owned or too poor.</summary>
    public bool UnlockHqAmenity(string amenityId, int costCredits = 250)
    {
        if (amenityId.Trim().Length == 0 || UnlockedHqAmenities.ContainsKey(amenityId) || CityCredits < costCredits)
            return false;
        CityCredits -= costCredits;
        UnlockedHqAmenities[amenityId] = true;
        return true;
    }

    /// <summary>An operative's modifiers with the passive ceiling applied.</summary>
    public EffectiveModifiers GetEffectiveModifiers(string operativeName)
    {
        HeroProgression hero = GetHero(operativeName);
        var defs = CharacterUpgradeDefs.GetDefs(operativeName);
        int bonusLevels = Math.Max(0, hero.Level - 1);
        double health = bonusLevels * 0.015, shield = 0.0, damage = bonusLevels * 0.010, cooldown = 0.0;
        for (int i = 0; i < Math.Min(3, defs.Count); i++)
        {
            int rank = hero.UpgradeRanks[i];
            if (rank <= 0)
                continue;
            double bonus = rank * Math.Round((double)defs[i].StatBonusPerRank, 6) * 0.5;
            string stat = defs[i].StatLabel.ToLowerInvariant();
            if (stat.Contains("dmg") || stat.Contains("damage"))
                damage += bonus;
            else if (stat.Contains("cooldown"))
                cooldown += bonus;
            else if (stat.Contains("hp") || stat.Contains("shield"))
                shield += bonus;
            else if (stat.Contains("resistance"))
                health += bonus;
            else
                damage += bonus * 0.5;
        }
        foreach (string moduleId in new[] { hero.Loadout.ModuleSlot1, hero.Loadout.ModuleSlot2 })
        {
            TacticalModule module = ModuleCatalog.FirstOrDefault(m => m.Id == moduleId);
            if (module == null)
                continue;
            foreach (var (type, value) in new[] { (module.BonusType, module.BonusValue), (module.PenaltyType, module.PenaltyValue) })
            {
                switch (type)
                {
                    case StatModifierType.MaxHealth: health += value; break;
                    case StatModifierType.ShieldCapacity: shield += value; break;
                    case StatModifierType.SlashDamage or StatModifierType.AbilityDamage: damage += value; break;
                    case StatModifierType.CooldownReduction: cooldown += value; break;
                }
            }
        }
        return new EffectiveModifiers(Math.Clamp(health, -0.20, PassiveStatCeiling), Math.Clamp(shield, -0.20, PassiveStatCeiling),
            Math.Clamp(damage, -0.20, PassiveStatCeiling), Math.Clamp(cooldown, 0.0, PassiveStatCeiling));
    }

    /// <summary>
    /// A campaign's progression from its snapshot. A slot without one starts from the account's shared
    /// operative progression, or defaults.
    /// </summary>
    public static CampaignProgressionState FromSnapshot(SaveStore.SlotSnapshot snapshot)
    {
        string text = snapshot.Json(DocKey);
        if (text.Trim().Length > 0)
        {
            var parser = new Json();
            if (parser.Parse(text) == Error.Ok && parser.Data.VariantType == Variant.Type.Dictionary)
                return FromDictionary(parser.Data.AsGodotDictionary());
        }
        return FromAccountProgression(AccountDocs.GetDoc("operative_progression"));
    }

    /// <summary>The document write for this progression.</summary>
    public SaveStore.SlotDocWrite ToDoc() => new(DocKey, Json.Stringify(ToDictionary()), Version);

    /// <summary>The save layout (sets become arrays).</summary>
    public Dict ToDictionary()
    {
        var operatives = new Dict();
        foreach (var (name, hero) in Operatives)
            operatives[name] = hero.ToDictionary();
        static Godot.Collections.Array Keys(Dict set) => new(set.Keys);
        return new Dict
        {
            { "SchemaVersion", SchemaVersion }, { "GlobalSparksBank", GlobalSparksBank }, { "CityCredits", CityCredits },
            { "Operatives", operatives }, { "UnlockedModules", Keys(UnlockedModules) },
            { "UnlockedGadgets", Keys(UnlockedGadgets) }, { "FactionReputation", FactionReputation.Duplicate() },
            { "UnlockedHqAmenities", Keys(UnlockedHqAmenities) },
        };
    }

    /// <summary>Reads the save layout; missing fields keep their defaults.</summary>
    public static CampaignProgressionState FromDictionary(Dict d)
    {
        var s = new CampaignProgressionState();
        int Read(string key, int fallback) => d.TryGetValue(key, out Variant v) ? (int)v.AsDouble() : fallback;
        s.SchemaVersion = Read("SchemaVersion", Version);
        s.GlobalSparksBank = Read("GlobalSparksBank", 250);
        s.CityCredits = Read("CityCredits", 500);
        if (d.TryGetValue("Operatives", out Variant operatives) && operatives.VariantType == Variant.Type.Dictionary)
        {
            foreach (var (name, hero) in operatives.AsGodotDictionary())
                s.Operatives[name.ToString()] = HeroProgression.FromVariant(hero);
        }
        foreach (var (key, set) in new[] { ("UnlockedModules", s.UnlockedModules), ("UnlockedGadgets", s.UnlockedGadgets), ("UnlockedHqAmenities", s.UnlockedHqAmenities) })
        {
            if (d.TryGetValue(key, out Variant ids) && ids.VariantType == Variant.Type.Array)
            {
                foreach (Variant id in ids.AsGodotArray())
                    set[id.ToString()] = true;
            }
        }
        if (d.TryGetValue("FactionReputation", out Variant reputation) && reputation.VariantType == Variant.Type.Dictionary)
        {
            foreach (var (faction, points) in reputation.AsGodotDictionary())
                s.FactionReputation[faction] = (int)points.AsDouble();
        }
        return s;
    }

    /// <summary>
    /// The account's shared operative progression as a campaign's starting point; defaults when it is
    /// missing or damaged.
    /// </summary>
    public static CampaignProgressionState FromAccountProgression(string json)
    {
        var s = new CampaignProgressionState();
        if (json.Trim().Length == 0)
            return s;
        var parser = new Json();
        if (parser.Parse(json) != Error.Ok || parser.Data.VariantType != Variant.Type.Dictionary)
            return s;
        Dict legacy = parser.Data.AsGodotDictionary();
        s.GlobalSparksBank = Math.Max(250, legacy.TryGetValue("GlobalSparksBank", out Variant bank) ? (int)bank.AsDouble() : 250);
        if (legacy.TryGetValue("Operatives", out Variant operatives) && operatives.VariantType == Variant.Type.Dictionary)
        {
            foreach (var (name, hero) in operatives.AsGodotDictionary())
                s.Operatives[OperativeRoster.Normalize(name.ToString())] = HeroProgression.FromVariant(hero);
        }
        return s;
    }
}
