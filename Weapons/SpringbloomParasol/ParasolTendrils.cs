using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using NhxMagicWeapons.Weapons;
using NhxMagicWeapons.Weapons.SpringbloomParasol.Effects;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // The Springbloom Parasol's main attack with the Lightcaller set: tendrils of light (the Lightcaller tank design's
    // step 9; the user, 2026-11-29: "we can make light tendrils stretch in a cone in front of the player and taunt any
    // enemy they hit, plus additional effects. I also like the idea of holding to charge with light"; then "Yes to all
    // three, go ahead and build it"). The parasol builds Stored Light from the hits it takes and spends it on healing
    // (the sigils) or on this.
    // - A tap casts at once (on release): one tendril for each enemy within Reach in front of the player (HalfAngle each
    //   side of where the camera looks, wider up close; the camera's tilt doesn't count) and in sight, at most
    //   MaxTendrils ("there should be one per enemy in range, not 5 every time. It would make it look more magical, more
    //   aware"), or one lashing ahead when there's none, which hits what the crosshair points at if it breaks and no
    //   player built it (FindObject). Each deals Damage, nudges its enemy Nudge meters toward the
    //   player, and taunts it for TauntTime. The player turns to where the camera looks as it starts, as for the game's
    //   staves (which it doesn't do by itself for an attack like this one, shooting nothing). The enemies in front as it
    //   starts are the ones it goes for, wherever they run while it plays (within Leash past Reach, in sight), along
    //   with any others in front as it goes off.
    // - Held, it charges with light: a segment of Stored Light every ChargeStep, up to all of them, the bar draining as it
    //   goes. Each segment adds damage by the parasol's level (ParasolLevels.SegmentDamage: 40 at level 1, 80 at level
    //   20), BurnPerSegment stacks of Searing Light up to the parasol's cap (ParasolLevels.BurnCap; the burn is always
    //   applied: "remove the solo-only restriction"), SlowPerSegment of slow for SlowTime (at most MaxSlow),
    //   NudgePerSegment of nudge ("Can we apply a slow, but also nudge the enemies towards me? Not pulling all the way,
    //   just a couple of meters") and TauntPerSegment of taunt. A charge that doesn't become a cast (block, a weapon
    //   change, a stagger) gives its light back.
    // - The nudge is the game's own knockback (Character.ApplyPushback, on the game running the enemy), aimed back at the
    //   player: the push is worked out from the enemy's weight so that every enemy moves the same distance (half as far
    //   flying or swimming, as the game slows those), never closer than NudgeStop. Bosses aren't nudged.
    // - The taunt, slow and burn ride on the hit as one status effect (SE_NhxLashed), the segments as the hit's item level,
    //   so the game running the enemy applies them, whoever's that is. While taunted, an enemy's target is the player
    //   who lashed it, and the two rules that make monsters run away are off for it: fleeing at low health, and fleeing
    //   when hurt but not attacking for 30 s (MonsterAI.UpdateAI). The game otherwise keeps an enemy on its target when
    //   someone else hits it (MonsterAI.SetTarget only sets one when it has none).
    // - Its look is whips of light (ParasolWhips): the caster's game puts each tendril's enemy (or where it ends) in its
    //   player's ZDO, and every game draws them from that player's parasol. A whip takes WhipLook.Unroll to reach its
    //   enemy, and its hit lands then (Strike), not as the cast goes off.
    // Block, held, is the channel (ParasolChannel.BlockChannels), which hands the main attack's input to Controls.
    [HarmonyPatch]
    internal static class ParasolTendrils
    {
        // The cast: the Staff of Embers' attack (staff_fireball, the staff thrust forward) for now, shooting nothing
        private const string CastSource = "StaffFireball";
        private const float CastEitr = 10f;
        // How fast the player moves and turns while casting, as a share of their speed: the Staff of Embers' cast slows
        // both to 30%, which let running enemies get away (the user, after the second try: "I've chased a little goblin
        // around and I wasn't able to hit it")
        private const float CastSpeed = 0.7f;
        private const float CastTurn = 1f;
        // Where it reaches: first 12 m and 45 degrees (the user: "we can start with 12 m distance"), then farther and wider
        // after the first try (2026-11-29: "I think the range is too small and I have to be very precise with the
        // direction I'm pointing the camera"). Degrees each side of where the camera looks, level, or each side of the
        // player within CloseRange. A tendril lashing at nothing goes where the camera looks, tilted no more than EmptyTilt
        private const float Reach = 30f;
        private const float HalfAngle = 60f;
        private const float CloseRange = 2.5f;
        private const float CloseHalfAngle = 90f;
        private const int MaxTendrils = 5;
        private const float EmptyTilt = 20f;
        // How far past Reach an enemy picked as the cast started may have run when it goes off, and still be reached
        private const float Leash = 8f;
        // How far the tank log looks for the nearest enemy a cast reaching nothing passed by, and why
        private const float MissSearch = 15f;
        // Charging: a segment every ChargeStep seconds held, up to MaxSegments; a released charge waits this long for its
        // cast to go off before its light goes back
        private const float ChargeStep = 0.2f;
        private const int MaxSegments = 5;
        private const float CastWait = 2f;
        // What each tendril does at a tap, and what each segment adds. Damage is untyped, as the reflection's: no
        // resistance changes it. First guesses, for the tank log to settle
        private const float Damage = 40f;
        private const float TauntTime = 8f;
        private const float TauntPerSegment = 2f;
        private const int BurnPerSegment = 2;
        private const float SlowPerSegment = 0.2f;
        private const float MaxSlow = 0.6f;
        private const float SlowTime = 4f;
        private const float Nudge = 1f;
        private const float NudgePerSegment = 0.3f;
        private const float NudgeStop = 2f;
        // Elemental Magic (the parasol's skill) raised by a cast that reaches an enemy, as the Wrath's beam
        private const float SkillRaise = 1f;

        // Marks the tendrils' hits (m_skillRaiseAmount, as ParasolShield.ReflectedMark): the tank log tells them apart
        internal const float Mark = -7.5f;
        internal const string LashedName = "SE_NhxLashed";
        internal static readonly int LashedHash = LashedName.GetStableHashCode();

        // Where the tendrils of a cast end, in the caster's ZDO: a count of casts, how many tendrils, and their ends
        internal static readonly int LashKey = "nhx_parasol_lash".GetStableHashCode();
        internal static readonly int LashCountKey = "nhx_parasol_lash_count".GetStableHashCode();
        internal static readonly int LashHitKey = "nhx_parasol_lash_hit".GetStableHashCode();
        internal static readonly int LashSegmentsKey = "nhx_parasol_lash_segments".GetStableHashCode();
        internal static readonly KeyValuePair<int, int>[] LashTargetKeys =
        {
            ZDO.GetHashZDOID("nhx_parasol_lash_t0"), ZDO.GetHashZDOID("nhx_parasol_lash_t1"), ZDO.GetHashZDOID("nhx_parasol_lash_t2"),
            ZDO.GetHashZDOID("nhx_parasol_lash_t3"), ZDO.GetHashZDOID("nhx_parasol_lash_t4"),
        };
        internal static readonly int[] LashEndKeys =
        {
            "nhx_parasol_lash_0".GetStableHashCode(), "nhx_parasol_lash_1".GetStableHashCode(), "nhx_parasol_lash_2".GetStableHashCode(),
            "nhx_parasol_lash_3".GetStableHashCode(), "nhx_parasol_lash_4".GetStableHashCode(),
        };

        private static string s_castAnimation;

        // A tendril's hit, waiting for its whip to reach the enemy
        private struct Strike
        {
            internal Character m_target;
            internal float m_at;
            internal int m_segments;
            internal float m_damage;
            internal float m_nudge;
            // The parasol's burn stack cap (ParasolLevels.BurnCap)
            internal int m_burnCap;
            // Or, with no enemy, the thing it lashes at (FindObject): what was hit, its collider and where
            internal GameObject m_object;
            internal Collider m_collider;
            internal Vector3 m_point;
        }

        private static readonly List<Strike> s_strikes = new List<Strike>();
        // Where a tendril lands on an enemy, every game shows the sigils' flash (a copy each game makes on its own)
        private const string HitFlashSource = "fx_lightcaller_staff_sigil_hit_DO";
        private const string HitFlashName = "NhxParasolLashHit";
        private const string HitFlashShockwave = "shockwave";
        internal static GameObject HitFlash;
        private static readonly List<Character> s_nearby = new List<Character>();
        private static readonly List<Character> s_targets = new List<Character>();
        private static readonly List<Character> s_locked = new List<Character>();
        private static readonly List<Character> s_fresh = new List<Character>();

        // The local player's charge, and a released one waiting for its cast
        private static Player s_owner;
        private static bool s_charging;
        private static float s_chargeTime;
        private static int s_chargeSegments;
        private static bool s_pending;
        private static int s_pendingSegments;
        private static float s_pendingUntil;

        // The parasol's main attack (ParasolChannel.Add), or null without the Staff of Embers
        internal static Attack Create()
        {
            GameObject source = PrefabManager.Cache.GetPrefab<GameObject>(CastSource);
            ItemDrop drop = source ? source.GetComponent<ItemDrop>() : null;
            if (!drop)
            {
                Plugin.Log.LogError($"The game has no {CastSource}: the Springbloom Parasol's main attack does nothing.");
                return null;
            }
            Attack cast = drop.m_itemData.m_shared.m_attack.Clone();
            cast.m_attackType = Attack.AttackType.None;
            cast.m_attackProjectile = null;
            cast.m_loopingAttack = false;
            cast.m_perBurstResourceUsage = false;
            cast.m_bowDraw = false;
            cast.m_requiresReload = false;
            cast.m_attackEitr = CastEitr;
            cast.m_attackStamina = 0f;
            cast.m_attackHealth = 0f;
            cast.m_attackHealthPercentage = 0f;
            cast.m_attackUseAdrenaline = 0f;
            cast.m_raiseSkillAmount = 0f;
            cast.m_speedFactor = CastSpeed;
            cast.m_speedFactorRotation = CastTurn;
            // The Staff of Embers' fire and sounds
            cast.m_startEffect = new EffectList();
            cast.m_triggerEffect = new EffectList();
            cast.m_burstEffect = new EffectList();
            cast.m_trailStartEffect = new EffectList();
            cast.m_hitEffect = new EffectList();
            cast.m_hitTerrainEffect = new EffectList();
            s_castAnimation = cast.m_attackAnimation;
            AddLashed();
            HitFlash = CreateHitFlash();
            return cast;
        }

        private static GameObject CreateHitFlash()
        {
            GameObject source = Plugin.Assets317.LoadAsset<GameObject>(HitFlashSource);
            if (!source)
            {
                Plugin.Log.LogWarning($"{HitFlashSource} isn't in the asset bundle: the parasol's tendrils land without a flash.");
                return null;
            }
            GameObject flash = PrefabManager.Instance.CreateClonedPrefab(HitFlashName, source);
            Object.DestroyImmediate(flash.GetComponent<ZSyncTransform>());
            Object.DestroyImmediate(flash.GetComponent<ZNetView>());
            // Without its shockwave (a mesh of light growing to 9 m over half a second; the user, 2026-11-30, after Petal
            // Step's flash lost it: "I like the look without the shockwave, let's remove it from the whip as well"): its
            // rising sparkles and sound stay
            Transform shockwave = flash.transform.Find(HitFlashShockwave);
            if (shockwave)
            {
                Object.DestroyImmediate(shockwave.gameObject);
            }
            else
            {
                Plugin.Log.LogWarning($"{HitFlashSource} has no {HitFlashShockwave} as expected: the parasol's tendrils land with it.");
            }
            // Its sound through the game's mixer, as Magic Supremacy's own (so the game's volume settings reach it)
            AudioRouting.Add(flash);
            // Without its point light (20 m, fading over 2.5 s; the user, 2026-11-29: "it has a light attached to it and I
            // want that removed because it doesn't look good most of the time"). The sigils' own flash keeps its light
            // (ParasolSigils)
            foreach (Light light in flash.GetComponentsInChildren<Light>(true))
            {
                if (light.transform != flash.transform)
                {
                    Object.DestroyImmediate(light.gameObject);
                }
                else
                {
                    Object.DestroyImmediate(light);
                }
            }
            return flash;
        }

        private static void AddLashed()
        {
            SE_NhxLashed lashed = ScriptableObject.CreateInstance<SE_NhxLashed>();
            lashed.name = LashedName;
            lashed.m_name = "$se_nhx_lashed";
            lashed.m_ttl = TauntTime;
            lashed.m_tauntTime = TauntTime;
            lashed.m_tauntPerSegment = TauntPerSegment;
            lashed.m_burnPerSegment = BurnPerSegment;
            lashed.m_slowPerSegment = SlowPerSegment;
            lashed.m_maxSlow = MaxSlow;
            lashed.m_slowTime = SlowTime;
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(lashed, false));
        }

        // The main attack's button, with the set and the parasol in hand and block not held (ParasolChannel.BlockChannels):
        // whether the game should start the main attack this frame, as a click would
        internal static bool Controls(Player player, bool press, bool hold)
        {
            Own(player);
            if (!s_charging && (press || hold) && !s_pending && !player.InAttack())
            {
                s_charging = true;
                s_chargeTime = 0f;
                s_chargeSegments = 0;
            }
            if (!s_charging || press || hold)
            {
                return false;
            }
            s_charging = false;
            s_pending = true;
            s_pendingSegments = s_chargeSegments;
            s_pendingUntil = Time.time + CastWait;
            s_chargeSegments = 0;
            return true;
        }

        // A charge that won't be cast: its light back
        internal static void Cancel(Player player)
        {
            if (!s_charging)
            {
                return;
            }
            s_charging = false;
            if (player == s_owner && !player.IsDead())
            {
                ParasolChannel.GiveLight(player, s_chargeSegments * ParasolSigils.SegmentLight);
            }
            s_chargeSegments = 0;
        }

        // A new local player (after death, or another game): nothing of the last one's carries over
        private static void Own(Player player)
        {
            if (player == s_owner)
            {
                return;
            }
            s_owner = player;
            s_charging = false;
            s_chargeSegments = 0;
            s_pending = false;
            s_strikes.Clear();
        }

        // Every frame on the local player's game (ParasolChannel)
        internal static void UpdateLocal(Player player, float dt)
        {
            Own(player);
            if (s_charging && (player.IsDead() || player.InAttack() || player.IsStaggering() || !ParasolChannel.TankMode(player)))
            {
                Cancel(player);
            }
            if (s_charging)
            {
                s_chargeTime += dt;
                int segments = Mathf.Min(MaxSegments, Mathf.FloorToInt(s_chargeTime / ChargeStep));
                while (s_chargeSegments < segments && ParasolChannel.TakeLight(player, ParasolSigils.SegmentLight))
                {
                    s_chargeSegments++;
                }
            }
            if (s_pending && Time.time > s_pendingUntil)
            {
                s_pending = false;
                if (!player.IsDead())
                {
                    ParasolChannel.GiveLight(player, s_pendingSegments * ParasolSigils.SegmentLight);
                }
            }
            // The hits whose whips have reached their enemies
            for (int i = s_strikes.Count - 1; i >= 0; i--)
            {
                Strike strike = s_strikes[i];
                if (Time.time < strike.m_at)
                {
                    continue;
                }
                s_strikes.RemoveAt(i);
                if (strike.m_target && !strike.m_target.IsDead() && !player.IsDead())
                {
                    Hit(player, strike.m_target, strike.m_segments, strike.m_damage, strike.m_nudge, strike.m_burnCap, Mark);
                }
                else if (strike.m_object && !player.IsDead())
                {
                    HitObject(player, strike);
                }
            }
        }

        // As the cast starts: the player faces where the camera looks, and the enemies in front then are the ones its
        // tendrils go for (picked only as it went off, part-way through, a running enemy had left the cone by then)
        [HarmonyPostfix, HarmonyPatch(typeof(Attack), nameof(Attack.Start))]
        private static void Face(Attack __instance, bool __result, Humanoid character)
        {
            if (!__result || !(character is Player player) || player != Player.m_localPlayer || !IsCast(__instance))
            {
                return;
            }
            player.transform.rotation = player.GetLookYaw();
            if (player.m_body)
            {
                player.m_body.rotation = player.transform.rotation;
            }
            Aim(player, out Vector3 eye, out _, out Vector3 level);
            FindTargets(player, eye, level, s_locked, out _);
        }

        // Where the player's eyes are, where the camera looks, and that level
        private static void Aim(Player player, out Vector3 eye, out Vector3 aim, out Vector3 level)
        {
            eye = player.GetEyePoint();
            aim = player.GetLookDir();
            level = aim;
            level.y = 0f;
            level = level.sqrMagnitude > 0.0001f ? level.normalized : player.transform.forward;
        }

        private static float Distance(Vector3 eye, Character character)
        {
            return (character.GetCenterPoint() - eye).magnitude - character.GetRadius();
        }

        private static bool IsCast(Attack attack)
        {
            return attack != null && s_castAnimation != null && attack.m_attackType == Attack.AttackType.None && !attack.m_loopingAttack
                && attack.m_attackAnimation == s_castAnimation && attack.m_weapon != null && attack.m_weapon.m_shared.m_name == ParasolChannel.ItemName;
        }

        // On the caster's game, as the cast goes off (the game skips it when staggered: the charge's light then goes back)
        [HarmonyPostfix, HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger))]
        private static void Cast(Attack __instance)
        {
            if (!IsCast(__instance) || !(__instance.m_character is Player player) || player != Player.m_localPlayer || player.IsStaggering()
                || player.m_currentAttackIsSecondary)
            {
                return;
            }
            int segments = s_pending ? s_pendingSegments : 0;
            s_pending = false;
            Lash(player, segments, __instance.m_weapon);
        }

        private static void Lash(Player player, int segments, ItemDrop.ItemData weapon)
        {
            Aim(player, out Vector3 eye, out Vector3 aim, out Vector3 level);
            // Those picked as it started, still within reach of the leash and in sight, wherever they ran...
            s_targets.Clear();
            foreach (Character locked in s_locked)
            {
                if (locked && !locked.IsDead() && Distance(eye, locked) <= Reach + Leash && StaffHits.InSight(eye, locked.GetCenterPoint()))
                {
                    s_targets.Add(locked);
                }
            }
            s_locked.Clear();
            int kept = s_targets.Count;
            // ... and any others in front now
            FindTargets(player, eye, level, s_fresh, out string miss);
            foreach (Character fresh in s_fresh)
            {
                if (s_targets.Count < MaxTendrils && !s_targets.Contains(fresh))
                {
                    s_targets.Add(fresh);
                }
            }
            s_fresh.Clear();
            int parasolLevel = weapon != null ? Mathf.Max(1, weapon.m_quality) : 1;
            float damage = Damage + ParasolLevels.SegmentDamage(parasolLevel) * segments;
            int burnCap = ParasolLevels.BurnCap(parasolLevel);
            float nudge = Nudge + NudgePerSegment * segments;
            float at = Time.time + WhipLook.Unroll;
            foreach (Character target in s_targets)
            {
                s_strikes.Add(new Strike { m_target = target, m_at = at, m_segments = segments, m_damage = damage, m_nudge = nudge, m_burnCap = burnCap });
            }
            if (s_targets.Count > 0)
            {
                player.RaiseSkill(weapon.m_shared.m_skillType, SkillRaise);
            }
            // With no enemy, what the crosshair points at, if it breaks: the one lash goes there and hits it
            bool onObject = false;
            Vector3 objectPoint = Vector3.zero;
            if (s_targets.Count == 0 && FindObject(player, out GameObject thing, out Collider collider, out objectPoint))
            {
                onObject = true;
                s_strikes.Add(new Strike { m_object = thing, m_collider = collider, m_point = objectPoint, m_at = at, m_damage = damage });
                miss = "object:" + Utils.GetPrefabName(thing);
            }
            Publish(player, eye, Tilted(aim, level), segments, onObject, objectPoint);
            TankLog.Lash(player, segments, segments * ParasolSigils.SegmentLight, s_targets, damage, kept, s_targets.Count == 0 ? miss : null);
        }

        // With no enemy to lash (the user, 2026-11-29: "when I should use a weapon to hit an object, I should be able to
        // use the whip instead", and "let it deal damage to anything but player builds and see what happens"): the
        // first thing on the crosshair's line within Reach past the player, if it has health (the game's IDestructible:
        // props, pots, spawners, rocks, trees, ruins, dungeon walls...) and isn't something a player built. A creature,
        // or something solid without health, in the way stops the line: no hit then. The camera's line, as the staves
        // aim (StaffHits.AimAtCrosshair), from past the player, what's between the camera and them not counting
        private static bool FindObject(Player player, out GameObject found, out Collider collider, out Vector3 point)
        {
            found = null;
            collider = null;
            point = Vector3.zero;
            GameCamera camera = GameCamera.instance;
            if (!camera)
            {
                return false;
            }
            Vector3 origin = camera.transform.position;
            Vector3 forward = camera.transform.forward;
            float skip = Mathf.Max(0f, Vector3.Dot(player.GetCenterPoint() - origin, forward));
            RaycastHit[] hits = Physics.RaycastAll(origin + forward * skip, forward, Reach, StaffHits.RayMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                GameObject thing = Projectile.FindHitObject(hit.collider);
                if (!thing || thing == player.gameObject || thing.transform.IsChildOf(player.transform))
                {
                    continue;
                }
                if (thing.GetComponent<Character>() || thing.GetComponent<IDestructible>() == null)
                {
                    return false;
                }
                Piece piece = thing.GetComponent<Piece>();
                if (piece && piece.IsPlacedByPlayer())
                {
                    return false;
                }
                found = thing;
                collider = hit.collider;
                point = hit.point;
                return true;
            }
            return false;
        }

        // A whip's hit on a thing: its damage only (the taunt, slow, nudge and burn are for creatures), untyped, so no
        // resistance changes it, and with no tool tier (the user: "no need to give it tool properties"): what asks for a
        // tier is too hard for it. Its collider, for rocks hit piece by piece (MineRock5)
        private static void HitObject(Player player, Strike strike)
        {
            IDestructible destructible = strike.m_object.GetComponent<IDestructible>();
            if (destructible == null)
            {
                return;
            }
            HitData hit = new HitData();
            hit.m_damage.m_damage = strike.m_damage;
            hit.m_point = strike.m_point;
            Vector3 dir = strike.m_point - player.GetEyePoint();
            hit.m_dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : player.transform.forward;
            hit.m_hitCollider = strike.m_collider;
            // As the game's own attacks do, so that a world that locks tools to its level doesn't refuse it
            hit.m_itemWorldLevel = (byte)Game.m_worldLevel;
            hit.m_hitType = HitData.HitType.PlayerHit;
            hit.m_blockable = false;
            hit.m_dodgeable = false;
            hit.m_ranged = true;
            hit.SetAttacker(player);
            destructible.Damage(hit);
        }

        // Where a tendril lashing at nothing goes: where the camera looks, its tilt up or down at most EmptyTilt
        private static Vector3 Tilted(Vector3 aim, Vector3 level)
        {
            float tilt = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(aim.y, -1f, 1f)) * Mathf.Rad2Deg, -EmptyTilt, EmptyTilt);
            return Quaternion.AngleAxis(-tilt, Vector3.Cross(Vector3.up, level).normalized) * level;
        }

        // Every enemy within reach in front of the player and in sight of their eyes, nearest first, as many as there are
        // tendrils. In front: within the angle of `level` (where the camera looks, level), measured level too, so that
        // looking down or up changes nothing. `miss`: the nearest enemy left out within MissSearch past reach, and why
        // (far, angle or sight), for the tank log
        private static void FindTargets(Player player, Vector3 eye, Vector3 level, List<Character> found, out string miss)
        {
            found.Clear();
            miss = "none";
            float missDistance = float.MaxValue;
            s_nearby.Clear();
            Character.GetCharactersInRange(eye, Reach + MissSearch, s_nearby);
            foreach (Character character in s_nearby)
            {
                if (!character || character == player || character is Player || character.IsDead() || !StaffHits.Seeks(player, character))
                {
                    continue;
                }
                Vector3 center = character.GetCenterPoint();
                Vector3 to = center - eye;
                float distance = to.magnitude - character.GetRadius();
                Vector3 flat = to;
                flat.y = 0f;
                float angle = flat.sqrMagnitude > 0.0001f ? Vector3.Angle(level, flat) : 0f;
                float halfAngle = distance <= CloseRange ? CloseHalfAngle : HalfAngle;
                string why = distance > Reach ? "far" : angle > halfAngle ? "angle" : !StaffHits.InSight(eye, center) ? "sight" : null;
                if (why == null)
                {
                    found.Add(character);
                }
                else if (distance < missDistance)
                {
                    missDistance = distance;
                    miss = Utils.GetPrefabName(character.gameObject) + ":" + why + ":" + distance.ToString("0.#", CultureInfo.InvariantCulture)
                        + "m:" + angle.ToString("0", CultureInfo.InvariantCulture) + "deg";
                }
            }
            s_nearby.Clear();
            found.Sort((a, b) => (a.GetCenterPoint() - eye).sqrMagnitude.CompareTo((b.GetCenterPoint() - eye).sqrMagnitude));
            if (found.Count > MaxTendrils)
            {
                found.RemoveRange(MaxTendrils, found.Count - MaxTendrils);
            }
        }

        // A taunt without the tendril (Petal Step, where the player lands): a tap's hold on the enemy, for TauntTime, with no
        // damage, nudge, slow or burn. A hit without damage still gives its status effect, and the game shows nothing of
        // it: no number, no hit effect (Character.RPC_Damage adds the effect before ApplyDamage, which stops at no damage)
        internal static void Taunt(Player player, Character target)
        {
            Hit(player, target, 0, 0f, 0f, 0, PetalStep.Mark);
        }

        private static void Hit(Player player, Character target, int segments, float damage, float nudge, int burnCap, float mark)
        {
            Vector3 back = player.transform.position - target.transform.position;
            back.y = 0f;
            float apart = back.magnitude;
            HitData hit = new HitData();
            hit.m_damage.m_damage = damage;
            hit.m_point = target.GetCenterPoint();
            hit.m_dir = apart > 0.01f ? back / apart : -player.transform.forward;
            // Character.ApplyPushback: the game moves it at 20 m/s while a push of 2.5 × force / weight wears off at 100 a
            // second, so about force / weight / 2 meters
            float distance = target.IsBoss() ? 0f : Mathf.Min(nudge, apart - target.GetRadius() - NudgeStop);
            hit.m_pushForce = distance > 0f && target.m_body ? 2f * distance * target.m_body.mass : 0f;
            hit.m_hitType = HitData.HitType.PlayerHit;
            hit.m_blockable = false;
            hit.m_dodgeable = false;
            hit.m_ranged = true;
            hit.m_skillRaiseAmount = mark;
            hit.m_statusEffectHash = LashedHash;
            // Its segments, and the parasol's burn cap, for the game running the enemy (SE_NhxLashed.SetLevel): nothing
            // else reads a hit's levels (Character.RPC_Damage gives them to its status effect)
            hit.m_itemLevel = (short)segments;
            hit.m_skillLevel = burnCap;
            hit.SetAttacker(player);
            target.Damage(hit);
        }

        // Where the tendrils go, for every game to draw: each enemy (and where it is now, for a game that doesn't have it),
        // or a point ahead (where the aim meets something first, within reach) when there's none; and the cast's segments
        private static void Publish(Player player, Vector3 eye, Vector3 aim, int segments, bool onObject, Vector3 objectPoint)
        {
            ZNetView nview = player.m_nview;
            if (!nview || !nview.IsValid())
            {
                return;
            }
            ZDO zdo = nview.GetZDO();
            if (s_targets.Count == 0 && onObject)
            {
                // At the thing it hits, which snaps with the hit's flash, as on an enemy
                zdo.Set(LashEndKeys[0], objectPoint);
                zdo.Set(LashTargetKeys[0], ZDOID.None);
                zdo.Set(LashCountKey, 1);
                zdo.Set(LashHitKey, true);
            }
            else if (s_targets.Count == 0)
            {
                Vector3 end = Physics.Raycast(eye, aim, out RaycastHit hit, Reach, StaffHits.SightMask, QueryTriggerInteraction.Ignore)
                    ? hit.point : eye + aim * Reach;
                zdo.Set(LashEndKeys[0], end);
                zdo.Set(LashCountKey, 1);
                zdo.Set(LashHitKey, false);
            }
            else
            {
                for (int i = 0; i < s_targets.Count; i++)
                {
                    zdo.Set(LashEndKeys[i], s_targets[i].GetCenterPoint());
                    zdo.Set(LashTargetKeys[i], s_targets[i].GetZDOID());
                }
                zdo.Set(LashCountKey, s_targets.Count);
                zdo.Set(LashHitKey, true);
            }
            zdo.Set(LashSegmentsKey, segments);
            zdo.Set(LashKey, zdo.GetInt(LashKey) + 1);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Player), nameof(Player.Awake))]
        private static void AddToPlayer(Player __instance)
        {
            __instance.gameObject.AddComponent<ParasolLashWhips>();
        }

        // On the game running an enemy: who taunts it, if anyone
        internal static Character Taunter(Character character)
        {
            SEMan seman = character ? character.GetSEMan() : null;
            if (seman == null || !seman.HaveStatusEffect(LashedHash))
            {
                return null;
            }
            SE_NhxLashed lashed = seman.GetStatusEffect(LashedHash) as SE_NhxLashed;
            return lashed ? lashed.Taunter : null;
        }

        // A taunted enemy keeps the player who lashed it as its target (each time the game would pick one)
        [HarmonyPrefix, HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateTarget))]
        private static void HoldTarget(MonsterAI __instance)
        {
            Character taunter = Taunter(__instance.m_character);
            if (!taunter)
            {
                return;
            }
            __instance.m_targetCreature = taunter;
            __instance.m_targetStatic = null;
            __instance.m_updateTargetTimer = Mathf.Max(__instance.m_updateTargetTimer, 1f);
        }

        private struct FleeRules
        {
            internal bool m_changed;
            internal float m_lowHealth;
            internal bool m_hurt;
        }

        // ... and doesn't run away at low health, or when hurt without attacking (for the AI's update only)
        [HarmonyPatch(typeof(MonsterAI), nameof(MonsterAI.UpdateAI))]
        private static class NoFleeing
        {
            private static void Prefix(MonsterAI __instance, out FleeRules __state)
            {
                __state = default;
                if (!Taunter(__instance.m_character))
                {
                    return;
                }
                __state = new FleeRules
                {
                    m_changed = true,
                    m_lowHealth = __instance.m_fleeIfLowHealth,
                    m_hurt = __instance.m_fleeIfHurtWhenTargetCantBeReached,
                };
                __instance.m_fleeIfLowHealth = 0f;
                __instance.m_fleeIfHurtWhenTargetCantBeReached = false;
            }

            private static void Finalizer(MonsterAI __instance, FleeRules __state)
            {
                if (__state.m_changed)
                {
                    __instance.m_fleeIfLowHealth = __state.m_lowHealth;
                    __instance.m_fleeIfHurtWhenTargetCantBeReached = __state.m_hurt;
                }
            }
        }
    }

    // A tendril's hold on an enemy, on the game that runs it (status effects only run there). Each lash sets it anew:
    // the taunt for its time, a slow for its segments, and their burn stacks (ParasolBurn's status effect, added once a
    // stack, as each new hit adds one, up to the parasol's cap). The game adds it from the hit, then gives it the hit's
    // item level (the segments) and skill level (the cap), then the attacker (Character.RPC_Damage), so it acts on the
    // attacker
    internal class SE_NhxLashed : StatusEffect
    {
        internal float m_tauntTime;
        internal float m_tauntPerSegment;
        internal int m_burnPerSegment;
        internal float m_slowPerSegment;
        internal float m_maxSlow;
        internal float m_slowTime;

        private int m_segments;
        private int m_burnCap;
        private ZDOID m_taunterId = ZDOID.None;
        private Character m_taunter;
        private float m_slow;
        private float m_slowUntil;

        public override void SetLevel(int itemLevel, float skillLevel)
        {
            base.SetLevel(itemLevel, skillLevel);
            m_segments = Mathf.Max(0, itemLevel);
            m_burnCap = Mathf.Max(0, Mathf.RoundToInt(skillLevel));
        }

        public override void SetAttacker(Character attacker)
        {
            base.SetAttacker(attacker);
            if (!attacker || !m_character)
            {
                return;
            }
            m_taunter = attacker;
            m_taunterId = attacker.GetZDOID();
            m_ttl = m_tauntTime + m_tauntPerSegment * m_segments;
            m_time = 0f;
            float slow = Mathf.Min(m_maxSlow, m_slowPerSegment * m_segments);
            if (slow > 0f)
            {
                m_slow = slow;
                m_slowUntil = Time.time + m_slowTime;
            }
            if (m_character.GetBaseAI() is MonsterAI ai)
            {
                ai.SetAlerted(true);
                ai.m_targetCreature = attacker;
                ai.m_targetStatic = null;
            }
            // More than the cap would add nothing (SE_NhxSearingLight.SetLevel holds it there)
            int stacks = Mathf.Min(m_burnPerSegment * m_segments, m_burnCap);
            if (stacks > 0)
            {
                SEMan seman = m_character.GetSEMan();
                for (int i = 0; i < stacks; i++)
                {
                    seman.AddStatusEffect(ParasolBurn.Hash, true, m_burnCap);
                }
                seman.GetStatusEffect(ParasolBurn.Hash)?.SetAttacker(attacker);
            }
        }

        // The player who lashed it, while they live
        internal Character Taunter
        {
            get
            {
                if (!m_taunter && !m_taunterId.IsNone() && ZNetScene.instance)
                {
                    GameObject found = ZNetScene.instance.FindInstance(m_taunterId);
                    m_taunter = found ? found.GetComponent<Character>() : null;
                }
                return m_taunter && !m_taunter.IsDead() ? m_taunter : null;
            }
        }

        public override void ModifySpeed(float baseSpeed, ref float speed, Character character, Vector3 dir)
        {
            if (m_slow > 0f && Time.time < m_slowUntil)
            {
                speed *= 1f - m_slow;
            }
        }
    }
}
