using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons
{
    // Magic Supremacy 3.1.7's Lightcaller set and Springbloom Parasol, becoming the Lightcaller mage tank (the user's design,
    // 2026-11-28; the design doc). The Bloodcaller set, Blood Requiem, Sanguine Concord and the Candle of Vital Light were
    // tried with them, and taken out (the user, 2026-11-29: "remove from the mod the assets we're not using"), as Tempest
    // Eye and Luminaris were (2026-11-28). The parasol's sigils are still copies of the Candle's (ParasolSigils).
    // They start from Magic Supremacy's prefabs, the user's pick (2026-11-28, "Prefabs only"), without what its own code
    // adds to them. Its set's aura has no owner, which Magic Supremacy gives it (PrefabOwnerBinder), so it would heal
    // everyone within reach, enemies too: it heals friends only (PrefabItemFixes.FriendlyAura, the tank design's step 6).
    // The rest is ours: the set's stats and bonus (Armor\LightcallerArmor), and the parasol's attacks with the set and
    // nothing without it (ParasolChannel, ParasolTendrils, ParasolSigils).
    // What this does: the items under our names, North items (the tank design's step 8, agreed with the user 2026-11-29;
    // the doc's "Step 8: the North tier and the tank log") made at the Galdr Table of the North's materials and refined at
    // the Forge of Potential; the prefabs their attacks and aura create, registered so that every game has them; the
    // status effects asked for by name; the sounds through the game's mixer (AudioRouting). All from their own bundle,
    // Plugin.Assets317 (Tools\slim_bundle.py).
    internal static class PrefabItems
    {
        // Magic Supremacy's prefab, and the item made from it here: its name, and its localization key's last part
        // ($item_nhx_...; the names are Magic Supremacy's English ones). For a set's pieces, its set bonus's key's last
        // part ($se_nhx_...). For an item with a look of its own on the back, the embedded model part file it comes
        // from (AddBackLook)
        private struct Item
        {
            internal string Prefab, Name, Key, Set, BackLook;
            internal RequirementConfig[] Requirements;
        }

        // The status effects asked for by name (Aoe.m_statusEffect), which the game finds by name in ObjectDB, and their
        // localization keys' last part ($se_nhx_..., and ..._tooltip; Magic Supremacy's English texts)
        private static readonly string[][] NamedEffects =
        {
            new[] { "SE_LightcallerAura_DO", "lightcaller_aura" },             // the Lightcaller set's aura
            new[] { "SE_WindcallerShield_DO", "windcaller_shield" },           // the Parasol's attack
            new[] { "SE_WindcallerPetal_DO", "windcaller_petal" },             // and its secondary attack
        };

        // The Lightcaller set's aura, which heals friends only (FriendlyAura)
        private const string LightcallerAura = "aura_lightcaller_set_DO";

        // Crafted at the Galdr Table as low as their max level allows (Armor\LightcallerArmor), so that their last upgrade
        // there needs the whole table, as the game asks one more station level for each (StationFor)
        private const string GaldrTable = "$piece_magetable";
        // Its top level, as the game has it (GaldrTableTop): 5 with its four extensions, the North's Standing Loom the
        // fourth
        private static int s_galdrTableTop = 1;

        // The Forge of Potential's idols for the North items, which list them there for refining past their max level
        // (the user, 2026-11-29, "build it like that, parasol included"): the Galdr Table up to the max level, then the
        // Forge. Bloodgold, the last tier, so NhxIdolProgression asks for it at every level. One for each refinement and
        // nothing else (Piece.Requirement.GetAmount); never asked at the Galdr Table (AddItem)
        private const string ArmorIdol = "Upgrader7Armor";      // Bloodgold Protection Idol
        private const string WeaponIdol = "Upgrader7Weapon";    // Bloodgold Battle Idol

        // The recipes: each requirement's amount for crafting, then for each upgrade at the Galdr Table (which the game
        // multiplies as the level goes up: 1, 2, 4 and 4.5 times for levels 2 to 5, Piece.Requirement.GetAmount). An amount
        // of 0 for crafting: upgrades only
        private static readonly Item[] Items =
        {
            // The Lightcaller set, its stats and set bonus in Armor\LightcallerArmor: a North set (Mistlands in Magic Supremacy),
            // its armor and durability first the Protector's pieces' (the user, 2026-11-29: "on par with the Protector
            // armor set that drops in the North in terms of armor and durability"), and the Cape of the Caller's for the
            // cape, the Protector having none. Of the North's materials (the user's list, 2026-11-29; the amounts are
            // first guesses): Moose Hide the body of each piece, Seal Pelt (SealHide) the warm lining, Moose Sinew the
            // thread, Bloodgold (Gold) the gold trim, Frostcore the magic core, Liquid Frost (FrozenFuel) hardening each
            // upgrade, as the game's North casts are "hardened with frost"
            new Item
            {
                Prefab = "ArmorLightcallerHelmet_DO", Name = "NhxLightcallerHood", Key = "lightcaller_hood", Set = "lightcaller",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 8, 0),
                    new RequirementConfig("SealHide", 4, 0),
                    new RequirementConfig("Gold", 6, 2),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(ArmorIdol, 1, 0, false),
                },
            },
            new Item
            {
                Prefab = "ArmorLightcallerChest_DO", Name = "NhxLightcallerVestments", Key = "lightcaller_vestments", Set = "lightcaller",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 12, 0),
                    new RequirementConfig("SealHide", 6, 0),
                    new RequirementConfig("MooseSinew", 8, 0),
                    new RequirementConfig("Gold", 10, 3),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(ArmorIdol, 1, 0, false),
                },
            },
            new Item
            {
                Prefab = "ArmorLightcallerLegs_DO", Name = "NhxLightcallerLegwraps", Key = "lightcaller_legwraps", Set = "lightcaller",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 10, 0),
                    new RequirementConfig("MooseSinew", 6, 0),
                    new RequirementConfig("Gold", 8, 2),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(ArmorIdol, 1, 0, false),
                },
            },
            new Item
            {
                Prefab = "ArmorLightcallerCape_DO", Name = "NhxLightcallerCape", Key = "lightcaller_cape", Set = "lightcaller",
                Requirements = new[]
                {
                    new RequirementConfig("SealHide", 8, 0),
                    new RequirementConfig("MooseSinew", 6, 0),
                    new RequirementConfig("FrostCore", 2, 0),
                    new RequirementConfig("FrozenFuel", 4, 2),
                    new RequirementConfig(ArmorIdol, 1, 0, false),
                },
            },
            // The Springbloom Parasol: a shield on you and allies within 7 m (Elemental Magic), and its secondary attack's
            // buff (carry weight, speed, jump, slower falls). Closed on the back (the user, 2026-11-28: "an umbrella that
            // is always open. Do you see a way of closing it when sheathing the weapon?"; Tools\fold_parasol.py). With
            // the Lightcaller set, the tank's weapon (ParasolChannel). A North weapon like the set (the user, 2026-11-29:
            // "The parasol will also become a North weapon, also craftable at the Galdr Table"), its durability and levels
            // in Armor\LightcallerArmor (Northern Vengeance's, the game's North staff, to start with): the Barka's Frozen
            // Branch (the user's pick, over its trophy), Timberwood (Frostwood) for its shaft, Bloodgold, Frostcore, and
            // Liquid Frost for upgrades
            new Item
            {
                Prefab = "StaffWindcallerBuff_DO", Name = "NhxSpringbloomParasol", Key = "springbloomparasol",
                BackLook = "parasol_closed",
                Requirements = new[]
                {
                    new RequirementConfig("BarkaBranch", 1, 0),
                    new RequirementConfig("Frostwood", 20, 0),
                    new RequirementConfig("Gold", 8, 4),
                    new RequirementConfig("FrostCore", 2, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                    new RequirementConfig(WeaponIdol, 1, 0, false),
                },
            },
        };

        private static readonly HashSet<StatusEffect> s_setBonuses = new HashSet<StatusEffect>();

        internal static void Add()
        {
            s_galdrTableTop = GaldrTableTop();
            AddFixes();
            AddPrefabs();
            AddNamedEffects();
            foreach (Item item in Items)
            {
                AddItem(item);
            }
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

        // On the prefabs, before anything copies them
        private static void AddFixes()
        {
            GameObject aura = Plugin.Assets317.LoadAsset<GameObject>(LightcallerAura);
            if (aura)
            {
                aura.AddComponent<FriendlyAura>();
                Armor.LightcallerArmor.TuneAura(aura);
            }
            else
            {
                Plugin.Log.LogWarning($"{LightcallerAura} isn't in the asset bundle: the Lightcaller set has no aura.");
            }
        }

        private static void AddNamedEffects()
        {
            foreach (string[] named in NamedEffects)
            {
                StatusEffect effect = Plugin.Assets317.LoadAsset<StatusEffect>(named[0]);
                if (!effect)
                {
                    Plugin.Log.LogWarning($"{named[0]} isn't in the asset bundle: the aura that asks for it does nothing.");
                    continue;
                }
                AddStatusEffect(effect, named[1]);
            }
        }

        // With our localization keys, which carry Magic Supremacy's English texts
        private static void AddStatusEffect(StatusEffect effect, string key)
        {
            effect.m_name = "$se_nhx_" + key;
            effect.m_tooltip = "$se_nhx_" + key + "_tooltip";
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(effect, false));
        }

        private static void AddItem(Item item)
        {
            GameObject model = Plugin.Assets317.LoadAsset<GameObject>(item.Prefab);
            if (!model)
            {
                Plugin.Log.LogError($"No {item.Name}: {item.Prefab} isn't in the asset bundle.");
                return;
            }
            GameObject prefab = PrefabManager.Instance.CreateClonedPrefab(item.Name, model);
            ItemDrop.ItemData.SharedData shared = prefab.GetComponent<ItemDrop>().m_itemData.m_shared;
            shared.m_name = "$item_nhx_" + item.Key;
            shared.m_description = "$item_nhx_" + item.Key + "_description";
            // The Lightcaller set's own stats and set bonus (Armor\LightcallerArmor)
            if (item.Set == "lightcaller")
            {
                Armor.LightcallerArmor.Apply(item.Name, shared);
            }
            // The set bonus is the same object for the set's four pieces: registered once, with the first
            StatusEffect bonus = shared.m_setStatusEffect;
            if (item.Set != null && bonus && s_setBonuses.Add(bonus))
            {
                AddStatusEffect(bonus, item.Set);
            }
            // The parasol in the Lightcaller set's white and gold, before its look on the back is copied from it
            if (item.Name == ParasolChannel.ItemPrefab)
            {
                ParasolLook.Apply(prefab);
            }
            if (item.BackLook != null)
            {
                AddBackLook(prefab, item.BackLook);
            }
            // The parasol's channel with the Lightcaller set, instead of Magic Supremacy's shield, and its durability and
            // levels (Armor\LightcallerArmor)
            if (item.Name == ParasolChannel.ItemPrefab)
            {
                ParasolChannel.Add(shared);
                Armor.LightcallerArmor.ApplyParasol(shared);
            }
            // The cape's cloth glowing less, and more with the parasol
            if (item.Name == "NhxLightcallerCape")
            {
                LightcallerCapeGlow.Add(prefab);
            }
            AudioRouting.Add(prefab);
            int stationLevel = StationFor(shared.m_maxQuality);
            Plugin.Log.LogInfo($"{item.Name}: armor {shared.m_armor} (+{shared.m_armorPerLevel} a level), durability {shared.m_maxDurability} (+{shared.m_durabilityPerLevel} a level), up to level {shared.m_maxQuality}; crafted at Galdr Table level {stationLevel} of {s_galdrTableTop}.");
            TankLog.Stats(item.Name, shared, stationLevel);
            foreach (RequirementConfig requirement in item.Requirements)
            {
                if (!PrefabManager.Cache.GetPrefab<ItemDrop>(requirement.Item))
                {
                    Plugin.Log.LogWarning($"{item.Name}'s recipe asks for {requirement.Item}, which the game doesn't have: it's left out.");
                }
            }

            CustomItem custom = new CustomItem(prefab, false, new ItemConfig
            {
                CraftingStation = CraftingStations.GaldrTable,
                RepairStation = CraftingStations.GaldrTable,
                MinStationLevel = stationLevel,
                Requirements = item.Requirements,
            });
            // The idol, as in the game's recipes from the Mistlands on (and StormcallerArmor's): a Forge of Potential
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
        }

        // The game asks one more station level for each upgrade (Recipe.GetRequiredStationLevel: the recipe's level, plus
        // the item's level less one), so an item crafted at a level higher than this couldn't reach its max level
        private static int StationFor(int maxQuality)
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

        // A look of its own on the back: the game shows an item's child attach_back there, if it has one, instead of its
        // attach (VisEquipment.AttachItem). This one is a copy of its attach, its model's mesh (attach's only one) swapped
        // for the part "closed" of the embedded file `resource` (Staves\ModelParts), which keeps its submeshes' materials
        private static void AddBackLook(GameObject prefab, string resource)
        {
            Transform attach = prefab.transform.Find("attach");
            MeshFilter[] filters = attach ? attach.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
            Dictionary<string, Staves.ModelParts.Part> parts = Staves.ModelParts.Load(resource, "Nhx" + prefab.name + "_");
            if (filters.Length != 1 || parts == null || !parts.TryGetValue("closed", out Staves.ModelParts.Part part))
            {
                Plugin.Log.LogWarning($"No look on the back for {prefab.name}: {(filters.Length != 1 ? $"its attach has {filters.Length} meshes, not 1" : resource + " isn't in the DLL as expected")}.");
                return;
            }
            GameObject back = Object.Instantiate(attach.gameObject, prefab.transform, false);
            back.name = "attach_back";
            // Hidden on the item as it lies on the ground (the game shows the copy it makes); and first, as the game takes
            // whichever of attach_back and attach it finds first
            back.SetActive(false);
            back.transform.SetSiblingIndex(0);
            MeshFilter model = back.GetComponentInChildren<MeshFilter>(true);
            model.sharedMesh = part.m_mesh;
            PlaceBackLook(model.transform, part.m_mesh);
            // What the back has no use for: the effects when it's held (the game doesn't start them there), and the
            // collider, the open parasol's shape
            Transform equipped = back.transform.Find("equiped");
            if (equipped)
            {
                Object.DestroyImmediate(equipped.gameObject);
            }
            foreach (Collider collider in back.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(collider);
            }
        }

        // Where the closed parasol lies on the back. The game puts an item's attach_back on its back joint as it is, there
        // with its tip over the right shoulder and its handle at the left hip; the user (2026-11-28, from a screenshot):
        // "flip it both horizontal and vertical so that the handle is the one sticking over the right shoulder? And maybe to
        // push it lower down on the back too?". In the joint's frame its shaft runs along z, its tip toward +z. It's turned
        // end over end (around x) and slid back along z so that its handle's end is where its tip was: the same line on the
        // back, its ends swapped. Then BackDown meters further down that line (toward the left hip), and turned BackRoll
        // degrees around its shaft (which side of the paper faces out). The user's picks (2026-11-28, tried in the game with
        // a console command since removed: "I used 0.55 45")
        private const float BackDown = 0.55f;
        private const float BackRoll = 45f;

        private static void PlaceBackLook(Transform model, Mesh mesh)
        {
            // The handle's end (the mesh's lowest z), turned end over end, comes where the tip (its highest) was
            float span = (mesh.bounds.min.z + mesh.bounds.max.z) * model.localScale.z;
            Quaternion turn = Quaternion.AngleAxis(180f, Vector3.right) * Quaternion.AngleAxis(BackRoll, Vector3.forward);
            model.localPosition = turn * model.localPosition + Vector3.forward * (span - BackDown);
            model.localRotation = turn * model.localRotation;
        }
    }
}
