using System.Collections.Generic;

namespace Wardline;

/// <summary>
/// Hero augmentation tracks (three per operative, ranks 0 to 5). Data only; the rules live in
/// <see cref="CharacterProgressionManager"/>.
/// </summary>
public static class CharacterUpgradeDefs
{
    /// <summary>One track: name, icon, tagline, the stat label that picks its modifier, the bonus per rank and rank texts.</summary>
    public sealed record UpgradeTrackDef(string Name, string Icon, string Tagline, string StatLabel, float StatBonusPerRank, IReadOnlyList<string> RankDescriptions);

    private static readonly Dictionary<string, IReadOnlyList<UpgradeTrackDef>> Defs = new()
    {
        ["Cyber Shogun"] = new UpgradeTrackDef[]
        {
            new("Plasma Nanite Edge", "⚔️", "Amplifies katana cutting energy and critical slice damage.", "+12% Slash Damage", 0.12f, new[] { "Base edge: standard nanite coating.", "Rank 1: +12% Katana & Dash Slash DMG.", "Rank 2: +24% Slash DMG; adds cyan burn trail.", "Rank 3: +36% Slash DMG; critical strikes pierce shields.", "Rank 4: +48% Slash DMG; attack speed +15%.", "Rank 5: +60% Slash DMG; finisher creates plasma shockwave." }),
            new("Kinetic Battery", "🛡️", "Reinforces Kinetic Parry absorption and counter-pulse explosion.", "+15% Counter Force", 0.15f, new[] { "Standard kinetic absorption mesh.", "Rank 1: +15% Parry absorption window & shockwave radius.", "Rank 2: +30% Counter force; reflects light ranged projectiles.", "Rank 3: +45% Counter force; restores 10 shield HP on successful parry.", "Rank 4: +60% Counter force; parry cooldown reduced by 20%.", "Rank 5: +75% Counter force; triggers radial EMP burst stunning foes." }),
            new("Shadow Overdrive Dash", "💨", "Boosts Cyber Dash velocity and drops electrifying trail sparks.", "-8% Dash Cooldown", 0.08f, new[] { "Standard single-phase dash thruster.", "Rank 1: Dash cooldown -8%; dash distance +10%.", "Rank 2: Dash cooldown -16%; drops electric spark trail.", "Rank 3: Dash cooldown -24%; gains brief invulnerability frames.", "Rank 4: Dash cooldown -32%; trail electrifies enemies for 3s.", "Rank 5: Dash cooldown -40%; grants secondary dash charge." }),
        },
        ["Oceanus"] = new UpgradeTrackDef[]
        {
            new("Hydro-Kinetic Surge", "🌊", "Intensifies Tidal Torrent high-pressure water cannons.", "+14% Torrent Damage", 0.14f, new[] { "Standard hydro-plasma nozzle.", "Rank 1: +14% Tidal Torrent damage; knockback +15%.", "Rank 2: +28% Torrent damage; water stream pierces heavy armor.", "Rank 3: +42% Torrent damage; creates slick puddle speeding allies.", "Rank 4: +56% Torrent damage; knockback distance doubled.", "Rank 5: +70% Torrent damage; floods stage with crashing tsunami." }),
            new("Maelstrom Vortex", "🌀", "Deepens the gravitational pull of hydro vortex anomalies.", "+15% Vortex Pull", 0.15f, new[] { "Basic miniature water cyclone.", "Rank 1: +15% Vortex pull strength; duration +1.0s.", "Rank 2: +30% Vortex pull; pulls flying obstacles inward.", "Rank 3: +45% Vortex pull; swirling debris deals continuous damage.", "Rank 4: +60% Vortex pull; vortex cooldown -20%.", "Rank 5: +75% Vortex pull; vortex implodes dealing massive finishing burst." }),
            new("Liquid Agility", "💧", "Alters bodily density to flow effortlessly across hazards.", "+5% Movement Speed", 0.05f, new[] { "Standard surface tension resistance.", "Rank 1: Base movement speed +5%; jump height +8%.", "Rank 2: Base speed +10%; immune to slowing hazard traps.", "Rank 3: Base speed +15%; Aqua Jet dash leaves speed-boost trail.", "Rank 4: Base speed +20%; water mantle reduces incoming damage by 12%.", "Rank 5: Base speed +25%; liquefies upon taking fatal hit, reviving with 25% HP." }),
        },
        ["Surya Prime"] = new UpgradeTrackDef[]
        {
            new("Solar Aegis Bulwark", "🛡️", "Reinforces solar bulwark plating and reflects blocked energy.", "+15% Shield HP", 0.15f, new[] { "Standard energy buckler.", "Rank 1: +15% Shield capacity; absorbs 20% more kinetic impact.", "Rank 2: +30% Shield capacity; reflects 25% of blocked projectiles.", "Rank 3: +45% Shield capacity; shield bash deals +30% damage.", "Rank 4: +60% Shield capacity; shield regenerates 50% faster.", "Rank 5: +75% Shield capacity; perfect block detonates blinding flash." }),
            new("Tectonic Shockwave", "🌋", "Increases ground slam seismic magnitude and crater fragmentation.", "+16% Shockwave Radius", 0.16f, new[] { "Basic seismic impact damper.", "Rank 1: +16% Seismic crater radius; knockup height +20%.", "Rank 2: +32% Crater radius; fractures terrain creating lava fissures.", "Rank 3: +48% Crater radius; shreds enemy armor by 30% for 5s.", "Rank 4: +64% Crater radius; cooldown reduced by 25%.", "Rank 5: +80% Crater radius; triggers secondary aftershock 1.5s later." }),
            new("Cosmic Vanguard Plating", "🥋", "Heavy gold alloy nano-armor resisting kinetic and thermal impacts.", "+7% Damage Resistance", 0.07f, new[] { "Factory standard exo-suit.", "Rank 1: Passive damage reduction +7%; knockback resistance +15%.", "Rank 2: Passive damage reduction +14%; max health +15%.", "Rank 3: Passive damage reduction +21%; immune to stun effects.", "Rank 4: Passive damage reduction +28%; health regenerates when stationary.", "Rank 5: Passive damage reduction +35%; absorbs lethal hit once per deploy." }),
        },
        ["Mirage Blade"] = new UpgradeTrackDef[]
        {
            new("Phase Shift Matrix", "🌌", "Refines quantum phase teleportation speed and distance.", "-10% Blink Cooldown", 0.10f, new[] { "Short-range unstable blink module.", "Rank 1: Phase Blink cooldown -10%; blink distance +15%.", "Rank 2: Phase Blink cooldown -20%; leaves decoy at departure point.", "Rank 3: Phase Blink cooldown -30%; blinking passes through solid walls.", "Rank 4: Phase Blink cooldown -40%; grants 2 seconds stealth after blink.", "Rank 5: Phase Blink cooldown -50%; store up to 3 rapid blink charges." }),
            new("Crystalline Decoy Splinter", "👥", "Infuses holographic decoys with volatile explosive crystal resonance.", "+20% Decoy Shard DMG", 0.20f, new[] { "Standard passive holographic projection.", "Rank 1: Decoys explode on expiration dealing +20% shard DMG.", "Rank 2: Decoys taunt and redirect enemy aim for 3.0s.", "Rank 3: Exploding decoy shards inflict -30% enemy speed debuff.", "Rank 4: Summons 2 mirrored decoys simultaneously.", "Rank 5: Decoys mimic primary attack, dealing 50% real damage." }),
            new("Phantom Ambush Edge", "🗡️", "Deadly assassination strikes when attacking from stealth or behind.", "+25% Ambush Critical DMG", 0.25f, new[] { "Standard twin energy daggers.", "Rank 1: +25% Critical damage within 2s of exiting stealth or blink.", "Rank 2: +50% Ambush critical damage; melee strike speed +20%.", "Rank 3: +75% Ambush critical damage; resets Phase Blink on kill.", "Rank 4: +100% Ambush critical damage; attacks apply bleed damage.", "Rank 5: +125% Ambush critical damage; guaranteed 100% critical strike from stealth." }),
        },
        ["Apex Titan"] = new UpgradeTrackDef[]
        {
            new("Electromagnetic Coil", "⚡", "Amplifies ground slam voltage, arcing chain lightning to nearby targets.", "+14% Electric Slam DMG", 0.14f, new[] { "Standard hydraulic ground driver.", "Rank 1: +14% Slam damage; arcs electricity to 2 nearby foes.", "Rank 2: +28% Slam damage; lightning chains up to 4 targets.", "Rank 3: +42% Slam damage; electromagnetically disables mechanical traps.", "Rank 4: +56% Slam damage; electrified enemies are magnetized together.", "Rank 5: +70% Slam damage; slam triggers devastating 360-degree EMP." }),
            new("Magnetic Harpoon Tether", "🧲", "Increases magnetic tether tractor-beam strength and grab range.", "+20% Tether Reach", 0.20f, new[] { "Short-range electromagnetic winch.", "Rank 1: Tether reach +20%; pull velocity +25%.", "Rank 2: Tether can pull heavy concrete debris and obstacles.", "Rank 3: Tether yanks aerial flying enemies directly into melee range.", "Rank 4: Tether cooldown -30%; can tether to terrain to sling forward.", "Rank 5: Tether grabs up to 3 objects simultaneously, smashing them together." }),
            new("Titan Overdrive Core", "🔋", "Emergency survival overdrive when structural health falls below 30%.", "+10% Overdrive Power", 0.10f, new[] { "Standard low-battery warning sensor.", "Rank 1: When HP < 30%, gain 20% kinetic shield and +10% speed for 6s.", "Rank 2: Overdrive shield +40%; melee damage +25% during overdrive.", "Rank 3: Overdrive cooldown reduced to 30s; immune to crowd control in overdrive.", "Rank 4: Overdrive shield +60%; releases periodic kinetic shockwaves.", "Rank 5: Titan form: grows 25% larger, unlimited sprint, and double damage during overdrive." }),
        },
        ["Aura Phoenicia"] = new UpgradeTrackDef[]
        {
            new("Acoustic Harmonic Core", "🔊", "Supercharges ultrasonic acoustic resonance and pulse stagger radius.", "+12% Sonic Pulse DMG", 0.12f, new[] { "Standard ultrasonic emitter.", "Rank 1: +12% Harmonic Pulse damage; shockwave radius +15%.", "Rank 2: +24% Harmonic Pulse damage; sonic waves deflect physical projectiles.", "Rank 3: +36% Harmonic Pulse damage; stuns lesser adversaries for 1.5s.", "Rank 4: +48% Harmonic Pulse damage; pulse cooldown reduced by 20%.", "Rank 5: +60% Harmonic Pulse damage; emits destructive twin reverberation rings." }),
            new("Prism Reverberation Field", "🔮", "Deepens crystal harmonic lattice to amplify area reverberation.", "+15% Prismatic Field Duration", 0.15f, new[] { "Basic acoustic harmonic field.", "Rank 1: +15% Prism field duration; periodic damage tick rate +15%.", "Rank 2: +30% Prism duration; enemies trapped within suffer -25% move speed.", "Rank 3: +45% Prism duration; converts absorbed projectile energy into team shields.", "Rank 4: +60% Prism duration; field radius expanded by 35%.", "Rank 5: +75% Prism duration; field shatter triggers blinding prismatic supernova." }),
            new("Tyrian Glide Wings", "🕊️", "Deploys shimmering harmonic light-wings for extended aerial glide.", "+6% Movement Speed", 0.06f, new[] { "Standard Phoenician combat boots.", "Rank 1: Base speed +6%; Wave Glide dash distance +15%.", "Rank 2: Base speed +12%; double jump unlocks aerodynamic sonic glide.", "Rank 3: Base speed +18%; Cedars' Echo ground slam radius +25%.", "Rank 4: Base speed +24%; gliding leaves sonic wake speeding up allies.", "Rank 5: Base speed +30%; gain instant triple-jump and unlimited air glide." }),
        },
    };

    /// <summary>The three tracks of an operative; "Phoenicia" means Aura Phoenicia and unknown names get Cyber Shogun.</summary>
    public static IReadOnlyList<UpgradeTrackDef> GetDefs(string operativeName)
    {
        if (operativeName == "Phoenicia")
            operativeName = "Aura Phoenicia";
        return Defs.TryGetValue(operativeName, out var tracks) ? tracks : Defs["Cyber Shogun"];
    }
}
