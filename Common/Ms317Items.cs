using System;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons
{
    // Magic Supremacy 3.1.7's Lightcaller set (Armor\Lightcaller\LightcallerArmor) and Springbloom Parasol
    // (Weapons\SpringbloomParasol\Parasol), becoming the Lightcaller mage tank (the user's design, 2026-11-28; the design
    // doc). The Bloodcaller set, Blood Requiem, Sanguine Concord and the Candle of Vital Light were tried with them, and
    // taken out (the user, 2026-11-29: "remove from the mod the assets we're not using"), as Tempest Eye and Luminaris were
    // (2026-11-28). The parasol's sigils are still copies of the Candle's (ParasolSigils).
    // They start from Magic Supremacy's prefabs, the user's pick (2026-11-28, "Prefabs only"), without what its own code
    // adds to them. Its set's aura has no owner, which Magic Supremacy gives it (PrefabOwnerBinder), so it would heal
    // everyone within reach, enemies too: it heals friends only (Armor\Lightcaller\FriendlyAura, the tank design's step 6).
    // The rest is ours: the set's stats and bonus (LightcallerArmor), and the parasol's attacks with the set and nothing
    // without it (ParasolChannel, ParasolTendrils, ParasolSigils).
    // What's shared here (the user's refactor, 2026-11-30, split it from the items themselves): the prefabs their attacks
    // and aura create, registered so that every game has them; the status effects asked for by name; the sounds through
    // the game's mixer (AudioRouting); and each item under our name, a North item (the tank design's step 8, agreed with
    // the user 2026-11-29; the doc's "Step 8: the North tier and the tank log") made at the Galdr Table of the North's
    // materials and refined at the Forge of Potential. All from their own bundle, Plugin.Assets317 (Tools\slim_bundle.py).
    internal static class Ms317Items
    {
        // Crafted at the Galdr Table as low as their max level allows, so that their last upgrade there needs the whole
        // table, as the game asks one more station level for each (StationFor)
        private const string GaldrTable = "$piece_magetable";
        // Its top level, as the game has it (GaldrTableTop): 5 with its four extensions, the North's Standing Loom the
        // fourth
        private static int s_galdrTableTop = 1;

        // The Forge of Potential's idols for the North items, which list them there for refining past their max level
        // (the user, 2026-11-29, "build it like that, parasol included"): the Galdr Table up to the max level, then the
        // Forge. Bloodgold, the last tier, so NhxIdolProgression asks for it at every level. One for each refinement and
        // nothing else (Piece.Requirement.GetAmount); never asked at the Galdr Table (AddItem)
        internal const string ArmorIdol = "Upgrader7Armor";      // Bloodgold Protection Idol
        internal const string WeaponIdol = "Upgrader7Weapon";    // Bloodgold Battle Idol

        // Before the items (LightcallerArmor.Add, Parasol.Add)
        internal static void Add()
        {
            s_galdrTableTop = GaldrTableTop();
            AddPrefabs();
        }

        // What the items' attacks, projectiles and auras create, all listed in the bundle (Tools\slim_bundle.py): those
        // with a ZNetView are networked, so the game needs them registered for the other games to create their copies.
        // Magic Supremacy registers the same by name. The items themselves are registered as ours (AddItem)
        private static void AddPrefabs()
        {
            foreach (GameObject prefab in Plugin.Assets317.LoadAllAssets<GameObject>())
            {
                if (prefab.GetComponent<ItemDrop>())
                {
                    continue;
                }
                if (prefab.GetComponent<ZNetView>())
                {
                    PrefabManager.Instance.AddPrefab(prefab);
                }
                AudioRouting.Add(prefab);
            }
        }

        // A status effect asked for by name (Aoe.m_statusEffect), which the game finds by name in ObjectDB, with its
        // localization keys' last part ($se_nhx_..., and ..._tooltip; Magic Supremacy's English texts)
        internal static void AddNamedEffect(string name, string key)
        {
            StatusEffect effect = Plugin.Assets317.LoadAsset<StatusEffect>(name);
            if (!effect)
            {
                Plugin.Log.LogWarning($"{name} isn't in the asset bundle: the aura that asks for it does nothing.");
                return;
            }
            AddStatusEffect(effect, key);
        }

        // With our localization keys, which carry Magic Supremacy's English texts
        internal static void AddStatusEffect(StatusEffect effect, string key)
        {
            effect.m_name = "$se_nhx_" + key;
            effect.m_tooltip = "$se_nhx_" + key + "_tooltip";
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(effect, false));
        }

        // An item made from Magic Supremacy's prefab `prefabName`: named `name`, with its localization key's last part
        // ($item_nhx_...; the names are Magic Supremacy's English ones). setUp makes it ours (its stats, attacks and
        // looks), then its sounds go through the game's mixer and its recipe is made: crafted and repaired at the Galdr
        // Table, at the level its max level allows (StationFor), refined at the Forge of Potential with its idol. The
        // recipe: each requirement's amount for crafting, then for each upgrade at the Galdr Table (which the game
        // multiplies as the level goes up: 1, 2, 4 and 4.5 times for levels 2 to 5, Piece.Requirement.GetAmount); an
        // amount of 0 for crafting: upgrades only. Its shared data, or none if the bundle hasn't the prefab
        internal static ItemDrop.ItemData.SharedData AddItem(string prefabName, string name, string key,
            RequirementConfig[] requirements, Action<GameObject, ItemDrop.ItemData.SharedData> setUp)
        {
            GameObject model = Plugin.Assets317.LoadAsset<GameObject>(prefabName);
            if (!model)
            {
                Plugin.Log.LogError($"No {name}: {prefabName} isn't in the asset bundle.");
                return null;
            }
            GameObject prefab = PrefabManager.Instance.CreateClonedPrefab(name, model);
            ItemDrop.ItemData.SharedData shared = prefab.GetComponent<ItemDrop>().m_itemData.m_shared;
            shared.m_name = "$item_nhx_" + key;
            shared.m_description = "$item_nhx_" + key + "_description";
            setUp?.Invoke(prefab, shared);
            AudioRouting.Add(prefab);
            int stationLevel = StationFor(shared.m_maxQuality);
            Plugin.Log.LogInfo($"{name}: armor {shared.m_armor} (+{shared.m_armorPerLevel} a level), durability {shared.m_maxDurability} (+{shared.m_durabilityPerLevel} a level), up to level {shared.m_maxQuality}; crafted at Galdr Table level {stationLevel} of {s_galdrTableTop}.");
            foreach (RequirementConfig requirement in requirements)
            {
                if (!PrefabManager.Cache.GetPrefab<ItemDrop>(requirement.Item))
                {
                    Plugin.Log.LogWarning($"{name}'s recipe asks for {requirement.Item}, which the game doesn't have: it's left out.");
                }
            }

            CustomItem custom = new CustomItem(prefab, false, new ItemConfig
            {
                CraftingStation = CraftingStations.GaldrTable,
                RepairStation = CraftingStations.GaldrTable,
                MinStationLevel = stationLevel,
                Requirements = requirements,
            });
            // The idol, as in the game's recipes from the Mistlands on (and the Stormcaller sets'): a Forge of Potential
            // requirement, which crafting and the Galdr Table's upgrades don't ask for, and which lists the item at the
            // Forge. Jotunn has no setting for it. Its requirement items are placeholders until the game loads, named
            // after the real ones
            foreach (Piece.Requirement requirement in custom.Recipe.Recipe.m_resources)
            {
                if (requirement.m_resItem && (requirement.m_resItem.name.EndsWith(ArmorIdol) || requirement.m_resItem.name.EndsWith(WeaponIdol)))
                {
                    requirement.m_upgraderResource = true;
                }
            }
            ItemManager.Instance.AddItem(custom);
            return shared;
        }

        // The game asks one more station level for each upgrade (Recipe.GetRequiredStationLevel: the recipe's level, plus
        // the item's level less one), so an item crafted at a level higher than this couldn't reach its max level
        internal static int StationFor(int maxQuality)
        {
            return Mathf.Clamp(s_galdrTableTop + 1 - maxQuality, 1, s_galdrTableTop);
        }

        // 1, and one for each of the game's extensions to the Galdr Table (piece_magetable_ext, then ext2 and on)
        private static int GaldrTableTop()
        {
            int level = 1;
            for (int i = 1; i <= 9; i++)
            {
                StationExtension extension = PrefabManager.Cache.GetPrefab<StationExtension>(i == 1 ? "piece_magetable_ext" : "piece_magetable_ext" + i);
                if (extension && extension.m_craftingStation && extension.m_craftingStation.m_name == GaldrTable)
                {
                    level++;
                }
            }
            return level;
        }
    }
}
