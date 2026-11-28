using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace NhxMagicWeapons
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
    //   (after armor and resistances, and the world's damage modifier) as the same share of max eitr. A hit worth 20% of
    //   health costs 20% of eitr. If that's all the eitr left or more, the hit still gets the cut and takes what's left,
    //   and the channel ends. The fire, poison and spirit in a hit don't count: the game deals them over time, as burning
    //   and poison, whose ticks have no attacker (SE_Burning, SE_Poison) and cost nothing, cut while channelling.
    // - Such a hit also sends Reflected of itself back to its attacker: of the whole hit as it arrived (RPC_Damage, before
    //   the game's difficulty scaling, the player's armor and resistances, and the cut), fire, poison and spirit included.
    //   As untyped damage, which no resistance or immunity changes and which doesn't stagger, from the player: it counts
    //   as theirs, so the attacker turns on them. Marked (ReflectedMark), so a reflected hit is never reflected again.
    //   Sent the frame after (FlushReflections), not from inside the game's handling of the hit. And the player flashes
    //   red (ParasolChannel.Flash), on every game. With no other player near, it also burns its attacker (ParasolBurn).
    // - No healing of any kind: regen, food, meads, the set's aura, other players' heals. Every heal reaches the player
    //   through Character.RPC_Heal on their game; while channelling it heals nothing, so a heal over time's ticks then go
    //   to waste, and those after the channel heal again.
    // The eitr spent here fills Stored Light (ParasolChannel.AddLight; the design's step 4).
    [HarmonyPatch]
    internal static class ParasolShield
    {
        // The share of the damage the channelling player takes
        private const float DamageTaken = 0.1f;
        // The share of the whole hit sent back
        private const float Reflected = 0.5f;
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
                if (!hit.m_skillRaiseAmount.Equals(ReflectedMark))
                {
                    s_reflections.Add(new Reflection
                    {
                        m_attacker = attacker,
                        m_damage = (hit == s_incoming ? s_incomingWhole : hit.GetTotalDamage()) * Reflected,
                    });
                }
                ParasolChannel.Flash(player);
                // The game applies the world's damage modifier (Game.m_localDamgeTakenRate) inside ApplyDamage
                ParasolChannel.AddLight(player, Pay(player, hit.GetTotalDamage() * Game.m_localDamgeTakenRate));
            }
            hit.ApplyModifier(DamageTaken);
        }

        // The hit's eitr, or the last of it, which ends the channel: what it took
        private static float Pay(Player player, float wouldTake)
        {
            float maxHealth = player.GetMaxHealth();
            if (wouldTake <= 0f || maxHealth <= 0f)
            {
                return 0f;
            }
            float cost = wouldTake / maxHealth * player.GetMaxEitr();
            float eitr = player.GetEitr();
            if (cost < eitr)
            {
                player.UseEitr(cost);
                return cost;
            }
            player.UseEitr(eitr);
            player.m_currentAttack.Stop();
            return eitr;
        }

        // Every frame on the local player's game (ParasolChannel): the reflections of the hits taken since
        internal static void FlushReflections(Player player)
        {
            if (s_reflections.Count == 0)
            {
                return;
            }
            // Alone, each also burns its attacker (ParasolBurn)
            bool alone = ParasolBurn.Alone(player);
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
                if (alone)
                {
                    back.m_statusEffectHash = ParasolBurn.Hash;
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
