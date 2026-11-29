using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons
{
    // Magic Supremacy 3.1.7's Lightcaller and Bloodcaller sets and its Blood Requiem staff, to try out before they become
    // Deep North sets (the user, 2026-11-28; the Bloodcaller set already is one in Magic Supremacy). Then more staves to get
    // a feel of before keeping 2 or 3 (the user, 2026-11-28): Sanguine Concord, the Candle of Vital Light and the
    // Springbloom Parasol. Tempest Eye and Luminaris were tried too, and taken out (the user, 2026-11-28: "we won't be
    // keeping those").
    // They're as its prefabs make them, the user's pick (2026-11-28, "Prefabs only"): their stats, attacks, projectiles,
    // set bonuses and auras, without what Magic Supremacy's own code adds to them. Except two things, for the staves whose
    // main attack wouldn't work without them (the user's pick, 2026-11-28; PrefabItemFixes): Sanguine Concord's pellets
    // heal allies, and the Candle's sigil heals once and goes, 3 at most. Otherwise, as of 3.1.7:
    // - the sets' auras have no owner, which Magic Supremacy gives them (PrefabOwnerBinder). The Bloodcaller's marks
    //   everyone within 30 m, its wearer too. The Lightcaller's would heal everyone within 8 m, enemies too: it heals
    //   friends only (FriendlyAura, the Lightcaller tank design's step 6)
    // - the Bloodcaller's mark does nothing. Magic Supremacy heals the wearer when a marked enemy dies (DeathTriggerSpawn)
    // - Blood Requiem's pellets heal 1 health each (the game's healthReturn), without Magic Supremacy's 1.5 more
    //   (ProjectileLifeSteal). Its secondary attack's zone asks for a status effect SE_BloodDebuff_DO that isn't in the
    //   bundle (it has SE_BloodcallerDebuff_DO), so it only damages, as in Magic Supremacy
    // - the pieces' max health, max eitr and skill levels, which come from Magic Supremacy's code (ExtraStats,
    //   ItemDropExtendedStats), aren't there, nor Sanguine Concord's buff's 50 max health (ExtraStats)
    // - each attack costs the primary attack's eitr, as the game charges it (Magic Supremacy's AttackEitrFix charges each
    //   its own, as Staves\AttackEitr does ours): before the skill discount, Blood Requiem's secondary attack 40 eitr on top
    //   of its 100 health. Sanguine Concord's main attack costs no eitr, so its secondary attack costs none either (50 in
    //   Magic Supremacy); the Candle's secondary 25 (60). The Parasol's costs its own 80 (ParasolChannel)
    // - the Parasol's and Sanguine Concord's buffs stack (Magic Supremacy keeps 2 at most, and one shield: SeCount)
    // The Parasol is becoming more than its prefab: with the Lightcaller set, a channel instead of its shield, and nothing
    // without the set (ParasolChannel; the user's design, 2026-11-28)
    // What this does: the items under our names, crafted at the Galdr Table from Magic Supremacy's recipes (the user's
    // pick, 2026-11-28; Recipes); the prefabs their attacks and auras create, registered so that every game has them; the
    // status effects asked for by name; the sounds through the game's mixer (AudioRouting). All from their own bundle,
    // Plugin.Assets317 (Tools\slim_bundle.py).
    // The Lightcaller set and the parasol are North items (the tank design's step 8, agreed with the user 2026-11-29; the
    // doc's "Step 8: the North tier and the tank log"): the North's materials instead of Magic Supremacy's recipes, and
    // the armor and durability of the game's own North items (CopyStats).
    internal static class PrefabItems
    {
        // Magic Supremacy's prefab, and the item made from it here: its name, and its localization key's last part
        // ($item_nhx_...; the names are Magic Supremacy's English ones). For a set's pieces, its set bonus's key's last
        // part ($se_nhx_...). For an item with a look of its own on the back, the embedded model part file it comes
        // from (AddBackLook)
        private struct Item
        {
            internal string Prefab, Name, Key, Set, BackLook;
            // For a North item, the game's item whose armor, durability and max level it takes (CopyStats)
            internal string StatsFrom;
            internal RequirementConfig[] Requirements;
        }

        // The status effects asked for by name (Aoe.m_statusEffect, and FriendlyHeal's), which the game finds by name in
        // ObjectDB, and their localization keys' last part ($se_nhx_..., and ..._tooltip; Magic Supremacy's English texts)
        private static readonly string[][] NamedEffects =
        {
            new[] { "SE_LightcallerAura_DO", "lightcaller_aura" },             // the Lightcaller set's aura
            new[] { "SE_BloodcallerDeathTrigger_DO", "bloodcaller_mark" },     // the Bloodcaller set's aura
            new[] { "SE_BloodcallerHeal_DO", "bloodcaller_heal" },             // Sanguine Concord's pellets
            new[] { "SE_BloodcallerBuff_DO", "bloodcaller_buff" },             // and its secondary attack
            new[] { "SE_LightcallerSigil_DO", "lightcaller_heal" },            // the Candle's sigil, named as its heal
            new[] { "SE_LightcallerHeal_DO", "lightcaller_heal" },             // and its secondary attack
            new[] { "SE_WindcallerShield_DO", "windcaller_shield" },           // the Parasol's attack
            new[] { "SE_WindcallerPetal_DO", "windcaller_petal" },             // and its secondary attack
        };

        // The two fixes (PrefabItemFixes): Sanguine Concord's pellets, and the effect they give the first ally they meet
        private const string HealPellet = "projectile_bloodcaller_staff_heal_DO";
        private const string HealPelletEffect = "SE_BloodcallerHeal_DO";
        // The Candle's sigil, its flash as it heals and goes (Magic Supremacy's), and how many each player can have
        private const string Sigil = "aoe_lightcaller_staff_sigil_DO";
        private const string SigilFlash = "fx_lightcaller_staff_sigil_hit_DO";
        private const int MaxSigils = 3;
        // The Lightcaller set's aura, which heals friends only (FriendlyAura)
        private const string LightcallerAura = "aura_lightcaller_set_DO";

        // Crafted at the Galdr Table with no extension, upgraded there up to Magic Supremacy's level 4 (one more station
        // level for each: 2, 3 and 4). Magic Supremacy crafts them at its own table (the Magic Weaver, levels 2 to 4).
        // The North items as low as their max level allows, so that their last upgrade needs the whole table (StationFor)
        private const int StationLevel = 1;
        private const string GaldrTable = "$piece_magetable";
        // Its top level, as the game has it (GaldrTableTop): 5 with its four extensions, the North's Standing Loom the
        // fourth
        private static int s_galdrTableTop = 1;

        // Magic Supremacy's recipes (3.1.7), without its own materials (light, storm and blood spirits, bronze fittings):
        // each requirement's amount for crafting, then for each upgrade (which the game multiplies as the level goes up:
        // 1, 2, 4 and 4.5 times for levels 2 to 5, Piece.Requirement.GetAmount). An amount of 0 for crafting: upgrades only
        private static readonly Item[] Items =
        {
            // The Lightcaller set, and its set bonus SE_LightcallerArmor_DO: a North set (Mistlands in Magic Supremacy),
            // with the armor and durability of the Protector's pieces (the user, 2026-11-29: "on par with the Protector
            // armor set that drops in the North in terms of armor and durability"), and the Cape of the Caller's for the
            // cape, the Protector having none. Of the North's materials (the user's list, 2026-11-29; the amounts are
            // first guesses): Moose Hide the body of each piece, Seal Pelt (SealHide) the warm lining, Moose Sinew the
            // thread, Bloodgold (Gold) the gold trim, Frostcore the magic core, Liquid Frost (FrozenFuel) hardening each
            // upgrade, as the game's North casts are "hardened with frost"
            new Item
            {
                Prefab = "ArmorLightcallerHelmet_DO", Name = "NhxLightcallerHood", Key = "lightcaller_hood", Set = "lightcaller",
                StatsFrom = "HelmetDNHeavy",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 8, 0),
                    new RequirementConfig("SealHide", 4, 0),
                    new RequirementConfig("Gold", 6, 2),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                },
            },
            new Item
            {
                Prefab = "ArmorLightcallerChest_DO", Name = "NhxLightcallerVestments", Key = "lightcaller_vestments", Set = "lightcaller",
                StatsFrom = "ArmorDeepNorthHeavyChest",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 12, 0),
                    new RequirementConfig("SealHide", 6, 0),
                    new RequirementConfig("MooseSinew", 8, 0),
                    new RequirementConfig("Gold", 10, 3),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                },
            },
            new Item
            {
                Prefab = "ArmorLightcallerLegs_DO", Name = "NhxLightcallerLegwraps", Key = "lightcaller_legwraps", Set = "lightcaller",
                StatsFrom = "ArmorDeepNorthHeavylegs",
                Requirements = new[]
                {
                    new RequirementConfig("MooseHide", 10, 0),
                    new RequirementConfig("MooseSinew", 6, 0),
                    new RequirementConfig("Gold", 8, 2),
                    new RequirementConfig("FrostCore", 1, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
                },
            },
            new Item
            {
                Prefab = "ArmorLightcallerCape_DO", Name = "NhxLightcallerCape", Key = "lightcaller_cape", Set = "lightcaller",
                StatsFrom = "CapeDeepNorthMage",
                Requirements = new[]
                {
                    new RequirementConfig("SealHide", 8, 0),
                    new RequirementConfig("MooseSinew", 6, 0),
                    new RequirementConfig("FrostCore", 2, 0),
                    new RequirementConfig("FrozenFuel", 4, 2),
                },
            },
            // The Bloodcaller set (Deep North in Magic Supremacy), and its set bonus SE_BloodcallerArmor_DO
            new Item
            {
                Prefab = "ArmorBloodcallerHelmet_DO", Name = "NhxBloodcallerAdornment", Key = "bloodcaller_adornment", Set = "bloodcaller",
                Requirements = new[]
                {
                    new RequirementConfig("NornThread", 3, 2),
                    new RequirementConfig("GiantBloodSack", 10, 0),
                },
            },
            new Item
            {
                Prefab = "ArmorBloodcallerChest_DO", Name = "NhxBloodcallerVestments", Key = "bloodcaller_vestments", Set = "bloodcaller",
                Requirements = new[]
                {
                    new RequirementConfig("NornThread", 5, 3),
                    new RequirementConfig("MooseHide", 6, 0),
                    new RequirementConfig("Gold", 8, 0),
                },
            },
            new Item
            {
                Prefab = "ArmorBloodcallerLegs_DO", Name = "NhxBloodcallerLegwraps", Key = "bloodcaller_legwraps", Set = "bloodcaller",
                Requirements = new[]
                {
                    new RequirementConfig("NornThread", 5, 3),
                    new RequirementConfig("MooseHide", 6, 0),
                    new RequirementConfig("Gold", 4, 0),
                },
            },
            new Item
            {
                Prefab = "ArmorBloodcallerCape_DO", Name = "NhxBloodcallerVeil", Key = "bloodcaller_veil", Set = "bloodcaller",
                Requirements = new[]
                {
                    new RequirementConfig("NornThread", 6, 3),
                    new RequirementConfig("MooseHide", 6, 0),
                    new RequirementConfig("Gold", 8, 0),
                },
            },
            // Blood Requiem: a spread of 12 blood pellets (Blood Magic), and its secondary attack's zone for 100 health
            new Item
            {
                Prefab = "StaffBloodcallerShotgun_DO", Name = "NhxBloodRequiem", Key = "bloodrequiem",
                Requirements = new[]
                {
                    new RequirementConfig("OrbThunderBlood", 1, 1),
                    new RequirementConfig("NornThread", 5, 2),
                    new RequirementConfig("Gold", 10, 0),
                },
            },
            // Sanguine Concord: a stream of healing pellets for 2 health each (Blood Magic), and its secondary attack's buff
            // on you and allies within 7 m. It has one level in Magic Supremacy, which lists upgrade costs all the same
            new Item
            {
                Prefab = "StaffBloodcallerHeal_DO", Name = "NhxSanguineConcord", Key = "sanguineconcord",
                Requirements = new[]
                {
                    new RequirementConfig("OrbThunderBlood", 1, 1),
                    new RequirementConfig("GiantBloodSack", 6, 2),
                    new RequirementConfig("Gold", 10, 0),
                },
            },
            // The Candle of Vital Light: a healing sigil where it lands (Elemental Magic), and its secondary attack's heal
            // on you and allies within 7 m
            new Item
            {
                Prefab = "StaffLightcallerHeal_DO", Name = "NhxCandleOfVitalLight", Key = "candleofvitallight",
                Requirements = new[]
                {
                    new RequirementConfig("TrophySeeker", 1, 0),
                    new RequirementConfig("Eitr", 16, 8),
                    new RequirementConfig("Bronze", 24, 0),
                },
            },
            // The Springbloom Parasol: a shield on you and allies within 7 m (Elemental Magic), and its secondary attack's
            // buff (carry weight, speed, jump, slower falls). Closed on the back (the user, 2026-11-28: "an umbrella that
            // is always open. Do you see a way of closing it when sheathing the weapon?"; Tools\fold_parasol.py). With
            // the Lightcaller set, the tank's weapon (ParasolChannel). A North weapon like the set (the user, 2026-11-29:
            // "The parasol will also become a North weapon, also craftable at the Galdr Table"), with the durability of
            // Northern Vengeance, the game's North staff: the Barka's Frozen Branch (the user's pick, over its trophy), Timberwood
            // (Frostwood) for its shaft, Bloodgold, Frostcore, and Liquid Frost for upgrades
            new Item
            {
                Prefab = "StaffWindcallerBuff_DO", Name = "NhxSpringbloomParasol", Key = "springbloomparasol",
                BackLook = "parasol_closed",
                StatsFrom = "StaffFrostOrbs",
                Requirements = new[]
                {
                    new RequirementConfig("BarkaBranch", 1, 0),
                    new RequirementConfig("Frostwood", 20, 0),
                    new RequirementConfig("Gold", 8, 4),
                    new RequirementConfig("FrostCore", 2, 0),
                    new RequirementConfig("FrozenFuel", 0, 2),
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
            GameObject pellet = Plugin.Assets317.LoadAsset<GameObject>(HealPellet);
            if (pellet)
            {
                pellet.AddComponent<FriendlyHeal>().m_statusEffect = HealPelletEffect;
            }
            else
            {
                Plugin.Log.LogWarning($"{HealPellet} isn't in the asset bundle: Sanguine Concord heals no one.");
            }
            GameObject sigil = Plugin.Assets317.LoadAsset<GameObject>(Sigil);
            if (sigil)
            {
                OneHitAoe once = sigil.AddComponent<OneHitAoe>();
                once.m_hitEffect = Plugin.Assets317.LoadAsset<GameObject>(SigilFlash);
                once.m_maxPerPlayer = MaxSigils;
            }
            else
            {
                Plugin.Log.LogWarning($"{Sigil} isn't in the asset bundle: the Candle of Vital Light has no sigil.");
            }
            GameObject aura = Plugin.Assets317.LoadAsset<GameObject>(LightcallerAura);
            if (aura)
            {
                aura.AddComponent<FriendlyAura>();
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
            // The parasol's channel with the Lightcaller set, instead of Magic Supremacy's shield
            if (item.Name == ParasolChannel.ItemPrefab)
            {
                ParasolChannel.Add(shared);
            }
            // The cape's cloth glowing less, and more with the parasol
            if (item.Name == "NhxLightcallerCape")
            {
                LightcallerCapeGlow.Add(prefab);
            }
            AudioRouting.Add(prefab);
            int stationLevel = StationLevel;
            if (item.StatsFrom != null && CopyStats(item, shared))
            {
                stationLevel = StationFor(shared.m_maxQuality);
                Plugin.Log.LogInfo($"{item.Name} as {item.StatsFrom}: armor {shared.m_armor} (+{shared.m_armorPerLevel} a level), durability {shared.m_maxDurability} (+{shared.m_durabilityPerLevel} a level), up to level {shared.m_maxQuality}; crafted at Galdr Table level {stationLevel} of {s_galdrTableTop}.");
                TankLog.Stats(item.Name, item.StatsFrom, shared, stationLevel);
            }
            foreach (RequirementConfig requirement in item.Requirements)
            {
                if (!PrefabManager.Cache.GetPrefab<ItemDrop>(requirement.Item))
                {
                    Plugin.Log.LogWarning($"{item.Name}'s recipe asks for {requirement.Item}, which the game doesn't have: it's left out.");
                }
            }

            ItemManager.Instance.AddItem(new CustomItem(prefab, false, new ItemConfig
            {
                CraftingStation = CraftingStations.GaldrTable,
                RepairStation = CraftingStations.GaldrTable,
                MinStationLevel = stationLevel,
                Requirements = item.Requirements,
            }));
        }

        // A North item's stats, from the game's own item as the game loads, so that they match it and follow its patches:
        // armor and durability (each with what a level adds) and the max level, so that they match at every level. Not
        // its weight, movement penalty or set bonus (the user, 2026-11-29: "The Lightcaller set will not carry the
        // Protector's weight and movement penalty"). Armor for armor pieces only
        private static bool CopyStats(Item item, ItemDrop.ItemData.SharedData shared)
        {
            ItemDrop source = PrefabManager.Cache.GetPrefab<ItemDrop>(item.StatsFrom);
            if (!source)
            {
                Plugin.Log.LogWarning($"The game has no {item.StatsFrom}: {item.Name} keeps Magic Supremacy's armor, durability and levels.");
                return false;
            }
            ItemDrop.ItemData.SharedData theirs = source.m_itemData.m_shared;
            ItemDrop.ItemData.ItemType type = shared.m_itemType;
            if (type == ItemDrop.ItemData.ItemType.Helmet || type == ItemDrop.ItemData.ItemType.Chest
                || type == ItemDrop.ItemData.ItemType.Legs || type == ItemDrop.ItemData.ItemType.Shoulder)
            {
                shared.m_armor = theirs.m_armor;
                shared.m_armorPerLevel = theirs.m_armorPerLevel;
            }
            shared.m_maxDurability = theirs.m_maxDurability;
            shared.m_durabilityPerLevel = theirs.m_durabilityPerLevel;
            shared.m_maxQuality = theirs.m_maxQuality;
            return true;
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
