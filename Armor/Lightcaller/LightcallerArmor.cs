using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using Jotunn.Configs;
using NhxMagicWeapons.Weapons.SpringbloomParasol;
using UnityEngine;

namespace NhxMagicWeapons.Armor.Lightcaller
{
    // The Lightcaller set, its stats all here to tweak (the user, 2026-11-29: "I want to edit the Lightcaller armor
    // stats", "have the Lightcaller Armor stats in their own class for tweaking, like we did with StormcallerArmor.cs",
    // and "don't copy the stats at run time, let us tweak them inside the file"). Its pieces are made here from Magic
    // Supremacy 3.1.7's prefabs (Add, through Common\Ms317Items), crafted at the Galdr Table (Recipes). What's here goes
    // over Magic Supremacy's own:
    // - each piece's armor, durability, max level, eitr regen, movement speed and resistances (Stats). Armor, durability
    //   and levels started as the game's North items' (the Protector's pieces, the Cape of the Caller for the cape, read
    //   from the game 2026-11-29). Magic Supremacy's other resistances are gone (its vestments were slightly resistant to
    //   fire, its cape to pickaxes)
    // - the set bonus, our own (LightcallerSetBonus), with the bundle's icon and aura: eitr regen, less from every heal,
    //   and its tooltip, in the user's order. The parasol's Stored Light needs the whole set too (ParasolChannel)
    // - the set's aura (aura_lightcaller_set_DO, friends only: FriendlyAura): how much it heals, how often and how far.
    //   Not its wearer: the game's aura skips what it's attached to (Aoe.m_hitParent)
    // The parasol's durability and levels, here until 2026-11-30, are in Weapons\SpringbloomParasol\ParasolLevels
    [HarmonyPatch]
    internal static class LightcallerArmor
    {
        // Each piece's stats, by its name here. Armor and durability rise by their per-level amount for each level above
        // 1: the first upgrade is level 2. MaxLevel is the Galdr Table's last; past it, the Forge of Potential refines with
        // a Bloodgold idol each time, with no end (Ms317Items.ArmorIdol). The higher MaxLevel, the lower the Galdr Table
        // level it's crafted at, as each upgrade asks one more, and the table stops at its top level, 5
        // (Ms317Items.StationFor: max level 4 is crafted at table level 2, 5 at 1).
        // Eitr regen and movement are fractions: 0.2 is +20%. The game adds the pieces' eitr regen to the set bonus's
        // (+100% and +100%: three times the base regen). Movement counts for walking; running gets one and a half times
        // it (Player.GetRunSpeedFactor), and jumps and dodges cost that much less stamina
        private struct PieceStats
        {
            internal float Armor, ArmorPerLevel, Durability, DurabilityPerLevel;
            internal int MaxLevel;
            internal float EitrRegen, Movement;
            internal HitData.DamageModPair[] Resistances;
        }

        private static readonly Dictionary<string, PieceStats> Stats = new Dictionary<string, PieceStats>
        {
            // Helm
            ["NhxLightcallerHood"] = new PieceStats
            {
                Armor = 44, ArmorPerLevel = 2, Durability = 1000, DurabilityPerLevel = 200, MaxLevel = 4,
                EitrRegen = 0.2f, Movement = 0f,
                Resistances = new[] { Resists(HitData.DamageType.Fire, HitData.DamageModifier.Resistant) },
            },
            // Chest
            ["NhxLightcallerVestments"] = new PieceStats
            {
                Armor = 44, ArmorPerLevel = 2, Durability = 1000, DurabilityPerLevel = 200, MaxLevel = 4,
                EitrRegen = 0.3f, Movement = 0f,
                Resistances = new[] { Resists(HitData.DamageType.Frost, HitData.DamageModifier.Resistant) },
            },
            // Legs
            ["NhxLightcallerLegwraps"] = new PieceStats
            {
                Armor = 44, ArmorPerLevel = 2, Durability = 1000, DurabilityPerLevel = 200, MaxLevel = 4,
                EitrRegen = 0.4f, Movement = 0.05f,
                Resistances = new HitData.DamageModPair[0],
            },
            // Cloak
            ["NhxLightcallerCape"] = new PieceStats
            {
                Armor = 12, ArmorPerLevel = 2, Durability = 1200, DurabilityPerLevel = 50, MaxLevel = 4,
                EitrRegen = 0.1f, Movement = 0.05f,
                Resistances = new HitData.DamageModPair[0],
            },
        };

