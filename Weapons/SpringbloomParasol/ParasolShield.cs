using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // What the Springbloom Parasol's channel (ParasolChannel) does to the damage and healing its player takes: the Lightcaller
    // tank design's second step (the user, 2026-11-28: "go ahead with step 2"; the design doc's "The channel (main
    // attack)" and its diagram "a hit while you channel"), and its third, reflection (the user, 2026-11-28: "go ahead
    // with step 3"; the doc's "Reflection"). On the channelling player's game, which applies what they take.
    // - Everything they take is cut by 90%: hits, burning, poison, lava, falls, drowning, cold. The game turns every kind
    //   of damage into one ApplyDamage on the player, after their armor and resistances (Character.RPC_Damage), and works
    //   out the stagger from what's left of it there: a tenth of each hit hardly staggers. Pushback isn't damage, and
    //   stays. A hit that staggers whatever its damage (m_staggerMultiplier >= 100) still does, and ends the channel.
    // - A hit with an attacker (someone other than the player) costs eitr: the share of max health it would have taken
    //   (after armor and resistances, and the world's damage modifier) as points of eitr (the user, 2026-11-29: "the
    //   percentage of health becomes raw eitr number"), times the parasol's eitr per 1% (ParasolLevels: 1.5 at level 1,
    //   1 from level 10). At 1, a hit worth 20% of health costs 20 eitr, whatever the max eitr, so more eitr takes more
    //   hits. If that's all the eitr left or more, the hit still gets the cut and takes what's left, and the channel
    //   ends. The fire, poison and spirit in a hit don't count: the game deals them over time, as burning and poison,
    //   whose ticks have no attacker (SE_Burning, SE_Poison) and cost nothing, cut while channelling.
    // - Such a hit also sends a share of itself back to its attacker (ParasolLevels: 25% at level 1, 50% from level 10): of
    //   the whole hit as it arrived (RPC_Damage, before the game's difficulty scaling, the player's armor and resistances,
    //   and the cut), fire, poison and spirit included. As untyped damage, which no resistance or immunity changes and
    //   which doesn't stagger, from the player: it counts as theirs, so the attacker turns on them. Marked
    //   (ReflectedMark), so a reflected hit is never reflected again. Sent the frame after (FlushReflections), not from
    //   inside the game's handling of the hit. And the player flashes red (ParasolChannel.Flash), on every game. It also
    //   burns its attacker (ParasolBurn), up to the parasol's stack cap (ParasolLevels; none at level 1, so no burn).
    // - No healing of any kind: regen, food, meads, the set's aura, other players' heals. Every heal reaches the player
    //   through Character.RPC_Heal on their game; while channelling it heals nothing, so a heal over time's ticks then go
    //   to waste, and those after the channel heal again.
    // - Armor wears by what reaches the player's health (the design's step 8, agreed with the user 2026-11-29: "the armor
    //   pieces now have decent durability, but the gameplay focuses on actually getting hit, which means they will break
    //   extremely fast"). The game wears one random piece by each hit's damage after armor (Player.DamageArmorDurability,
    //   in RPC_Damage before ApplyDamage), so before the cut: while channelling, ten times what the player's health takes.
    //   Then only ArmorWear of it, a value of its own to tune apart from the cut. Outside the channel, the game's own wear.
    // Each hit fills Stored Light by its share of max health, as the eitr it would cost at 1 eitr per 1%, whatever the
    // parasol's level costs (ParasolChannel.AddLight; the design's step 4). What happens here goes to the tank log too
    // (TankLog).
    [HarmonyPatch]
    internal static class ParasolShield
    {
        // The share of the damage the channelling player takes
        private const float DamageTaken = 0.1f;
        // The share of the game's armor wear a hit does while channelling
        private const float ArmorWear = 0.1f;
        // A reflected hit's mark: its skill raise, which nothing else sets to this (sent with the hit, HitData.Serialize;
        // a hit for no skill raises none)
        internal const float ReflectedMark = -7.25f;

        // The hit being taken by the channelling player (RPC_Damage), and its whole damage as it arrived
        private static HitData s_incoming;
        private static float s_incomingWhole;

        private struct Reflection
        {
            internal Character m_attacker;
            internal float m_damage;
            // The parasol's burn stack cap as it was hit (ParasolLevels.BurnCap): 0, no burn
            internal int m_burnCap;
        }

        // Reflections waiting for the frame after
        private static readonly List<Reflection> s_reflections = new List<Reflection>();

        [HarmonyPatch(typeof(Character), nameof(Character.RPC_Damage))]
        private static class Incoming
        {
            private static void Prefix(Character __instance, HitData hit)
            {
                if (__instance is Player player && player == Player.m_localPlayer && hit != null && ParasolChannel.Channelling(player))
                {
                    s_incoming = hit;
                    s_incomingWhole = hit.GetTotalDamage();
                }
            }

            private static void Finalizer()
            {
                s_incoming = null;
            }
        }

        // Before the game takes it from their health: the damage as the player would have taken it
        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        private static void Cut(Character __instance, HitData hit)
        {
            if (!(__instance is Player player) || player != Player.m_localPlayer || hit == null || !ParasolChannel.Channelling(player)
                || player.IsDead() || player.IsTeleporting() || player.InCutscene() || player.IsDebugFlying())
            {
                return;
            }
            Character attacker = hit.GetAttacker();
            if (attacker && attacker != player)
            {
                int level = ParasolLevels.Level(player);
                if (!hit.m_skillRaiseAmount.Equals(ReflectedMark))
                {
                    float back = (hit == s_incoming ? s_incomingWhole : hit.GetTotalDamage()) * ParasolLevels.Reflected(level);
                    s_reflections.Add(new Reflection { m_attacker = attacker, m_damage = back, m_burnCap = ParasolLevels.BurnCap(level) });
                    TankLog.Reflected(back);
                }
                ParasolChannel.Flash(player);
                // The game applies the world's damage modifier (Game.m_localDamgeTakenRate) inside ApplyDamage. The light
                // goes by the hit's share of health, whatever the level makes it cost
                float eitrPerPercent = ParasolLevels.EitrPerPercent(level);
                ParasolChannel.AddLight(player, Pay(player, hit.GetTotalDamage() * Game.m_localDamgeTakenRate, eitrPerPercent) / eitrPerPercent);
            }
            hit.ApplyModifier(DamageTaken);
        }

        // The hit's eitr, or the last of it, which ends the channel: what it took
        private static float Pay(Player player, float wouldTake, float eitrPerPercent)
        {
            float maxHealth = player.GetMaxHealth();
            if (wouldTake <= 0f || maxHealth <= 0f)
            {
                return 0f;
            }
            float cost = wouldTake / maxHealth * 100f * eitrPerPercent;
            float eitr = player.GetEitr();
            if (cost < eitr)
            {
                player.UseEitr(cost);
                return cost;
            }
            player.UseEitr(eitr);
            TankLog.ChannelEnds("out_of_eitr_on_hit");
            player.m_currentAttack.Stop();
            return eitr;
        }

        // The local player's armor pieces, in the order the game wears them from (helmet, chest, legs, cape: TankLog's too)
        internal static ItemDrop.ItemData ArmorPiece(Humanoid humanoid, int piece)
        {
            switch (piece)
            {
                case 0: return humanoid.m_helmetItem;
                case 1: return humanoid.m_chestItem;
                case 2: return humanoid.m_legItem;
                case 3: return humanoid.m_shoulderItem;
                default: return null;
            }
        }

        // Each piece's durability as the game starts to wear one (on the local player's game, which wears their armor)
        private static readonly float[] s_durability = new float[4];

        [HarmonyPatch(typeof(Player), nameof(Player.DamageArmorDurability))]
        private static class Wear
        {
            private static void Prefix(Player __instance, out bool __state)
            {
                __state = __instance == Player.m_localPlayer;
                for (int i = 0; __state && i < s_durability.Length; i++)
                {
                    ItemDrop.ItemData piece = ArmorPiece(__instance, i);
                    s_durability[i] = piece != null ? piece.m_durability : float.NaN;
                }
            }

            private static void Postfix(Player __instance, bool __state)
            {
                if (!__state)
                {
                    return;
                }
                bool channelling = ParasolChannel.Channelling(__instance);
                for (int i = 0; i < s_durability.Length; i++)
                {
                    ItemDrop.ItemData piece = ArmorPiece(__instance, i);
                    float worn = piece != null ? s_durability[i] - piece.m_durability : 0f;
                    if (!(worn > 0f))
                    {
                        continue;
                    }
                    if (channelling)
                    {
                        worn *= ArmorWear;
                        piece.m_durability = s_durability[i] - worn;
                    }
                    TankLog.Wear(i, worn);
                }
            }
        }

        // Every frame on the local player's game (ParasolChannel): the reflections of the hits taken since
        internal static void FlushReflections(Player player)
        {
            if (s_reflections.Count == 0)
            {
                return;
            }
            foreach (Reflection reflection in s_reflections)
            {
                Character attacker = reflection.m_attacker;
                if (!attacker || attacker.IsDead() || reflection.m_damage <= 0f)
                {
                    continue;
                }
                Vector3 dir = attacker.transform.position - player.transform.position;
                dir.y = 0f;
                HitData back = new HitData();
                back.m_damage.m_damage = reflection.m_damage;
                back.m_point = attacker.GetCenterPoint();
                back.m_dir = dir.sqrMagnitude > 0.001f ? dir.normalized : player.transform.forward;
                back.m_hitType = HitData.HitType.PlayerHit;
                back.m_blockable = false;
                back.m_dodgeable = false;
                back.m_skillRaiseAmount = ReflectedMark;
                // Each also burns its attacker (ParasolBurn), up to the parasol's cap, which goes as the hit's item level
                // to the game running the attacker (Character.RPC_Damage gives it to the burn: SE_NhxSearingLight.SetLevel)
                if (reflection.m_burnCap > 0)
                {
                    back.m_statusEffectHash = ParasolBurn.Hash;
                    back.m_itemLevel = (short)reflection.m_burnCap;
                }
                back.SetAttacker(player);
                attacker.Damage(back);
            }
            s_reflections.Clear();
        }

        // On the player's own game, which every heal goes through (Character.Heal)
        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.RPC_Heal))]
        private static bool NoHeal(Character __instance)
        {
            return !(__instance is Player player) || player != Player.m_localPlayer || !ParasolChannel.Channelling(player);
        }
    }
}
