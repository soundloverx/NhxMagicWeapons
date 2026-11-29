using System;
using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons.Armor.Firecaller
{
    // The Firecaller's Regalia: Magic Supremacy's Stormcaller set in red (FirecallerColors; built by
    // Armor\Shared\StormcallerBase, which it shares with Stormcaller's Raiment), its stats and set bonus here to tweak.
    // Its bonus, the user's (2026-11-10): "+100% eitr regen and the text 'Unleashes the full power of Muspelheim'", and the
    // Wrath of Muspelheim's beam channelled (FireChannel, which checks for this status effect); and fire damage by its
    // pieces' levels (LevelSetBonus). The stats are Magic Supremacy's, kept as they were and written out here (Stats) so
    // they can be read without the game
    internal static class FirecallerArmor
    {
        private const string Prefix = "NhxFirecaller";     // NhxFirecallerHood..., $item_nhx_firecaller_hood...
        // Its name, whose level the channel's sigil and wings go by (FireChannel)
        internal const string SetName = "NhxFirecallersRegalia";

        // Its set bonus: its status effect's name, which the Wrath of Muspelheim looks for. Eitr regen +100%: the game adds
        // it to the pieces' own (+152% now, Stats), for +252% in all; and like any eitr regen, it stands still while
        // attacking, so a channelled beam drains
        internal const string SetBonus = "SE_NhxFirecallersRegalia";
        private const float SetEitrRegen = 2f;
        // And fire damage +1% for each level of the set's least upgraded piece (the user's, 2026-11-10): LevelSetBonus
        private const float SetFirePerLevel = 0.01f;
        // With the staff in hand, each hit leaves what it hits one more step weaker to fire (the user, 2026-11-11); the
        // staff alone gives none since 2026-11-14 (Weapons\Shared\ElementWeakness, through LevelSetBonus)
        private const string Weakness = "SE_NhxFireWeaknessStacking";

        // Its recipes' jute (StormcallerBase.Requirements)
        private const string Jute = "JuteRed";

        // Each piece's stats: Magic Supremacy's, as its bundle has them (read 2026-11-11), written over the cloned
        // prefab's so they're seen here; the same as Stormcaller's Raiment's until 2026-11-30, but for the cloak's
        // resistance (fire here, lightning there). Armor and durability rise by their per-level amount for each level
        // above 1; eitr regen and movement are fractions (0.32 is +32%)
        private static StormcallerBase.PieceStats Stats(string piece)
        {
            switch (piece)
            {
                case "Hood":
                    return new StormcallerBase.PieceStats
                    {
                        Armor = 22, ArmorPerLevel = 2, EitrRegen = 0.32f, Durability = 1000, DurabilityPerLevel = 200,
                        Weight = 1, Movement = 0,
                        Resistances = new HitData.DamageModPair[0],
                    };
                case "Robe":
                    return new StormcallerBase.PieceStats
                    {
                        Armor = 22, ArmorPerLevel = 2, EitrRegen = 0.54f, Durability = 1000, DurabilityPerLevel = 200,
                        Weight = 5, Movement = 0,
                        Resistances = new HitData.DamageModPair[0],
                    };
                case "Greaves":
                    return new StormcallerBase.PieceStats
                    {
                        Armor = 22, ArmorPerLevel = 2, EitrRegen = 0.54f, Durability = 1000, DurabilityPerLevel = 200,
                        Weight = 5, Movement = 0,
                        // The user's own change (2026-11-13: "those were my manual changes"): Magic Supremacy's greaves
                        // are slightly resistant
                        Resistances = new[] { StormcallerBase.Resists(HitData.DamageType.Frost, HitData.DamageModifier.Resistant) },
                    };
                default: // Cloak
                    return new StormcallerBase.PieceStats
                    {
                        Armor = 3, ArmorPerLevel = 1, EitrRegen = 0.12f, Durability = 1500, DurabilityPerLevel = 50,
                        Weight = 4, Movement = 0.1f,
                        Resistances = new[] { StormcallerBase.Resists(HitData.DamageType.Fire, HitData.DamageModifier.Resistant) },
                    };
            }
        }

        // Its pieces as made here (hood, robe, greaves, cloak): the Firecaller wears them (Bosses\CallerBosses)
        internal static readonly List<GameObject> Pieces = new List<GameObject>();

        internal static void Add()
        {
            FirecallerColors colors = FirecallerColors.Load();
            StatusEffect bonus = AddSetBonus(colors);
            string staff = Weapons.WrathOfMuspelheim.Staff.ItemName;
            Action<GameObject, ItemDrop.ItemData.SharedData> recolor = null;
            if (colors != null)
            {
                recolor = colors.Apply;
            }
            for (int i = 0; i < StormcallerBase.PieceNames.Length; i++)
            {
                string name = StormcallerBase.PieceNames[i];
                GameObject piece = StormcallerBase.AddPiece(i, Prefix, SetName, bonus, Stats(name), staff, Jute, Bosses.TwinsItems.SurtrsTearName, recolor);
                if (!piece)
                {
                    continue;
                }
                Pieces.Add(piece);
                if (name != "Cloak")
                {
                    // The legendary looks' runes (ArmorLegend), on this set only (the user, 2026-11-13: "Can we keep runes
                    // for the Firecaller set only?")
                    StormcallerBase.AddLegendRunes(piece, Prefix, SetName, staff, false);
                }
                else
                {
                    // The legendary looks' patterned cloak (ArmorLegend)
                    StormcallerBase.AddLegendCloak(piece, Prefix, SetName, staff, false);
                }
                if (name == "Robe")
                {
                    // The legendary looks at high levels: particles and signatures (ArmorLegend)
                    StormcallerBase.AddLegendFx(piece, Prefix, SetName, staff, false);
                }
            }
        }

        // Shown with the robe's icon, in red
        private static StatusEffect AddSetBonus(FirecallerColors colors)
        {
            LevelSetBonus bonus = ScriptableObject.CreateInstance<LevelSetBonus>();
            bonus.name = SetBonus;
            bonus.m_name = "$se_nhx_firecaller";
            bonus.m_tooltip = "$se_nhx_firecaller_tooltip";
            bonus.m_eitrRegenMultiplier = SetEitrRegen;
            bonus.m_setName = SetName;
            bonus.m_element = HitData.DamageType.Fire;
            bonus.m_perLevel = SetFirePerLevel;
            Sprite icon = StormcallerBase.RobeIcon();
            bonus.m_icon = colors != null ? colors.Icon(icon) : icon;
            bonus.m_staff = Weapons.WrathOfMuspelheim.Staff.NameKey;
            bonus.m_weakness = Weapons.ElementWeakness.Add(Weakness, "$se_nhx_fireweakness", "$se_nhx_firecaller_weakness",
                HitData.DamageType.Fire, bonus.m_icon);
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(bonus, false));
            return bonus;
        }
    }
}
