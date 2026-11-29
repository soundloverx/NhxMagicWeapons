using System.Collections.Generic;
using Jotunn.Configs;
using NhxMagicWeapons.Weapons.SpringbloomParasol.Effects;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // The Springbloom Parasol, the item: Magic Supremacy 3.1.7's (Common\Ms317Items), a shield on you and allies within
    // 7 m (Elemental Magic) and its secondary attack's buff (carry weight, speed, jump, slower falls); with the Lightcaller
    // set, the tank's weapon (ParasolChannel). In the set's white and gold (ParasolLook), closed on the back (the user,
    // 2026-11-28: "an umbrella that is always open. Do you see a way of closing it when sheathing the weapon?";
    // Tools\fold_parasol.py). A North weapon like the set (the user, 2026-11-29: "The parasol will also become a North
    // weapon, also craftable at the Galdr Table"), its durability and levels in ParasolLevels (Northern Vengeance's, the
    // game's North staff, to start with)
    internal static class Parasol
    {
        private const string Prefab = "StaffWindcallerBuff_DO";
        // Its localization key's last part ($item_nhx_...)
        private const string Key = "springbloomparasol";
        // Its look on the back: the embedded model part file it comes from (AddBackLook)
        private const string BackLook = "parasol_closed";

        // Its recipe (Ms317Items.AddItem): the Barka's Frozen Branch (the user's pick, over its trophy), Timberwood
        // (Frostwood) for its shaft, Bloodgold, Frostcore, and Liquid Frost for upgrades
        private static readonly RequirementConfig[] Requirements =
        {
            new RequirementConfig("BarkaBranch", 1, 0),
            new RequirementConfig("Frostwood", 20, 0),
            new RequirementConfig("Gold", 8, 4),
            new RequirementConfig("FrostCore", 2, 0),
            new RequirementConfig("FrozenFuel", 0, 2),
            new RequirementConfig(Ms317Items.WeaponIdol, 1, 0, false),
        };

        // After Ms317Items.Add: the status effects its attacks ask for by name, then the item
        internal static void Add()
        {
            Ms317Items.AddNamedEffect("SE_WindcallerShield_DO", "windcaller_shield");   // its attack
            Ms317Items.AddNamedEffect("SE_WindcallerPetal_DO", "windcaller_petal");     // and its secondary attack
            ItemDrop.ItemData.SharedData shared = Ms317Items.AddItem(Prefab, ParasolChannel.ItemPrefab, Key, Requirements, (prefab, data) =>
            {
                // In the Lightcaller set's white and gold, before its look on the back is copied from it
                ParasolLook.Apply(prefab);
                AddBackLook(prefab, BackLook);
                // Its channel with the Lightcaller set, instead of Magic Supremacy's shield, then its durability and levels
                ParasolChannel.Add(data);
                ApplyStats(data);
            });
            if (shared != null)
            {
                TankLog.Stats(ParasolChannel.ItemPrefab, shared, Ms317Items.StationFor(shared.m_maxQuality));
            }
        }

        // After ParasolChannel has given it its attacks: its durability and max level (ParasolLevels)
        private static void ApplyStats(ItemDrop.ItemData.SharedData shared)
        {
            shared.m_maxDurability = ParasolLevels.Durability;
            shared.m_durabilityPerLevel = ParasolLevels.DurabilityPerLevel;
            shared.m_maxQuality = ParasolLevels.MaxLevel;
            // No stat lines in its tooltip but the tendrils' eitr, its durability, weight and level (the user,
            // 2026-11-29: "zero them and keep the eitr line"): the game shows each only above a threshold
            // (ItemDrop.ItemData.GetTooltip), and none of these does anything with the set on. The tendrils deal their own
            // damage and nudge (ParasolTendrils), and block is the channel (ParasolChannel). Without the set, its block
            // blocks nothing, as nothing else of it works
            shared.m_damages = new HitData.DamageTypes();
            shared.m_damagesPerLevel = new HitData.DamageTypes();
            shared.m_blockPower = 0f;
            shared.m_blockPowerPerLevel = 0f;
            shared.m_deflectionForce = 0f;
            shared.m_deflectionForcePerLevel = 0f;
            shared.m_timedBlockBonus = 0f;
            shared.m_perfectBlockAdrenaline = 0f;
            shared.m_attackForce = 0f;
            shared.m_backstabBonus = 0f;
            shared.m_projectileToolTip = false;
        }

        // A look of its own on the back: the game shows an item's child attach_back there, if it has one, instead of its
        // attach (VisEquipment.AttachItem). This one is a copy of its attach, its model's mesh (attach's only one) swapped
        // for the part "closed" of the embedded file `resource` (Weapons\Shared\ModelParts), which keeps its submeshes'
        // materials
        private static void AddBackLook(GameObject prefab, string resource)
        {
            Transform attach = prefab.transform.Find("attach");
            MeshFilter[] filters = attach ? attach.GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0];
            Dictionary<string, ModelParts.Part> parts = ModelParts.Load(resource, "Nhx" + prefab.name + "_");
            if (filters.Length != 1 || parts == null || !parts.TryGetValue("closed", out ModelParts.Part part))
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
