using System.Collections.Generic;
using HarmonyLib;
using NhxMagicWeapons.Weapons.SpringbloomParasol.Effects;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // Petal Step: with the whole Lightcaller set on and the parasol in hand, a dodge is a step through petals instead of
    // the roll, as the Stormcaller's Lightning Step and the Firecaller's comet are with their staves (the user,
    // 2026-11-30: "Is it possible to add a custom animation to replace the roll for the Lightcaller armor just like we did
    // with Firecaller and Stormcaller?"; then, of the ideas offered: "it's instant, the teleport leaving behind a cloud of
    // petals which dissipate outwards", the petals streaming to where the player lands, and the taunt there).
    // - The player is Distance farther along the dodge's direction at once (as the other two since the same day), the way
    //   found as Lightning Step finds it (LightningStep.Walk: along the ground, never through anything solid, never into
    //   deep water, with room to stand), facing it.
    // - It costs the roll's own stamina, as the game works it out (Player.GetDodgeStaminaUse: with the gear's, status
    //   effects' and Dodge skill's changes; the user: "as much as a roll does"), not eitr, which the channel lives on.
    // - Where they land, every enemy within TauntRadius and in sight goes for them for the tendrils' taunt time, without
    //   damage, burn, slow or nudge (ParasolTendrils.Taunt).
    // - Every game shows it (Effects\PetalStepLook): the player turns to petals in the shape of their body, which stream to
    //   where they went while some stay behind and spread out; they appear among them, with a glow, as those spread out
    //   and fade. The player's game puts where they went in its player's ZDO.
    // Without the stamina, or without room for a meter, it's the usual roll (the game's, which without the stamina flashes
    // the stamina bar). From the channel, block + jump ends it and steps (ParasolChannel.BlockChannels lets the dodge
    // through, and the game starts it once the channel is over)
    [HarmonyPatch]
    internal static class PetalStep
    {
        private const float Distance = 8f;
        private const float TauntRadius = 3f;

        // Marks the taunts' hits (m_skillRaiseAmount, as ParasolTendrils.Mark), so the tank log doesn't count them as tendrils
        internal const float Mark = -7.75f;

        // In the player's ZDO: a count of steps, and the last one's start, end, and which way the player faced before it
        internal static readonly int StepKey = "nhx_petal_step".GetStableHashCode();
        internal static readonly int FromKey = "nhx_petal_step_from".GetStableHashCode();
        internal static readonly int ToKey = "nhx_petal_step_to".GetStableHashCode();
        internal static readonly int YawKey = "nhx_petal_step_yaw".GetStableHashCode();

        private static readonly List<Character> s_nearby = new List<Character>();
        private static readonly List<Character> s_taunted = new List<Character>();

        // Where the game rolls (Player.UpdateDodge, on the player's own game), as Lightning Step: the step goes first, and
        // the roll isn't done
        [HarmonyPatch(typeof(Player), "UpdateDodge")]
        private static class Dodge
        {
            private static void Prefix(Player __instance, float dt, ref float ___m_queuedDodgeTimer, Vector3 ___m_queuedDodgeDir)
            {
                if (___m_queuedDodgeTimer - dt <= 0f || !Ready(__instance, out float stamina))
                {
                    return;
                }
                if (Step(__instance, ___m_queuedDodgeDir, stamina))
                {
                    ___m_queuedDodgeTimer = 0f;
                }
            }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.Awake))]
        private static void AddToPlayer(Player __instance)
        {
            __instance.gameObject.AddComponent<PetalStepLook>();
        }

        // As the game's roll asks, and the set, the parasol in hand, and the roll's stamina
        private static bool Ready(Player player, out float stamina)
        {
            stamina = 0f;
            if (player != Player.m_localPlayer || !player.IsOnGround() || player.IsDead() || player.InAttack() || player.IsEncumbered()
                || player.InDodge() || player.IsStaggering() || !ParasolChannel.TankMode(player))
            {
                return false;
            }
            stamina = player.GetDodgeStaminaUse();
            return player.HaveStamina(stamina);
        }

        private static bool Step(Player player, Vector3 dir, float stamina)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f)
            {
                dir = player.transform.forward;
                dir.y = 0f;
            }
            dir.Normalize();
            Vector3 start = player.transform.position;
            if (!StaffOfStorms.LightningStep.Walk(player, start, dir, Distance, out Vector3 end))
            {
                return false;
            }

            float yaw = player.transform.eulerAngles.y;
            // Their middle, from their feet (its collider's, as it stands before the move: Unity moves colliders with the
            // body only at the next physics step)
            Vector3 middle = player.GetCenterPoint() - start;
            player.UseStamina(stamina);
            Quaternion rotation = Quaternion.LookRotation(dir);
            player.transform.SetPositionAndRotation(end, rotation);
            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body)
            {
                body.position = end;
                body.rotation = rotation;
            }

            Publish(player, start, end, yaw);
            Taunt(player, end + middle);
            TankLog.Step(player, Vector3.Distance(start, end), stamina, s_taunted);
            s_taunted.Clear();
            return true;
        }

        // For every game to show (PetalStepLook): the count last, as the tendrils do it
        private static void Publish(Player player, Vector3 from, Vector3 to, float yaw)
        {
            ZNetView nview = player.m_nview;
            if (!nview || !nview.IsValid())
            {
                return;
            }
            ZDO zdo = nview.GetZDO();
            zdo.Set(FromKey, from);
            zdo.Set(ToKey, to);
            zdo.Set(YawKey, yaw);
            zdo.Set(StepKey, zdo.GetInt(StepKey) + 1);
        }

        // The enemies around where the player landed (`middle`: their middle there), measured to their edge, as the
        // tendrils measure, and in sight of it
        private static void Taunt(Player player, Vector3 middle)
        {
            s_nearby.Clear();
            Character.GetCharactersInRange(middle, TauntRadius + 3f, s_nearby);
            foreach (Character character in s_nearby)
            {
                if (!character || character == player || character is Player || character.IsDead() || !StaffHits.Seeks(player, character))
                {
                    continue;
                }
                Vector3 center = character.GetCenterPoint();
                if ((center - middle).magnitude - character.GetRadius() > TauntRadius || !StaffHits.InSight(middle, center))
                {
                    continue;
                }
                ParasolTendrils.Taunt(player, character);
                s_taunted.Add(character);
            }
            s_nearby.Clear();
        }
    }
}