        // The pieces: Magic Supremacy's prefab, the item made from it here (its name, and its localization key's last
        // part, $item_nhx_...; the names are Magic Supremacy's English ones), and its recipe (Ms317Items.AddItem). A North
        // set (Mistlands in Magic Supremacy), its armor and durability first the Protector's pieces' (the user, 2026-11-29:
        // "on par with the Protector armor set that drops in the North in terms of armor and durability"), and the Cape of
        // the Caller's for the cape, the Protector having none. Of the North's materials (the user's list, 2026-11-29; the
        // amounts are first guesses): Moose Hide the body of each piece, Seal Pelt (SealHide) the warm lining, Moose Sinew
        // the thread, Bloodgold (Gold) the gold trim, Frostcore the magic core, Liquid Frost (FrozenFuel) hardening each
        // upgrade, as the game's North casts are "hardened with frost"
        private struct SetPiece
        {
            internal string Prefab, Name, Key;
            internal RequirementConfig[] Requirements;
        }

        private static readonly SetPiece[] Recipes =
        {
            new SetPiece
            {
                Prefab = "ArmorLightcallerHelmet_DO", Name = "NhxLightcallerHood", Key = "lightcaller_hood",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 8, 0),
                    new RequirementConfig("SealHide", 4, 0),
                    new RequirementConfig("Gold", 6, 2),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(Ms317Items.ArmorIdol, 1, 0, false),
                },
            },
            new SetPiece
            {
                Prefab = "ArmorLightcallerChest_DO", Name = "NhxLightcallerVestments", Key = "lightcaller_vestments",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 12, 0),
                    new RequirementConfig("SealHide", 6, 0),
                    new RequirementConfig("MooseSinew", 8, 0),
                    new RequirementConfig("Gold", 10, 3),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(Ms317Items.ArmorIdol, 1, 0, false),
                },
            },
            new SetPiece
            {
                Prefab = "ArmorLightcallerLegs_DO", Name = "NhxLightcallerLegwraps", Key = "lightcaller_legwraps",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 10, 0),
                    new RequirementConfig("MooseSinew", 6, 0),
                    new RequirementConfig("Gold", 8, 2),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(Ms317Items.ArmorIdol, 1, 0, false),
                },
            },
            new SetPiece
            {
                Prefab = "ArmorLightcallerCape_DO", Name = CapeName, Key = "lightcaller_cape",
                Requirements = new[]
                {
                    new RequirementConfig("SealHide", 8, 0),
                    new RequirementConfig("MooseSinew", 6, 0),
                    new RequirementConfig("FrostCore", 2, 0),
                    new RequirementConfig("FrozenFuel", 4, 2),
                    new RequirementConfig(Ms317Items.ArmorIdol, 1, 0, false),
                },
            },
        };

        // The cape, whose cloth glows less, and more with the parasol (LightcallerCapeGlow)
        private const string CapeName = "NhxLightcallerCape";

        // The set bonus, while all four are worn: eitr regen (2 is +100%), and what's left of every heal the wearer gets
        // (0.8 is -20%): food regen, meads, sigils, Radiance, the aura of another Lightcaller, other players' heals. Its
        // +100 max eitr was taken out (the user, 2026-11-29: "Let's remove the Eitr bonus from the armor set"): max eitr is
        // the food's alone
        internal const string SetBonusName = "SE_NhxLightcaller";
        private const float SetEitrRegen = 2f;
        private const float SetHealing = 0.8f;

        // The aura: each ally within AuraRadius m gets AuraHeal health every AuraInterval s (the user's pick, 2026-11-29:
        // 10 every 3 s, then 15; Magic Supremacy's, without its code, was 2 every 1.5 s) and within 12 m (the user, the
        // same day; 8 m in Magic Supremacy). Its prefab, the set bonus's start effect, and the status effect it gives
        private const string AuraPrefab = "aura_lightcaller_set_DO";
        private const string AuraEffect = "SE_LightcallerAura_DO";
        private const float AuraHeal = 15f;
        private const float AuraInterval = 3f;
        private const float AuraRadius = 12f;
        // Its look, a warm point light around the wearer and nothing else: how far it reaches (m; it fades out to there)
        // and how bright. Magic Supremacy's 80 m and 1.2; the user's, 2026-11-29: "reduce the glow to 6m" and "dim it by
        // 20%". Apart from the heal's reach
        private const float AuraLightRange = 6f;
        private const float AuraLightIntensity = 0.96f;

        private static readonly int s_setBonusHash = SetBonusName.GetStableHashCode();
        private static LightcallerSetBonus s_setBonus;

        private static HitData.DamageModPair Resists(HitData.DamageType type, HitData.DamageModifier modifier)
        {
            return new HitData.DamageModPair { m_type = type, m_modifier = modifier };
        }

        // The set's aura fixed, on its prefab, before Ms317Items.Add registers the bundle's prefabs: it heals friends only
        // (FriendlyAura), as much, as often and as far as above (TuneAura)
        internal static void FixAura()
        {
            GameObject aura = Plugin.Assets317.LoadAsset<GameObject>(AuraPrefab);
            if (!aura)
            {
                Plugin.Log.LogWarning($"{AuraPrefab} isn't in the asset bundle: the Lightcaller set has no aura.");
                return;
            }
            aura.AddComponent<FriendlyAura>();
            TuneAura(aura);
        }

        // The set, after Ms317Items.Add: the status effect its aura asks for by name, then each piece
        internal static void Add()
        {
            Ms317Items.AddNamedEffect(AuraEffect, "lightcaller_aura");
            bool bonusAdded = false;
            foreach (SetPiece piece in Recipes)
            {
                ItemDrop.ItemData.SharedData shared = Ms317Items.AddItem(piece.Prefab, piece.Name, piece.Key, piece.Requirements, (prefab, data) =>
                {
                    Apply(piece.Name, data);
                    // The set bonus is the same object for the four pieces: registered once, with the first
                    if (!bonusAdded && data.m_setStatusEffect)
                    {
                        Ms317Items.AddStatusEffect(data.m_setStatusEffect, "lightcaller");
                        bonusAdded = true;
                    }
                    if (piece.Name == CapeName)
                    {
                        LightcallerCapeGlow.Add(prefab);
                    }
                });
                if (shared != null)
                {
                    TankLog.Stats(piece.Name, shared, Ms317Items.StationFor(shared.m_maxQuality));
                }
            }
        }

        // On each piece as it's made, before the set bonus is registered: its stats, and the set's bonus in place of Magic
        // Supremacy's, whose icon and aura it takes
        private static void Apply(string name, ItemDrop.ItemData.SharedData shared)
        {
            if (Stats.TryGetValue(name, out PieceStats stats))
            {
                shared.m_armor = stats.Armor;
                shared.m_armorPerLevel = stats.ArmorPerLevel;
                shared.m_maxDurability = stats.Durability;
                shared.m_durabilityPerLevel = stats.DurabilityPerLevel;
                shared.m_maxQuality = stats.MaxLevel;
                shared.m_eitrRegenModifier = stats.EitrRegen;
                shared.m_movementModifier = stats.Movement;
                shared.m_damageModifiers = new List<HitData.DamageModPair>(stats.Resistances);
            }
            else
            {
                Plugin.Log.LogWarning($"No Lightcaller stats for {name}: it keeps Magic Supremacy's.");
            }
            shared.m_setStatusEffect = SetBonus(shared.m_setStatusEffect);
        }

        private static LightcallerSetBonus SetBonus(StatusEffect theirs)
        {
            if (s_setBonus)
            {
                return s_setBonus;
            }
            s_setBonus = ScriptableObject.CreateInstance<LightcallerSetBonus>();
            s_setBonus.name = SetBonusName;
            s_setBonus.m_eitrRegenMultiplier = SetEitrRegen;
            if (theirs)
            {
                s_setBonus.m_icon = theirs.m_icon;
                // The aura, which comes with it and goes with it
                s_setBonus.m_startEffects = theirs.m_startEffects;
                s_setBonus.m_stopEffects = theirs.m_stopEffects;
            }
            return s_setBonus;
        }

        // On the aura's prefab and the status effect it gives, before anything copies them (FixAura). The effect lasts
        // 1 s and heals once as it starts (or starts again), so each of the aura's hits heals once. Its heal every second
        // never happened (it asks for more than full health) and is off
        private static void TuneAura(GameObject aura)
        {
            Aoe aoe = aura.GetComponent<Aoe>();
            if (aoe)
            {
                aoe.m_hitInterval = AuraInterval;
                aoe.m_radius = AuraRadius;
            }
            foreach (Light light in aura.GetComponentsInChildren<Light>(true))
            {
                light.range = AuraLightRange;
                light.intensity = AuraLightIntensity;
            }
            SE_Stats heal = Plugin.Assets317.LoadAsset<StatusEffect>(AuraEffect) as SE_Stats;
            if (heal)
            {
                heal.m_healthUpFront = AuraHeal;
                heal.m_tickInterval = 0f;
            }
            else
            {
                Plugin.Log.LogWarning($"{AuraEffect} isn't in the asset bundle: the Lightcaller set's aura heals no one.");
            }
        }

        private static bool Wears(Character character)
        {
            SEMan seman = character ? character.GetSEMan() : null;
            return seman != null && seman.HaveStatusEffect(s_setBonusHash);
        }

        // Every heal reaches its character through RPC_Heal on the game that owns it
        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.RPC_Heal))]
        private static void LessHealing(Character __instance, ref float hp)
        {
            if (hp > 0f && __instance is Player && Wears(__instance))
            {
                hp *= SetHealing;
            }
        }

        // The set bonus's lines, in the user's order (2026-11-29), under the set's own text
        internal static string Tooltip(string text, float eitrRegen)
        {
            StringBuilder tooltip = new StringBuilder(256);
            if (!string.IsNullOrEmpty(text))
            {
                tooltip.Append(text).Append("\n\n");
            }
            tooltip.Append($"$se_eitrregen: <color=orange>{(eitrRegen - 1f) * 100f:+0;-0}%</color>\n");
            tooltip.Append($"$se_nhx_lightcaller_healing: <color=orange>{(SetHealing - 1f) * 100f:+0;-0}%</color>\n");
            tooltip.Append($"$se_nhx_lightcaller_heal_aura: <color=orange>+{AuraHeal:0.#}</color> $se_nhx_lightcaller_heal_aura_allies"
                + $" <color=orange>{AuraRadius:0.#} m</color>, $se_nhx_lightcaller_heal_aura_every <color=orange>{AuraInterval:0.#} s</color>\n");
            tooltip.Append("$se_nhx_lightcaller_light\n");
            return tooltip.ToString();
        }
    }

    // The Lightcaller set's bonus: the game's eitr regen (SE_Stats), the rest by LightcallerArmor, which also writes its
    // tooltip
    internal class LightcallerSetBonus : SE_Stats
    {
        public override string GetTooltipString()
        {
            return LightcallerArmor.Tooltip(m_tooltip, m_eitrRegenMultiplier);
        }
    }
}
