using System;
using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons.Armor
{
    // What Stormcaller's Raiment (Stormcaller\StormcallerArmor) and the Firecaller's Regalia (Firecaller\FirecallerArmor)
    // share: both are made from Magic Supremacy's Stormcaller set (an Ashlands set: hood, robe, greaves, cloak), the
    // Firecaller's Regalia in red. The user (2026-11-10): both "craftable at Galdr Table lvl 4, with one upgrade at lvl 5
    // and the rest at the Forge of Potential. That way the armor can still be repaired at home" (the game repairs at a
    // station's level 4 at most). Magic Supremacy's set bonus (90% less fall damage, and an air dash in its code) is gone:
    // each set has its own, in its file. The recipes are the user's (2026-11-11), the same for both but for their jute and
    // their twin's drop. Each set's stats are in its own file, to tune them apart (the user, 2026-11-30); its pieces are
    // made here (AddPiece), with their glow, recipe and the legendary looks each set asks for
    internal static class StormcallerBase
    {
        // From Magic Supremacy, and what each piece is called here, in that order
        private static readonly string[] Prefabs =
        {
            "ArmorStormcallerHelmet_DO", "ArmorStormcallerChest_DO", "ArmorStormcallerLegs_DO", "ArmorStormcallerCape_DO",
        };
        internal static readonly string[] PieceNames = { "Hood", "Robe", "Greaves", "Cloak" };

        // Each set's glow (crystals, eyes, the shoulder's rim) is this much of its full glow unless its wearer has the
        // whole set on and holds the staff it goes with, fading from one to the other in this time (ArmorGlow; both
        // picked here)
        private const float MinGlow = 0.2f;
        private const float GlowFade = 0.5f;

        // Crafted at the Galdr Table with three of its four extensions; its fourth (the Standing Loom) allows the one
        // upgrade there, as the game asks one more level for each (Recipe.GetRequiredStationLevel). Then the Forge of
        // Potential, which has no maximum and takes a flametal protection idol (Ashlands) for each refinement
        // (NhxIdolProgression moves on to bloodgold idols from level 10; from level 5 before its v1.1.0)
        private const int StationLevel = 4;
        private const int TableMaxLevel = 2;
        private const string Idol = "Upgrader6Armor";

        // The user's (2026-11-11), the same for both sets: each requirement's amount for crafting, then for the upgrade at
        // the table (the game asks the second for each level above 1; a 0 isn't asked or shown). Only the jute differs:
        // blue for Stormcaller's Raiment, red for the Firecaller's Regalia. And since 2026-11-15 one of its twin's drops
        // to craft each piece (the user: "The Stormcaller set will require 1x Stormheart per item to craft and the
        // Firecaller set will require 1x tear per item to craft, alongside existing material requirements"; Bosses\Items)
        private static RequirementConfig[] Requirements(string piece, string jute, string heart)
        {
            switch (piece)
            {
                case "Hood":
                    return new[]
                    {
                        new RequirementConfig("MoltenCore", 2, 0),
                        new RequirementConfig("AsksvinCarrionSkull", 1, 0),
                        new RequirementConfig("AskHide", 10, 10),
                        new RequirementConfig("CelestialFeather", 0, 2),
                        new RequirementConfig(jute, 4, 0),
                        new RequirementConfig(heart, 1, 0),
                        new RequirementConfig(Idol, 1, 0, false),
                    };
                case "Robe":
                    return new[]
                    {
                        new RequirementConfig("MoltenCore", 2, 0),
                        new RequirementConfig("AsksvinCarrionRibcage", 1, 0),
                        new RequirementConfig("FlametalNew", 10, 10),
                        new RequirementConfig("CelestialFeather", 0, 2),
                        new RequirementConfig(jute, 10, 0),
                        new RequirementConfig(heart, 1, 0),
                        new RequirementConfig(Idol, 1, 0, false),
                    };
                case "Greaves":
                    return new[]
                    {
                        new RequirementConfig("MoltenCore", 2, 0),
                        new RequirementConfig("AsksvinCarrionPelvic", 1, 0),
                        new RequirementConfig("FlametalNew", 10, 10),
                        new RequirementConfig("CelestialFeather", 0, 2),
                        new RequirementConfig(jute, 6, 0),
                        new RequirementConfig(heart, 1, 0),
                        new RequirementConfig(Idol, 1, 0, false),
                    };
                default: // Cloak
                    return new[]
                    {
                        new RequirementConfig("AskHide", 10, 0),
                        new RequirementConfig("FlametalNew", 10, 10),
                        new RequirementConfig("CelestialFeather", 4, 2),
                        new RequirementConfig(jute, 10, 0),
                        new RequirementConfig(heart, 1, 0),
                        new RequirementConfig(Idol, 1, 0, false),
                    };
            }
        }

        // A piece's stats, as each set's file writes them over the cloned prefab's. Armor and durability rise by their
        // per-level amount for each level above 1; eitr regen and movement are fractions (0.32 is +32%)
        internal struct PieceStats
        {
            internal float Armor, ArmorPerLevel, EitrRegen, Durability, DurabilityPerLevel, Weight, Movement;
            internal HitData.DamageModPair[] Resistances;
        }

        internal static HitData.DamageModPair Resists(HitData.DamageType type, HitData.DamageModifier modifier)
        {
            return new HitData.DamageModPair { m_type = type, m_modifier = modifier };
        }

        // The robe's icon, which each set's bonus is shown with
        internal static Sprite RobeIcon()
        {
            GameObject robe = Plugin.Assets.LoadAsset<GameObject>(Prefabs[1]);
            Sprite[] icons = robe ? robe.GetComponent<ItemDrop>().m_itemData.m_shared.m_icons : null;
            return icons != null && icons.Length > 0 ? icons[0] : null;
        }

        // A set's four pieces, by their names here (prefix + piece): what its looks check its wearer has on
        internal static int[] SetHashes(string prefix)
        {
            return Array.ConvertAll(PieceNames, p => (prefix + p).GetStableHashCode());
        }

        // One of a set's pieces, PieceNames[index], cloned from Magic Supremacy's as prefix + piece ($item_nhx_...): its
        // set and bonus, its stats, its glow with the staff, its recipe; recolor (the Firecaller's red) before the recipe.
        // None if the bundle has no such piece
        internal static GameObject AddPiece(int index, string prefix, string set, StatusEffect bonus, PieceStats stats,
            string staff, string jute, string heart, Action<GameObject, ItemDrop.ItemData.SharedData> recolor = null)
        {
            string piece = PieceNames[index];
            GameObject model = Plugin.Assets.LoadAsset<GameObject>(Prefabs[index]);
            if (!model)
            {
                Plugin.Log.LogError($"No {piece.ToLower()} for {set}: {Prefabs[index]} isn't in the asset bundle.");
                return null;
            }
            GameObject armor = PrefabManager.Instance.CreateClonedPrefab(prefix + piece, model);
            Transform skin = armor.transform.Find("attach_skin");
            if (skin)
            {
                ArmorGlow glow = skin.gameObject.AddComponent<ArmorGlow>();
                glow.m_set = SetHashes(prefix);
                glow.m_staff = staff.GetStableHashCode();
                glow.m_minGlow = MinGlow;
                glow.m_fadeTime = GlowFade;
            }
            ItemDrop.ItemData.SharedData shared = armor.GetComponent<ItemDrop>().m_itemData.m_shared;
            string key = $"$item_nhx_{prefix.Substring(3).ToLower()}_{piece.ToLower()}";
            shared.m_name = key;
            shared.m_description = key + "_description";
            // Each its own set of four, with its own bonus
            shared.m_setName = set;
            shared.m_setStatusEffect = bonus;
            shared.m_maxQuality = TableMaxLevel;
            shared.m_armor = stats.Armor;
            shared.m_armorPerLevel = stats.ArmorPerLevel;
            shared.m_eitrRegenModifier = stats.EitrRegen;
            shared.m_maxDurability = stats.Durability;
            shared.m_durabilityPerLevel = stats.DurabilityPerLevel;
            shared.m_weight = stats.Weight;
            shared.m_movementModifier = stats.Movement;
            shared.m_damageModifiers = new List<HitData.DamageModPair>(stats.Resistances);
            recolor?.Invoke(armor, shared);

            CustomItem item = new CustomItem(armor, false, new ItemConfig
            {
                CraftingStation = CraftingStations.GaldrTable,
                RepairStation = CraftingStations.GaldrTable,
                MinStationLevel = StationLevel,
                Requirements = Requirements(piece, jute, heart),
            });
            // As the game's recipes from the Mistlands on: crafting and the table's upgrade don't take the idol (at a
            // crafting station, upgrader requirements don't count), but it's what lists the piece at the Forge of
            // Potential, which takes one for each refinement. Jotunn has no setting for it
            foreach (Piece.Requirement requirement in item.Recipe.Recipe.m_resources)
            {
                if (requirement.m_resItem && requirement.m_resItem.name.EndsWith(Idol))
                {
                    requirement.m_upgraderResource = true;
                }
            }
            ItemManager.Instance.AddItem(item);
            return armor;
        }

        // The legendary looks at high levels (ArmorLegend): particles and signatures, on the robe
        internal static void AddLegendFx(GameObject robe, string prefix, string set, string staff, bool storm)
        {
            Transform skin = robe.transform.Find("attach_skin");
            if (!skin)
            {
                return;
            }
            ArmorLegendFx fx = skin.gameObject.AddComponent<ArmorLegendFx>();
            fx.m_set = SetHashes(prefix);
            fx.m_staff = staff.GetStableHashCode();
            fx.m_setName = set;
            fx.m_storm = storm;
            fx.m_look = Weapons.StaffOfStorms.Staff.Look;
        }

        // The runes, on a piece but the cloak
        internal static void AddLegendRunes(GameObject piece, string prefix, string set, string staff, bool storm)
        {
            Transform skin = piece.transform.Find("attach_skin");
            if (!skin)
            {
                return;
            }
            ArmorLegendRunes runes = skin.gameObject.AddComponent<ArmorLegendRunes>();
            runes.m_set = SetHashes(prefix);
            runes.m_staff = staff.GetStableHashCode();
            runes.m_setName = set;
            runes.m_storm = storm;
        }

        // The patterned cloak, on the cloak
        internal static void AddLegendCloak(GameObject cloak, string prefix, string set, string staff, bool storm)
        {
            Transform skin = cloak.transform.Find("attach_skin");
            if (!skin)
            {
                return;
            }
            ArmorLegendCloak look = skin.gameObject.AddComponent<ArmorLegendCloak>();
            look.m_set = SetHashes(prefix);
            look.m_staff = staff.GetStableHashCode();
            look.m_setName = set;
            look.m_storm = storm;
        }
    }
}
