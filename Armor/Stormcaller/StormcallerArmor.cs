using System.Collections.Generic;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons.Armor.Stormcaller
{
    // Stormcaller's Raiment: Magic Supremacy's Stormcaller set as made (built by Armor\Shared\StormcallerBase, which it
    // shares with the Firecaller's Regalia), its stats and set bonus here to tweak. Its bonus, the user's picks
    // (2026-11-10): with the Staff of Storms, its secondary attack becomes the Eye of the Storm (StormEye) and a dodge
    // Lightning Step (LightningStep), and the robe's crystal crackles (ArmorCrackle); and lightning damage by its pieces'
    // levels, as the Firecaller's fire (LevelSetBonus). The stats are Magic Supremacy's, kept as they were and written
    // out here (Stats) so they can be read without the game
    internal static class StormcallerArmor
    {
        private const string Prefix = "NhxStormcaller";   // NhxStormcallerHood..., $item_nhx_stormcaller_hood...
        private const string SetName = "NhxStormcallersRaiment";

        // Its set bonus: its status effect's name, which the Staff of Storms looks for; eitr regen +100% and lightning
        // damage +1% for each level of the set's least upgraded piece, as the Firecaller's fire (the user's, 2026-11-10)
        internal const string SetBonus = "SE_NhxStormcallersRaiment";
        private const float SetEitrRegen = 2f;
        private const float SetLightningPerLevel = 0.01f;
        // With the staff in hand, each hit leaves what it hits one more step weaker to lightning (the user, 2026-11-11);
        // the staff alone gives none since 2026-11-14 (Weapons\Shared\ElementWeakness, through LevelSetBonus)
        private const string Weakness = "SE_NhxLightningWeaknessStacking";

        // Its recipes' jute (StormcallerBase.Requirements)
        private const string Jute = "JuteBlue";

        // Each piece's stats: Magic Supremacy's, as its bundle has them (read 2026-11-11), written over the cloned
        // prefab's so they're seen here; the same as the Firecaller's Regalia's until 2026-11-30, but for the cloak's
        // resistance (lightning here, fire there). Armor and durability rise by their per-level amount for each level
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
                        Resistances = new[] { StormcallerBase.Resists(HitData.DamageType.Lightning, HitData.DamageModifier.Resistant) },
                    };
            }
        }

        // Its pieces as made here (hood, robe, greaves, cloak): the Stormcaller wears them (Bosses\CallerBosses)
        internal static readonly List<GameObject> Pieces = new List<GameObject>();

        internal static void Add()
        {
            StatusEffect bonus = AddSetBonus();
            string staff = Weapons.StaffOfStorms.Staff.ItemName;
            for (int i = 0; i < StormcallerBase.PieceNames.Length; i++)
            {
                string name = StormcallerBase.PieceNames[i];
                GameObject piece = StormcallerBase.AddPiece(i, Prefix, SetName, bonus, Stats(name), staff, Jute, Bosses.TwinsItems.StormheartName);
                if (!piece)
                {
                    continue;
                }
                Pieces.Add(piece);
                if (name == "Cloak")
                {
                    // The legendary looks' patterned cloak (ArmorLegend)
                    StormcallerBase.AddLegendCloak(piece, Prefix, SetName, staff, true);
                }
                if (name != "Robe")
                {
                    continue;
                }
                AddCrackle(piece);
                // The legendary looks at high levels: particles and signatures (ArmorLegend)
                StormcallerBase.AddLegendFx(piece, Prefix, SetName, staff, true);
            }
        }

        // Shown with the robe's icon
        private static StatusEffect AddSetBonus()
        {
            LevelSetBonus bonus = ScriptableObject.CreateInstance<LevelSetBonus>();
            bonus.name = SetBonus;
            bonus.m_name = "$se_nhx_stormcaller";
            bonus.m_tooltip = "$se_nhx_stormcaller_tooltip";
            bonus.m_eitrRegenMultiplier = SetEitrRegen;
            bonus.m_setName = SetName;
            bonus.m_element = HitData.DamageType.Lightning;
            bonus.m_perLevel = SetLightningPerLevel;
            bonus.m_icon = StormcallerBase.RobeIcon();
            bonus.m_staff = Weapons.StaffOfStorms.Staff.NameKey;
            bonus.m_weakness = Weapons.ElementWeakness.Add(Weakness, "$se_nhx_lightningweakness", "$se_nhx_stormcaller_weakness",
                HitData.DamageType.Lightning, bonus.m_icon);
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(bonus, false));
            return bonus;
        }

        // The robe's crystal crackles, with the whole set on and the staff in hand
        private static void AddCrackle(GameObject robe)
        {
            Transform skin = robe.transform.Find("attach_skin");
            if (!skin)
            {
                return;
            }
            ArmorCrackle crackle = skin.gameObject.AddComponent<ArmorCrackle>();
            crackle.m_set = StormcallerBase.SetHashes(Prefix);
            crackle.m_staff = Weapons.StaffOfStorms.Staff.ItemName.GetStableHashCode();
            crackle.m_look = Weapons.StaffOfStorms.Staff.Look;
            crackle.m_setName = SetName;
        }
    }
}
