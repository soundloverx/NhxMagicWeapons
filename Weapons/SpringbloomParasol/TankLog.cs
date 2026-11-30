using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // The tank log, to tune the Lightcaller tank from what happens in fights rather than from guesses (the design's step 8,
    // the user, 2026-11-29: "Implement logging to track the player's health, eitr, stored light and the enemy's name,
    // health, total damage per hit ... This will give us a good way of collecting data and figuring out the best numbers";
    // the doc's "The tank log"). Off unless the config's "Tank log" is on. A CSV file next to the config
    // (BepInEx\config\NhxMagicWeapons.tank_log.csv), added to across launches, a row for each event:
    // - session (the log opening), spawn (each time the local player appears: skill, levels), stats (at load, the
    //   Lightcaller set's and the parasol's armor, durability and levels: Armor\Lightcaller\LightcallerArmor and
    //   ParasolLevels, as LightcallerArmor.Add and Parasol.Add make them)
    // - hit: a hit on the local player wearing the full set, from whom, as sent (raw: fire, poison and spirit in it, which
    //   the game then deals over time), after their armor and resistances (after_armor: without those), what it took from
    //   their health (taken), eitr (eitr_paid), the light it gave, what it sent back (reflected), and the armor piece it
    //   wore and by how much (piece, wear)
    // - dot: damage without a hit (burning, poison, cold, drowning...) on that player, what it took
    // - reflect, burn: a reflected hit or a burn tick landing on an enemy, as sent (raw) and what it took (taken), with the
    //   burn's stacks on it then. Only on the game that runs that enemy: all of them in a solo game, not those another
    //   player's game runs
    // - heal: what was asked (amount), from what (source: sigil, radiance, aura, food, a status effect's name, or other),
    //   and how much of it healed nothing (overheal: past full health, or all of it while channelling, "blocked")
    // - lash (the tendrils' cast: the light it spent, its segments, the enemies it reached and each tendril's damage),
    //   tendril (a tendril landing on an enemy, as reflect: only on the game that runs that enemy)
    // - step (Petal Step, the parasol's dodge: how far it went, its stamina as amount, the enemies it taunted)
    // - channel_start, channel_end (why: released, dodge, out of eitr, out of eitr on a hit, staggered, death), cast (the
    //   sigils), kill (an enemy that fought the player dies), death
    // - fight: a summary once nothing has happened for FightGap seconds, or at death: totals for the fight, healing by
    //   source, and damage dealt for damage taken
    // Every row carries the local player's health, eitr, light, armor, whether they channel, and their armor's durability.
    // Numbers are written the invariant way (a dot for decimals), whatever the computer's language.
    [HarmonyPatch]
    internal static class TankLog
    {
        private const string FileName = "NhxMagicWeapons.tank_log.csv";
        // Seconds without a hit, a reflection or a burn tick that end a fight. Long enough to walk to the sigils
        private const float FightGap = 20f;

        private static readonly string[] Columns =
        {
            "time", "event", "health", "max_health", "eitr", "max_eitr", "light", "armor", "channelling",
            "enemy", "enemy_name", "enemy_level", "enemy_health", "enemy_max_health",
            "raw", "after_armor", "taken", "eitr_paid", "light_gained", "reflected", "stacks", "piece", "wear",
            "dur_helmet", "dur_chest", "dur_legs", "dur_cape", "source", "amount", "overheal", "detail",
        };
        internal static readonly string[] PieceNames = { "helmet", "chest", "legs", "cape" };

        // Our own heals name themselves here while they heal (the sigils)
        internal static string HealSource;

        private static StreamWriter s_writer;
        private static bool s_failed;
        private static Player s_player;
        private static bool s_wasDead;
        private static Fight s_fight;

        // The hit being taken by the local player (Character.RPC_Damage), filled in as the game handles it
        private static HitRecord s_hit;
        // Damage without a hit as ApplyDamage starts on the local player, and a reflected hit or burn tick on an enemy
        private static float s_tickDamage;
        private static float s_landDamage;
        private static bool s_landTendril;
        // A heal reaching the local player (Character.RPC_Heal): their health before it
        private static float s_healHealth = float.NaN;
        // What a heal comes from while the game runs it
        private static string s_effectSource;
        private static bool s_food;
        // A burn tick being sent (SE_NhxSearingLight): its own game runs the burning enemy, so it lands there and then
        internal static bool BurnTick;

        // The channel
        private static bool s_channelling;
        private static float s_channelStart;
        private static float s_channelEitr;
        private static int s_channelHits;
        private static string s_channelEnd;

        private class HitRecord
        {
            internal Character m_attacker;
            internal float m_raw;
            internal float m_afterArmor = float.NaN;
            internal float m_health, m_eitr, m_light;
            internal float m_reflected;
            internal int m_piece = -1;
            internal float m_wear;
            internal bool m_channelling;
        }

        private class Row
        {
            internal readonly string m_event;
            internal Character m_enemy;
            internal float m_raw = float.NaN, m_afterArmor = float.NaN, m_taken = float.NaN, m_eitrPaid = float.NaN;
            internal float m_lightGained = float.NaN, m_reflected = float.NaN, m_wear = float.NaN, m_amount = float.NaN, m_overheal = float.NaN;
            internal int m_stacks = -1;
            internal string m_piece, m_source, m_detail;

            internal Row(string evt)
            {
                m_event = evt;
            }
        }

        private class Tally
        {
            internal string m_name;
            internal float m_first;
            internal int m_hits;
            internal float m_raw, m_reflectDealt, m_burnDealt, m_tendrilDealt;
        }

        private class Fight
        {
            internal float m_start, m_last;
            internal int m_hits, m_casts, m_bolts, m_kills, m_deaths, m_lashes;
            internal float m_raw, m_afterArmor, m_taken, m_dotTaken, m_eitrPaid, m_lightGained, m_lightSpent;
            internal float m_reflectedSent, m_reflectDealt, m_burnDealt, m_wear, m_channelTime, m_lashLight, m_tendrilDealt;
            internal readonly Dictionary<string, float> m_healed = new Dictionary<string, float>();
            internal readonly Dictionary<string, float> m_overheal = new Dictionary<string, float>();
            internal readonly Dictionary<ZDOID, Tally> m_enemies = new Dictionary<ZDOID, Tally>();
        }

        private static bool On => Plugin.TankLogEnabled != null && Plugin.TankLogEnabled.Value;

        // The player the log follows: the local one, with the full Lightcaller set on (or channelling)
        private static bool Watched(Player player)
        {
            return player && player == Player.m_localPlayer && (ParasolChannel.HasSet(player) || ParasolChannel.Channelling(player));
        }

        // Every frame (Plugin.Update)
        internal static void Update()
        {
            if (!On)
            {
                if (s_writer != null)
                {
                    s_writer.Dispose();
                    s_writer = null;
                }
                s_fight = null;
                return;
            }
            Player player = Player.m_localPlayer;
            if (player != s_player)
            {
                EndFight("left");
                s_player = player;
                s_channelling = false;
                s_wasDead = player && player.IsDead();
                if (player)
                {
                    Write(new Row("spawn") { m_detail = SpawnDetail(player) });
                }
            }
            if (!player)
            {
                return;
            }
            bool dead = player.IsDead();
            // The game takes the gear off a dead player at once, so a fight going on counts too
            if (dead && !s_wasDead && (s_fight != null || Watched(player)))
            {
                Write(new Row("death"));
                if (s_fight != null)
                {
                    s_fight.m_deaths++;
                }
            }
            s_wasDead = dead;
            UpdateChannel(player);
            if (dead)
            {
                EndFight("death");
            }
            else if (s_fight != null && Time.time - s_fight.m_last > FightGap)
            {
                EndFight("quiet");
            }
        }

        private static void UpdateChannel(Player player)
        {
            bool channelling = ParasolChannel.Channelling(player);
            if (channelling && !s_channelling)
            {
                s_channelStart = Time.time;
                s_channelEitr = player.GetEitr();
                s_channelHits = 0;
                s_channelEnd = null;
                // What the parasol in hand's level makes of the channel (ParasolLevels)
                int level = ParasolLevels.Level(player);
                Write(new Row("channel_start")
                {
                    m_detail = $"parasol_level={level};eitr_per_pct={Num(ParasolLevels.EitrPerPercent(level))}"
                        + $";reflect={Num(ParasolLevels.Reflected(level))};burn_cap={ParasolLevels.BurnCap(level)}"
                        + $";segment_damage={Num(ParasolLevels.SegmentDamage(level))}",
                });
            }
            else if (!channelling && s_channelling)
            {
                float seconds = Time.time - s_channelStart;
                string reason = player.IsDead() ? "death" : s_channelEnd ?? "released";
                Write(new Row("channel_end")
                {
                    m_detail = $"reason={reason};seconds={Num(seconds)};eitr_spent={Num(s_channelEitr - player.GetEitr())};hits={s_channelHits}",
                });
                if (s_fight != null)
                {
                    s_fight.m_channelTime += seconds;
                }
            }
            s_channelling = channelling;
        }

        // Why the channel ends, told as it happens (ParasolChannel.Drain, ParasolShield.Pay), unless something said so first
        internal static void ChannelEnds(string reason)
        {
            if (On && s_channelEnd == null)
            {
                s_channelEnd = reason;
            }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.RPC_Stagger))]
        private static void Staggered(Character __instance)
        {
            if (__instance is Player player && player == Player.m_localPlayer && ParasolChannel.Channelling(player))
            {
                ChannelEnds("staggered");
            }
        }

        private static string SpawnDetail(Player player)
        {
            string levels = string.Join("/", Enumerable.Range(0, 4).Select(i => ParasolShield.ArmorPiece(player, i)?.m_quality.ToString() ?? "-"));
            ItemDrop.ItemData parasol = player.GetInventory()?.GetAllItems().FirstOrDefault(item => item.m_shared.m_name == ParasolChannel.ItemName);
            return $"set={(ParasolChannel.HasSet(player) ? "full" : "no")};set_levels={levels};parasol_level={(parasol != null ? parasol.m_quality.ToString() : "-")}"
                + $";elemental_magic={Num(player.GetSkillLevel(Skills.SkillType.ElementalMagic))};world_damage_taken={Num(Game.m_localDamgeTakenRate)}";
        }

        // At load (LightcallerArmor.Add, Parasol.Add): a North item's armor, durability and levels
        internal static void Stats(string item, ItemDrop.ItemData.SharedData shared, int stationLevel)
        {
            Write(new Row("stats")
            {
                m_detail = $"item={item};armor={Num(shared.m_armor)};armor_per_level={Num(shared.m_armorPerLevel)};durability={Num(shared.m_maxDurability)}"
                    + $";durability_per_level={Num(shared.m_durabilityPerLevel)};max_level={shared.m_maxQuality};station_level={stationLevel}",
            });
        }

        // The local player's hits, from the start of the game's handling to its end: as sent first
        [HarmonyPatch(typeof(Character), nameof(Character.RPC_Damage))]
        private static class PlayerHit
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Character __instance, HitData hit)
            {
                if (!On || hit == null || !(__instance is Player player) || !Watched(player))
                {
                    return;
                }
                s_hit = new HitRecord
                {
                    m_attacker = hit.GetAttacker(),
                    m_raw = hit.GetTotalDamage(),
                    m_health = player.GetHealth(),
                    m_eitr = player.GetEitr(),
                    m_light = ParasolChannel.Light(player),
                    m_channelling = ParasolChannel.Channelling(player),
                };
            }

            // Dodged, or before the player could take it (dead, teleporting): nothing
            private static void Finalizer(Character __instance)
            {
                HitRecord record = s_hit;
                if (record == null || __instance != Player.m_localPlayer)
                {
                    return;
                }
                s_hit = null;
                Player player = Player.m_localPlayer;
                if (float.IsNaN(record.m_afterArmor) || !player)
                {
                    return;
                }
                Row row = new Row("hit")
                {
                    m_enemy = record.m_attacker && record.m_attacker != player ? record.m_attacker : null,
                    m_raw = record.m_raw,
                    m_afterArmor = record.m_afterArmor,
                    m_taken = record.m_health - player.GetHealth(),
                    m_eitrPaid = record.m_eitr - player.GetEitr(),
                    m_lightGained = ParasolChannel.Light(player) - record.m_light,
                    m_reflected = record.m_reflected,
                    m_piece = record.m_piece >= 0 ? PieceNames[record.m_piece] : null,
                    m_wear = record.m_piece >= 0 ? record.m_wear : float.NaN,
                };
                Write(row);
                if (record.m_channelling)
                {
                    s_channelHits++;
                }
                Fight fight = Combat();
                fight.m_hits++;
                fight.m_raw += row.m_raw;
                fight.m_afterArmor += row.m_afterArmor;
                fight.m_taken += row.m_taken;
                fight.m_eitrPaid += row.m_eitrPaid;
                fight.m_lightGained += row.m_lightGained;
                fight.m_reflectedSent += row.m_reflected;
                if (row.m_piece != null)
                {
                    fight.m_wear += row.m_wear;
                }
                Tally tally = EnemyTally(fight, row.m_enemy);
                if (tally != null)
                {
                    tally.m_hits++;
                    tally.m_raw += row.m_raw;
                }
            }
        }

        // What ParasolShield sends back for the hit being taken
        internal static void Reflected(float damage)
        {
            if (s_hit != null)
            {
                s_hit.m_reflected += damage;
            }
        }

        // The armor a hit wore (ParasolShield's wear rule, after it)
        internal static void Wear(int piece, float wear)
        {
            if (s_hit != null)
            {
                s_hit.m_piece = piece;
                s_hit.m_wear = wear;
            }
        }

        // As the game takes damage from health. On the local player: after their armor and resistances (before the
        // channel's cut, which runs after this), or damage without a hit. On an enemy: a reflected hit or burn tick
        [HarmonyPatch(typeof(Character), nameof(Character.ApplyDamage))]
        private static class Applied
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Character __instance, HitData hit, out float __state)
            {
                __state = float.NaN;
                if (!On || hit == null || !__instance)
                {
                    return;
                }
                if (__instance is Player player)
                {
                    if (player != Player.m_localPlayer)
                    {
                        return;
                    }
                    if (s_hit != null)
                    {
                        s_hit.m_afterArmor = hit.GetTotalDamage();
                    }
                    else if (Watched(player) && !player.IsDead())
                    {
                        __state = player.GetHealth();
                        s_tickDamage = hit.GetTotalDamage();
                    }
                    return;
                }
                bool tendril = hit.m_skillRaiseAmount.Equals(ParasolTendrils.Mark);
                if ((tendril || hit.m_skillRaiseAmount.Equals(ParasolShield.ReflectedMark)) && Player.m_localPlayer && hit.GetAttacker() == Player.m_localPlayer)
                {
                    __state = __instance.GetHealth();
                    s_landDamage = hit.GetTotalDamage();
                    s_landTendril = tendril;
                }
            }

            private static void Postfix(Character __instance, float __state)
            {
                if (float.IsNaN(__state))
                {
                    return;
                }
                if (__instance is Player player)
                {
                    Row tick = new Row("dot") { m_raw = s_tickDamage, m_taken = __state - player.GetHealth() };
                    Write(tick);
                    Combat().m_dotTaken += tick.m_taken;
                    return;
                }
                bool burn = BurnTick;
                bool tendril = !burn && s_landTendril;
                Row row = new Row(burn ? "burn" : tendril ? "tendril" : "reflect")
                {
                    m_enemy = __instance,
                    m_raw = s_landDamage,
                    m_taken = __state - __instance.GetHealth(),
                    m_stacks = Stacks(__instance),
                };
                Write(row);
                Fight fight = Combat();
                Tally tally = EnemyTally(fight, __instance);
                if (burn)
                {
                    fight.m_burnDealt += row.m_taken;
                    if (tally != null)
                    {
                        tally.m_burnDealt += row.m_taken;
                    }
                }
                else if (tendril)
                {
                    fight.m_tendrilDealt += row.m_taken;
                    if (tally != null)
                    {
                        tally.m_tendrilDealt += row.m_taken;
                    }
                }
                else
                {
                    fight.m_reflectDealt += row.m_taken;
                    if (tally != null)
                    {
                        tally.m_reflectDealt += row.m_taken;
                    }
                }
            }
        }

        private static int Stacks(Character character)
        {
            SE_NhxSearingLight burn = character.GetSEMan()?.GetStatusEffect(ParasolBurn.Hash) as SE_NhxSearingLight;
            return burn ? burn.Stacks : 0;
        }

        // An enemy that fought the player dies (on the game that runs it). The player's own death is Update's: Player
        // overrides OnDeath without calling this one
        [HarmonyPrefix, HarmonyPatch(typeof(Character), nameof(Character.OnDeath))]
        private static void Died(Character __instance)
        {
            if (!On || s_fight == null || __instance is Player || !__instance.m_nview || !__instance.m_nview.IsValid()
                || !s_fight.m_enemies.TryGetValue(__instance.GetZDOID(), out Tally tally))
            {
                return;
            }
            s_fight.m_kills++;
            Character killer = __instance.m_lastHit?.GetAttacker();
            Write(new Row("kill")
            {
                m_enemy = __instance,
                m_detail = $"killed_by={(killer && killer == Player.m_localPlayer ? "you" : killer ? Utils.GetPrefabName(killer.gameObject) : "unknown")}"
                    + $";seconds={Num(Time.time - tally.m_first)};its_hits={tally.m_hits};its_raw={Num(tally.m_raw)}"
                    + $";reflect_dealt={Num(tally.m_reflectDealt)};burn_dealt={Num(tally.m_burnDealt)};tendril_dealt={Num(tally.m_tendrilDealt)}",
            });
        }

        // Heals on the local player: their health before, and after
        [HarmonyPatch(typeof(Character), nameof(Character.RPC_Heal))]
        private static class Healed
        {
            [HarmonyPriority(Priority.First)]
            private static void Prefix(Character __instance, float hp)
            {
                s_healHealth = float.NaN;
                if (On && hp > 0f && __instance is Player player && Watched(player) && !player.IsDead() && player.GetHealth() > 0f)
                {
                    s_healHealth = player.GetHealth();
                }
            }

            private static void Postfix(Character __instance, float hp)
            {
                if (float.IsNaN(s_healHealth) || __instance != Player.m_localPlayer)
                {
                    return;
                }
                Player player = Player.m_localPlayer;
                float healed = Mathf.Max(0f, player.GetHealth() - s_healHealth);
                s_healHealth = float.NaN;
                string source = HealSource ?? s_effectSource ?? (s_food ? "food" : "other");
                bool blocked = ParasolChannel.Channelling(player);
                Write(new Row("heal")
                {
                    m_source = source,
                    m_amount = hp,
                    m_overheal = hp - healed,
                    m_detail = blocked ? "blocked" : null,
                });
                if (s_fight != null)
                {
                    Add(s_fight.m_healed, source, healed);
                    Add(s_fight.m_overheal, source, hp - healed);
                }
            }
        }

        // A sigil a channelling player stepped in: gone, healing nothing (ParasolSigil)
        internal static void SigilWasted(Player player, float heal)
        {
            if (On && Watched(player))
            {
                Write(new Row("heal") { m_source = "sigil", m_amount = heal, m_overheal = heal, m_detail = "wasted" });
                if (s_fight != null)
                {
                    Add(s_fight.m_overheal, "sigil", heal);
                }
            }
        }

        // What heals over time and up front come from: their status effect. Only with the log on: these run for every status
        // effect of every character this game runs, every frame, and the name is a new string each time
        [HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.UpdateStatusEffect))]
        private static class EffectTick
        {
            private static void Prefix(SE_Stats __instance)
            {
                s_effectSource = On ? EffectName(__instance) : null;
            }

            private static void Finalizer()
            {
                s_effectSource = null;
            }
        }

        [HarmonyPatch(typeof(SE_Stats), nameof(SE_Stats.Setup))]
        private static class EffectStart
        {
            private static void Prefix(SE_Stats __instance)
            {
                s_effectSource = On ? EffectName(__instance) : null;
            }

            private static void Finalizer()
            {
                s_effectSource = null;
            }
        }

        private static string EffectName(StatusEffect effect)
        {
            if (effect.m_name == "$se_nhx_radiance")
            {
                return "radiance";
            }
            if (effect.m_name == "$se_nhx_lightcaller_aura")
            {
                return "aura";
            }
            return effect.name.Replace("(Clone)", "");
        }

        [HarmonyPatch(typeof(Player), nameof(Player.UpdateFood))]
        private static class FoodRegen
        {
            private static void Prefix()
            {
                s_food = true;
            }

            private static void Finalizer()
            {
                s_food = false;
            }
        }

        // The sigils' cast (ParasolSigils.Cast), as the light goes
        internal static void Cast(Player player, int bolts, float light)
        {
            if (!On || !Watched(player))
            {
                return;
            }
            Write(new Row("cast") { m_amount = light, m_detail = $"bolts={bolts};full={(bolts >= 5 ? "yes" : "no")}" });
            if (s_fight != null)
            {
                s_fight.m_casts++;
                s_fight.m_bolts += bolts;
                s_fight.m_lightSpent += light;
            }
        }

        // The tendrils' cast (ParasolTendrils), as it goes off: the light its charge took, its segments, the enemies it
        // reached (first those picked as it started: kept), each one's damage as sent, and when it reached none, the
        // nearest enemy it passed by and why. It starts a fight, as a hit would
        internal static void Lash(Player player, int segments, float light, List<Character> targets, float damage, int kept, string miss)
        {
            if (!On || !Watched(player))
            {
                return;
            }
            StringBuilder names = new StringBuilder();
            foreach (Character target in targets)
            {
                names.Append(names.Length > 0 ? "|" : "").Append(target ? Utils.GetPrefabName(target.gameObject) : "?");
            }
            Write(new Row("lash")
            {
                m_enemy = targets.Count > 0 ? targets[0] : null,
                m_raw = damage,
                m_amount = light,
                m_detail = $"segments={segments};targets={targets.Count};kept={kept};names={names}" + (miss != null ? $";nearest_miss={miss}" : ""),
            });
            Fight fight = Combat();
            fight.m_lashes++;
            fight.m_lashLight += light;
            foreach (Character target in targets)
            {
                EnemyTally(fight, target);
            }
        }

        // The parasol's dodge (PetalStep), as it goes: how far, the stamina it took (amount), and the enemies it taunted
        // where it landed. One that taunts starts a fight, as a lash does
        internal static void Step(Player player, float distance, float stamina, List<Character> taunted)
        {
            if (!On || !Watched(player))
            {
                return;
            }
            StringBuilder names = new StringBuilder();
            foreach (Character target in taunted)
            {
                names.Append(names.Length > 0 ? "|" : "").Append(target ? Utils.GetPrefabName(target.gameObject) : "?");
            }
            Write(new Row("step")
            {
                m_enemy = taunted.Count > 0 ? taunted[0] : null,
                m_amount = stamina,
                m_detail = $"distance={Num(distance)};taunted={taunted.Count};names={names}",
            });
            if (taunted.Count > 0)
            {
                Fight fight = Combat();
                foreach (Character target in taunted)
                {
                    EnemyTally(fight, target);
                }
            }
        }

        // The fight going on, or a new one: a hit, a reflection, a burn tick, a lash or a step's taunt
        private static Fight Combat()
        {
            if (s_fight == null)
            {
                s_fight = new Fight { m_start = Time.time };
            }
            s_fight.m_last = Time.time;
            return s_fight;
        }

        private static Tally EnemyTally(Fight fight, Character enemy)
        {
            if (!enemy || !enemy.m_nview || !enemy.m_nview.IsValid())
            {
                return null;
            }
            ZDOID id = enemy.GetZDOID();
            if (!fight.m_enemies.TryGetValue(id, out Tally tally))
            {
                tally = new Tally { m_name = Utils.GetPrefabName(enemy.gameObject), m_first = Time.time };
                fight.m_enemies[id] = tally;
            }
            return tally;
        }

        private static void EndFight(string why)
        {
            Fight fight = s_fight;
            s_fight = null;
            if (fight == null)
            {
                return;
            }
            float dealt = fight.m_reflectDealt + fight.m_burnDealt + fight.m_tendrilDealt;
            float taken = fight.m_taken + fight.m_dotTaken;
            StringBuilder detail = new StringBuilder();
            detail.Append($"ended={why};seconds={Num(fight.m_last - fight.m_start)};hits={fight.m_hits};enemies={fight.m_enemies.Count};kills={fight.m_kills};deaths={fight.m_deaths}");
            detail.Append($";dot_taken={Num(fight.m_dotTaken)};reflect_dealt={Num(fight.m_reflectDealt)};burn_dealt={Num(fight.m_burnDealt)};tendril_dealt={Num(fight.m_tendrilDealt)}");
            detail.Append($";dealt_per_taken={(taken > 0f ? Num(dealt / taken) : "-")};dealt_per_raw={(fight.m_raw > 0f ? Num(dealt / fight.m_raw) : "-")}");
            detail.Append($";channel_seconds={Num(fight.m_channelTime)};casts={fight.m_casts};bolts={fight.m_bolts};light_spent={Num(fight.m_lightSpent)}");
            detail.Append($";lashes={fight.m_lashes};lash_light={Num(fight.m_lashLight)}");
            foreach (KeyValuePair<string, float> healed in fight.m_healed.OrderBy(pair => pair.Key))
            {
                detail.Append($";healed_{healed.Key}={Num(healed.Value)}");
            }
            foreach (KeyValuePair<string, float> over in fight.m_overheal.OrderBy(pair => pair.Key))
            {
                detail.Append($";overheal_{over.Key}={Num(over.Value)}");
            }
            Write(new Row("fight")
            {
                m_raw = fight.m_raw,
                m_afterArmor = fight.m_afterArmor,
                m_taken = fight.m_taken,
                m_eitrPaid = fight.m_eitrPaid,
                m_lightGained = fight.m_lightGained,
                m_reflected = fight.m_reflectedSent,
                m_wear = fight.m_wear,
                m_amount = fight.m_healed.Values.Sum(),
                m_overheal = fight.m_overheal.Values.Sum(),
                m_detail = detail.ToString(),
            });
        }

        private static void Add(Dictionary<string, float> totals, string key, float value)
        {
            totals.TryGetValue(key, out float total);
            totals[key] = total + value;
        }

        private static void Write(Row row)
        {
            if (!On)
            {
                return;
            }
            StreamWriter writer = Writer();
            if (writer == null)
            {
                return;
            }
            Player player = Player.m_localPlayer;
            Character enemy = row.m_enemy;
            string[] fields =
            {
                DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture), row.m_event,
                player ? Num(player.GetHealth()) : "", player ? Num(player.GetMaxHealth()) : "",
                player ? Num(player.GetEitr()) : "", player ? Num(player.GetMaxEitr()) : "",
                player ? Num(ParasolChannel.Light(player)) : "", player ? Num(player.GetBodyArmor()) : "",
                player ? (ParasolChannel.Channelling(player) ? "1" : "0") : "",
                enemy ? Utils.GetPrefabName(enemy.gameObject) : "", enemy ? Localization.instance.Localize(enemy.m_name) : "",
                enemy ? enemy.GetLevel().ToString() : "", enemy ? Num(enemy.GetHealth()) : "", enemy ? Num(enemy.GetMaxHealth()) : "",
                Num(row.m_raw), Num(row.m_afterArmor), Num(row.m_taken), Num(row.m_eitrPaid), Num(row.m_lightGained), Num(row.m_reflected),
                row.m_stacks >= 0 ? row.m_stacks.ToString() : "", row.m_piece ?? "", Num(row.m_wear),
                Durability(player, 0), Durability(player, 1), Durability(player, 2), Durability(player, 3),
                row.m_source ?? "", Num(row.m_amount), Num(row.m_overheal), row.m_detail ?? "",
            };
            writer.WriteLine(string.Join(",", fields.Select(Escape)));
        }

        private static string Durability(Player player, int piece)
        {
            ItemDrop.ItemData item = player ? ParasolShield.ArmorPiece(player, piece) : null;
            return item != null ? Num(item.m_durability) : "";
        }

        private static StreamWriter Writer()
        {
            if (s_writer != null || s_failed)
            {
                return s_writer;
            }
            string path = Path.Combine(Paths.ConfigPath, FileName);
            try
            {
                bool fresh = !File.Exists(path) || new FileInfo(path).Length == 0;
                FileStream stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                s_writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };
                if (fresh)
                {
                    s_writer.WriteLine(string.Join(",", Columns));
                }
            }
            catch (Exception e)
            {
                s_failed = true;
                Plugin.Log.LogWarning($"The tank log can't write {path}: {e.Message}");
                return null;
            }
            Plugin.Log.LogInfo($"Tank log: writing to {path}");
            s_writer.WriteLine(string.Join(",", Columns.Select((column, i) => i == 0 ? DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)
                : i == 1 ? "session" : column == "detail" ? $"mod={Plugin.PluginVersion}" : "")));
            return s_writer;
        }

        private static string Num(float value)
        {
            return float.IsNaN(value) ? "" : value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Escape(string field)
        {
            return field.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? field : "\"" + field.Replace("\"", "\"\"") + "\"";
        }
    }
}
