using System;
using HarmonyLib;
using Jotunn.Managers;
using NhxMagicWeapons.Weapons.SpringbloomParasol.Effects;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // The Springbloom Parasol's shield with the Lightcaller set, the mage tank the user designed (2026-11-28; the design
    // doc "Lightcaller tank: the Springbloom Parasol", https://claude.ai/artifact/WdM8FaMHHk7gmpaexTa49A). This is its
    // first step (the user, 2026-11-28: "yes, go ahead with step 1 and the spin"): the channel's frame. What it does to
    // the damage and healing its player takes, and the reflection, are ParasolShield's; its flash when hit, ParasolFlash's.
    // - Without all four Lightcaller pieces on, neither of the parasol's attacks starts and no eitr goes: a message says
    //   so instead (CheckSet).
    // - With them, holding block is a channel (on the main attack until 2026-11-29; BlockChannels): the Staff of Frost's
    //   looping attack, held forward for as long as the button is down, as the Wrath of Muspelheim's flamethrower is. The
    //   main attack is the tendrils (ParasolTendrils). The user picked its pose over holding a moment of
    //   the sword thrust (2026-11-28: "the parasol looks good in the staff pose"). It shoots nothing: every DrainInterval
    //   it takes its share of ChannelEitr instead (Drain), and ends when there's none left or the button is let go. At
    //   ChannelSpeed of your speed, turning freely.
    // - Magic Supremacy's vortex swirls around the player for as long as the channel lasts, and the parasol turns around
    //   its shaft (the user, 2026-11-28: "Can the parasol rotate around its shaft during the channel? I feel like that
    //   would be a cute touch"), half a turn a second, speeding up and slowing down over half a second. Every game shows
    //   both: the channelling player's game tells the others through its player's ZDO.
    // The secondary attack spends Stored Light on healing sigils (ParasolSigils), instead of the parasol's petal buff.
    [HarmonyPatch]
    internal class ParasolChannel : MonoBehaviour
    {
        // The item (Parasol), as a prefab and by its name
        internal const string ItemPrefab = "NhxSpringbloomParasol";
        internal const string ItemName = "$item_nhx_springbloomparasol";
        // The Lightcaller set's pieces, by name (Armor\Lightcaller\LightcallerArmor)
        private static readonly string[] SetPieces =
        {
            "$item_nhx_lightcaller_hood", "$item_nhx_lightcaller_vestments", "$item_nhx_lightcaller_legwraps", "$item_nhx_lightcaller_cape",
        };
        private const string NoLightMessage = "$msg_nhx_no_light";
        // The sigils' cast without a full segment of Stored Light
        private const string FaintLightMessage = "$msg_nhx_light_too_faint";

        // The channel: the Staff of Frost's attack (staff_rapidfire, looping while held), its eitr a second (before the
        // game's discount for skill, a third off at 100: Weapons\Shared\AttackEitr), taken in steps this far apart, and
        // how fast you move meanwhile, as a share of your speed
        private const string LoopSource = "StaffIceShards";
        private const float ChannelEitr = 10f;
        private const float DrainInterval = 0.1f;
        private const float ChannelSpeed = 0.5f;

        // Magic Supremacy's vortex, the Parasol's shield's own (SE_WindcallerShield_DO's start effect): a copy each game
        // makes on its own (CreateVortex). When the channel ends its particles stop coming and those there fade over their
        // lifetime, while its light dims over VortexDim
        private const string VortexSource = "vfx_windcaller_staff_shield_sphere_DO";
        private const string VortexName = "NhxParasolVortex";
        private const float VortexLinger = 2f;
        private const float VortexDim = 0.3f;

        // The spin: turns a second (negative: the other way round the model's z), and the seconds it takes to get there
        // from still and back. The user's picks (2026-11-28, tried in the game with a console command since removed:
        // "I went for nhx_parasolspin -0.5 0.5")
        private const float SpinTurns = -0.5f;
        private const float SpinUp = 0.5f;

        private static readonly int s_channelKey = "nhx_parasol_channel".GetStableHashCode();
        // The hits with an attacker taken while channelling, counted by the player's game, each a flash on every game
        // (ParasolShield, ParasolFlash)
        private static readonly int s_flashKey = "nhx_parasol_flash".GetStableHashCode();
        private static readonly int s_itemHash = ItemPrefab.GetStableHashCode();
        private static GameObject s_vortex;
        // The channel's attack, kept out of the item's slots: block starts it (StartChannel)
        private static Attack s_channel;

        // Stored Light (the design's step 4, the user, 2026-11-28: "go ahead with step 4"): at most this much, filled by the
        // hits taken while channelling (ParasolShield), LightPerEitr for each 1% of max health a hit would have taken: a
        // hit worth 20% of health gives 20 light, whatever the max eitr or the eitr the parasol's level makes it cost (as
        // when it cost 20% of max eitr). Its own player's only, on
        // their game: never decaying, kept through changes of gear, never saved. A player's object is a new one after
        // death and in each game, so it starts at 0 then. Shown by StoredLightBar
        internal const float MaxLight = 100f;
        private const float LightPerEitr = 1f;
        private float m_light;

        // Every player's, on every game
        private Player m_player;
        private ZNetView m_nview;
        private GameObject m_vortex;
        private ParasolFlash m_flash;
        private int m_seenFlashes = -1;
        private float m_spinSpeed;
        private float m_spinAngle;
        // The parasol in hand being spun (VisEquipment's copy of its attach), its model and how it sits unspun
        private GameObject m_spinItem;
        private Transform m_spinModel;
        private Quaternion m_spinBase;

        // On the parasol's item, as Parasol.Add makes it
        internal static void Add(ItemDrop.ItemData.SharedData shared)
        {
            GameObject frost = PrefabManager.Cache.GetPrefab<GameObject>(LoopSource);
            Attack loop = frost && frost.GetComponent<ItemDrop>() ? frost.GetComponent<ItemDrop>().m_itemData.m_shared.m_attack : null;
            if (loop == null)
            {
                Plugin.Log.LogError($"The game has no {LoopSource}: the Springbloom Parasol keeps Magic Supremacy's shield.");
                return;
            }
            Attack channel = loop.Clone();
            channel.m_loopingAttack = true;
            channel.m_attackProjectile = null;
            channel.m_perBurstResourceUsage = true;
            channel.m_burstInterval = DrainInterval;
            channel.m_projectileBursts = int.MaxValue;
            channel.m_attackEitr = ChannelEitr * DrainInterval;
            channel.m_attackStamina = 0f;
            channel.m_attackHealth = 0f;
            channel.m_attackHealthPercentage = 0f;
            channel.m_attackUseAdrenaline = 0f;
            channel.m_raiseSkillAmount = 0f;
            channel.m_speedFactor = ChannelSpeed;
            channel.m_speedFactorRotation = 1f;
            // The Staff of Frost's sounds and sparks
            channel.m_startEffect = new EffectList();
            channel.m_triggerEffect = new EffectList();
            channel.m_burstEffect = new EffectList();
            channel.m_trailStartEffect = new EffectList();
            channel.m_hitEffect = new EffectList();
            channel.m_hitTerrainEffect = new EffectList();
            Attack shield = shared.m_attack;
            s_channel = channel;
            // The main attack: the tendrils (without them, the channel's there and the button does nothing)
            shared.m_attack = ParasolTendrils.Create() ?? channel;
            // Magic Supremacy's shield's status effect goes with its shield, as the staves' do: none of our attacks hits
            // with it, and the game's tooltip showed it ("Leaf Shelter"), now the parasol's own (Parasol.ShowAbilities)
            shared.m_attackStatusEffect = null;
            // The secondary attack: the sigils, cast as the shield was
            ParasolSigils.Add(shared, shield);
            // What reflected hits burn with
            ParasolBurn.Add();
            // The game would charge the sigils' cast the channel's eitr (Weapons\Shared\AttackEitr): its own, none
            Weapons.AttackEitr.Add(shared);
            s_vortex = CreateVortex();
        }

        // Without its ZNetView: each game makes and removes its own, on its own players
        private static GameObject CreateVortex()
        {
            GameObject source = Plugin.Assets317.LoadAsset<GameObject>(VortexSource);
            if (!source)
            {
                Plugin.Log.LogWarning($"{VortexSource} isn't in the asset bundle: the Springbloom Parasol's channel has no vortex.");
                return null;
            }
            GameObject vortex = PrefabManager.Instance.CreateClonedPrefab(VortexName, source);
            Object.DestroyImmediate(vortex.GetComponent<ZSyncTransform>());
            Object.DestroyImmediate(vortex.GetComponent<ZNetView>());
            return vortex;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.Awake))]
        private static void AddToPlayer(Player __instance)
        {
            __instance.gameObject.AddComponent<ParasolChannel>();
        }

        // The local player's attacks with the parasol: none without the set, and no sigils without a full segment of light
        [HarmonyPrefix, HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
        private static bool CheckSet(Humanoid __instance, bool secondaryAttack, ref bool __result)
        {
            if (!(__instance is Player player) || player != Player.m_localPlayer)
            {
                return true;
            }
            ItemDrop.ItemData weapon = player.GetCurrentWeapon();
            if (weapon == null || weapon.m_shared.m_name != ItemName)
            {
                return true;
            }
            string refusal = !HasSet(player) ? NoLightMessage
                : secondaryAttack && !player.InAttack() && Light(player) < ParasolSigils.SegmentLight ? FaintLightMessage
                : null;
            if (refusal == null)
            {
                return true;
            }
            player.Message(MessageHud.MessageType.Center, refusal);
            __result = false;
            return false;
        }

        // Block, held, is the channel (the design's step 9; the user, 2026-11-29: "Let's start with replacing the block with
        // the channel"), so the main attack is free for the tendrils. With the set and the parasol in hand, the local
        // player's controls are changed before the game reads them. The game never sees the main attack's button: it goes
        // to the tendrils' charge (ParasolTendrils.Controls), which asks for the main attack as it's released. Held block
        // asks for the main attack's hold instead, and StartChannel puts the channel in that slot while the game starts
        // it; the game ends a looping attack when its button's hold goes, so the channel's hold is block's. The game's
        // block and parry never start, and block gives way to a charge (its light back). Block + jump, the game's dodge
        // (block + dodge on a gamepad's other layout), still dodges: block goes through that frame and the hold doesn't,
        // so the game ends the channel and its queued dodge comes as the channel is over, as after letting go. Then block
        // does nothing more until it's let go, or the channel would start again before the dodge
        private static bool s_dodged;
        private static bool s_wantChannel;

        internal static bool TankMode(Player player)
        {
            ItemDrop.ItemData weapon = player ? player.GetCurrentWeapon() : null;
            return weapon != null && weapon.m_shared.m_name == ItemName && HasSet(player);
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Player), nameof(Player.SetControls))]
        private static void BlockChannels(Player __instance, ref bool attack, ref bool attackHold, ref bool block, ref bool blockHold, bool jump, bool dodge)
        {
            if (__instance != Player.m_localPlayer)
            {
                return;
            }
            s_wantChannel = false;
            if (!TankMode(__instance))
            {
                s_dodged = false;
                ParasolTendrils.Cancel(__instance);
                return;
            }
            bool press = attack;
            bool hold = attackHold;
            attack = false;
            attackHold = false;
            if (!blockHold)
            {
                s_dodged = false;
                block = false;
                attack = ParasolTendrils.Controls(__instance, press, hold);
                return;
            }
            ParasolTendrils.Cancel(__instance);
            if (!s_dodged)
            {
                // As SetControls tells a dodge from a jump
                bool classic = (int)ZInput.InputLayout == 0 || !ZInput.IsGamepadActive();
                if (classic ? jump : dodge && ZInput.IsNonClassicFunctionality())
                {
                    s_dodged = true;
                    if (Channelling(__instance))
                    {
                        TankLog.ChannelEnds("dodge");
                    }
                    return;
                }
                attackHold = true;
                s_wantChannel = true;
            }
            block = false;
            blockHold = false;
        }

        // The channel, asked for by block: for as long as the game starts the main attack, its slot holds the channel. The
        // item's shared data is every parasol's, so the tendrils go back as soon as that's over
        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.StartAttack))]
        private static class StartChannel
        {
            private static ItemDrop.ItemData.SharedData s_swapped;
            private static Attack s_swappedOut;

            private static void Prefix(Humanoid __instance, bool secondaryAttack)
            {
                if (!s_wantChannel || secondaryAttack || s_channel == null || __instance != Player.m_localPlayer)
                {
                    return;
                }
                ItemDrop.ItemData weapon = __instance.GetCurrentWeapon();
                if (weapon == null || weapon.m_shared.m_name != ItemName || weapon.m_shared.m_attack == s_channel)
                {
                    return;
                }
                s_swapped = weapon.m_shared;
                s_swappedOut = s_swapped.m_attack;
                s_swapped.m_attack = s_channel;
            }

            private static void Finalizer()
            {
                if (s_swapped != null)
                {
                    s_swapped.m_attack = s_swappedOut;
                    s_swapped = null;
                    s_swappedOut = null;
                }
            }
        }

        // Stored Light taken by the tendrils' charge, and given back when it isn't cast
        internal static bool TakeLight(Player player, float light)
        {
            ParasolChannel channel = player ? player.GetComponent<ParasolChannel>() : null;
            if (!channel || channel.m_light + 0.0001f < light)
            {
                return false;
            }
            channel.m_light = Mathf.Max(0f, channel.m_light - light);
            return true;
        }

        internal static void GiveLight(Player player, float light)
        {
            ParasolChannel channel = player ? player.GetComponent<ParasolChannel>() : null;
            if (channel && light > 0f)
            {
                channel.m_light = Mathf.Min(MaxLight, channel.m_light + light);
            }
        }

        internal static float Light(Player player)
        {
            ParasolChannel channel = player.GetComponent<ParasolChannel>();
            return channel ? channel.m_light : 0f;
        }

        // On the player's own game, as the sigils go off: every full segment of light, how many
        internal static int SpendSegments(Player player, float segment)
        {
            ParasolChannel channel = player.GetComponent<ParasolChannel>();
            if (!channel || segment <= 0f)
            {
                return 0;
            }
            int segments = Mathf.FloorToInt(channel.m_light / segment + 0.0001f);
            channel.m_light = Mathf.Max(0f, channel.m_light - segments * segment);
            return segments;
        }

        // On any game, for any player: whether they channel, as their game tells the others
        internal static bool IsChannelling(Player player)
        {
            ZNetView nview = player ? player.m_nview : null;
            return nview && nview.IsValid() && nview.GetZDO().GetBool(s_channelKey);
        }

        internal static bool HasSet(Humanoid humanoid)
        {
            return IsPiece(humanoid.m_helmetItem) && IsPiece(humanoid.m_chestItem) && IsPiece(humanoid.m_legItem) && IsPiece(humanoid.m_shoulderItem);
        }

        private static bool IsPiece(ItemDrop.ItemData item)
        {
            return item != null && Array.IndexOf(SetPieces, item.m_shared.m_name) >= 0;
        }

        // The channel's bursts, which would shoot: they only take their eitr, as the game does for its own (Attack's
        // per-burst resource use), and end the channel when there isn't enough
        [HarmonyPrefix, HarmonyPatch(typeof(Attack), nameof(Attack.FireProjectileBurst))]
        private static bool Drain(Attack __instance)
        {
            if (!IsChannel(__instance))
            {
                return true;
            }
            float eitr = __instance.GetAttackEitr();
            if (eitr > 0f)
            {
                if (!__instance.m_character.HaveEitr(eitr))
                {
                    TankLog.ChannelEnds("out_of_eitr");
                    __instance.Stop();
                    return false;
                }
                __instance.m_character.UseEitr(eitr);
            }
            return false;
        }

        private static bool IsChannel(Attack attack)
        {
            return attack != null && attack.m_loopingAttack && attack.m_weapon != null && attack.m_weapon.m_shared.m_name == ItemName;
        }

        // On its own game: whether the player channels now (and ParasolShield's rules apply)
        internal static bool Channelling(Player player)
        {
            Attack attack = player.m_currentAttack;
            return attack != null && !attack.IsDone() && !player.m_currentAttackIsSecondary && IsChannel(attack);
        }

        // On the player's own game: a hit with an attacker while channelling, which every game shows
        internal static void Flash(Player player)
        {
            ZDO zdo = player.m_nview && player.m_nview.IsValid() ? player.m_nview.GetZDO() : null;
            zdo?.Set(s_flashKey, zdo.GetInt(s_flashKey) + 1);
        }

        // On the player's own game: a hit taken while channelling, as the eitr it would cost at 1 for each 1% of max
        // health (ParasolShield)
        internal static void AddLight(Player player, float eitr)
        {
            ParasolChannel channel = player.GetComponent<ParasolChannel>();
            if (channel && eitr > 0f)
            {
                channel.m_light = Mathf.Min(MaxLight, channel.m_light + eitr * LightPerEitr);
            }
        }

        // Whether the HUD shows the player's Stored Light: with the full Lightcaller set on and the parasol in hand
        internal static bool ShowsLight(Player player, out float light)
        {
            ParasolChannel channel = player ? player.GetComponent<ParasolChannel>() : null;
            light = channel ? channel.m_light : 0f;
            ItemDrop.ItemData weapon = channel ? player.GetCurrentWeapon() : null;
            return weapon != null && weapon.m_shared.m_name == ItemName && HasSet(player);
        }

        private void Awake()
        {
            m_player = GetComponent<Player>();
            m_nview = GetComponent<ZNetView>();
            m_flash = new ParasolFlash(m_player);
        }

        private void OnDestroy()
        {
            m_flash.Free();
        }

        private void Update()
        {
            if (!m_nview || !m_nview.IsValid())
            {
                return;
            }
            ZDO zdo = m_nview.GetZDO();
            bool channelling;
            if (m_nview.IsOwner())
            {
                channelling = Channelling(m_player);
                if (zdo.GetBool(s_channelKey) != channelling)
                {
                    zdo.Set(s_channelKey, channelling);
                }
                if (m_player == Player.m_localPlayer)
                {
                    ParasolShield.FlushReflections(m_player);
                    ParasolTendrils.UpdateLocal(m_player, Time.deltaTime);
                }
            }
            else
            {
                channelling = zdo.GetBool(s_channelKey);
            }
            if (ZNet.instance && ZNet.instance.IsDedicated())
            {
                return;
            }
            UpdateVortex(channelling);
            UpdateSpin(channelling, Time.deltaTime);
            UpdateFlash(zdo.GetInt(s_flashKey), Time.deltaTime);
        }

        // A flash for each hit counted since the last frame (those before this game saw the player don't count)
        private void UpdateFlash(int flashes, float dt)
        {
            if (m_seenFlashes < 0)
            {
                m_seenFlashes = flashes;
            }
            else if (flashes != m_seenFlashes)
            {
                m_seenFlashes = flashes;
                m_flash.Start();
            }
            m_flash.Update(dt);
        }

        private void UpdateVortex(bool channelling)
        {
            if (channelling && !m_vortex && s_vortex)
            {
                // Where the effect puts it: about the middle of the body
                m_vortex = Instantiate(s_vortex, transform, false);
                m_vortex.SetActive(true);
            }
            else if (!channelling && m_vortex)
            {
                m_vortex.AddComponent<VortexFade>().m_dim = VortexDim;
                Destroy(m_vortex, VortexLinger);
                m_vortex = null;
            }
        }

        private void UpdateSpin(bool channelling, float dt)
        {
            VisEquipment equipment = m_player.m_visEquipment;
            GameObject item = equipment && equipment.m_currentRightItemHash == s_itemHash ? equipment.m_rightItemInstance : null;
            if (item != m_spinItem)
            {
                m_spinItem = item;
                MeshFilter model = item ? item.GetComponentInChildren<MeshFilter>(true) : null;
                m_spinModel = model ? model.transform : null;
                if (m_spinModel)
                {
                    m_spinBase = m_spinModel.localRotation;
                }
                m_spinAngle = 0f;
                m_spinSpeed = 0f;
            }
            float top = SpinTurns * 360f;
            m_spinSpeed = Mathf.MoveTowards(m_spinSpeed, channelling ? top : 0f, Mathf.Abs(top) / SpinUp * dt);
            if (m_spinModel && m_spinSpeed != 0f)
            {
                // Its shaft runs along the model's z, through its origin (Tools\fold_parasol.py)
                m_spinAngle = Mathf.Repeat(m_spinAngle + m_spinSpeed * dt, 360f);
                m_spinModel.localRotation = m_spinBase * Quaternion.AngleAxis(m_spinAngle, Vector3.forward);
            }
        }

        // The vortex once the channel ends: no more particles, and its light dimmed to nothing over m_dim seconds (its
        // LightFlicker would hold it up)
        private class VortexFade : MonoBehaviour
        {
            public float m_dim;
            private Light[] m_lights;
            private float[] m_intensity;
            private float m_age;

            private void Start()
            {
                foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>())
                {
                    particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                }
                foreach (LightFlicker flicker in GetComponentsInChildren<LightFlicker>())
                {
                    flicker.enabled = false;
                }
                m_lights = GetComponentsInChildren<Light>();
                m_intensity = new float[m_lights.Length];
                for (int i = 0; i < m_lights.Length; i++)
                {
                    m_intensity[i] = m_lights[i].intensity;
                }
            }

            private void Update()
            {
                m_age += Time.deltaTime;
                float left = 1f - Mathf.Clamp01(m_age / Mathf.Max(m_dim, 0.01f));
                for (int i = 0; i < m_lights.Length; i++)
                {
                    if (m_lights[i])
                    {
                        m_lights[i].intensity = m_intensity[i] * left;
                    }
                }
            }
        }
    }
}
