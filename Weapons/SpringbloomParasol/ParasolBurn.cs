using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // The burn, Searing Light (the Lightcaller tank design's step 7, the user, 2026-11-28: "go ahead with step 7"; the
    // doc's "Solo burn"): so that a strong enemy doesn't take forever. Every reflected hit (ParasolShield) also adds a
    // stack of burn to its attacker: DamagePerStack a second each, as untyped damage, counted as the player's; at most the
    // cap of the parasol that made the hit (ParasolLevels.BurnCap: none at level 1, one more every 2 levels, 10 at level 20,
    // the user's, 2026-11-29), which the hit brings as its item level; every stack burning for Lifetime from the last
    // hit, which each new hit starts over. Until 2026-11-29 only
    // while no other living player was within 60 m (the user: "remove the solo-only restriction. The burn is always
    // applied"). No look of its own for now (the doc: "The game already has plenty of flames on screen").
    // It rides on the reflected hit as the hit's status effect (HitData.m_statusEffectHash), as the game's own weapons
    // put theirs: the game owning the attacker adds it, or starts it over (Character.RPC_Damage, SEMan), and tells it
    // who did it (StatusEffect.SetAttacker). So the twins, who refuse that hit (Bosses\Fight\TwinsRules), never burn from it
    internal static class ParasolBurn
    {
        private const float DamagePerStack = 10f;
        private const float Lifetime = 15f;
        internal const string Name = "SE_NhxSearingLight";
        internal static readonly int Hash = Name.GetStableHashCode();

        internal static void Add()
        {
            SE_NhxSearingLight burn = ScriptableObject.CreateInstance<SE_NhxSearingLight>();
            burn.name = Name;
            burn.m_name = "$se_nhx_searing";
            burn.m_tooltip = "$se_nhx_searing_tooltip";
            burn.m_ttl = Lifetime;
            burn.m_damagePerStack = DamagePerStack;
            burn.m_maxStacks = ParasolLevels.MaxStacks;
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(burn, false));
        }
    }

    // The burn, on the game owning what burns (status effects only run there: Character.CustomFixedUpdate). Its stacks
    // are counted here: the first hit adds it with one, each one after starts it over with one more (SEMan calls
    // ResetTime on it then); then the game gives it the hit's item level, its cap (SetLevel), which holds the stacks to it
    internal class SE_NhxSearingLight : StatusEffect
    {
        public float m_damagePerStack;
        // The most any parasol allows (ParasolLevels.MaxStacks)
        public int m_maxStacks;

        // Its stacks and when they end (network time, ticks), in what burns' ZDO, for every game's health bar over it
        // (SearingIndicator). The end too, so that what's left behind when its owner leaves (status effects stay with the
        // game that ran them) shows nothing once it's past
        internal static readonly int StacksKey = "nhx_searing_stacks".GetStableHashCode();
        internal static readonly int EndKey = "nhx_searing_end".GetStableHashCode();

        private const float TickInterval = 1f;
        private int m_stacks;

        internal int Stacks => m_stacks;
        private float m_tick;
        private ZDOID m_attacker = ZDOID.None;

        public override void Setup(Character character)
        {
            base.Setup(character);
            m_stacks = 1;
            m_tick = 0f;
            Publish();
        }

        public override void ResetTime()
        {
            base.ResetTime();
            m_stacks = Mathf.Min(Mathf.Max(1, m_maxStacks), m_stacks + 1);
            Publish();
        }

        // Right after Setup or ResetTime, with the hit's item level: the cap of the parasol that made it (at least 1, as
        // a hit carries the burn only with one)
        public override void SetLevel(int itemLevel, float skillLevel)
        {
            base.SetLevel(itemLevel, skillLevel);
            int cap = Mathf.Clamp(itemLevel, 1, Mathf.Max(1, m_maxStacks));
            if (m_stacks > cap)
            {
                m_stacks = cap;
                Publish();
            }
        }

        public override void Stop()
        {
            base.Stop();
            m_stacks = 0;
            Publish();
        }

        private void Publish()
        {
            ZNetView nview = m_character ? m_character.m_nview : null;
            if (!nview || !nview.IsValid() || !nview.IsOwner() || !ZNet.instance)
            {
                return;
            }
            ZDO zdo = nview.GetZDO();
            zdo.Set(StacksKey, m_stacks);
            zdo.Set(EndKey, ZNet.instance.GetTime().Ticks + System.TimeSpan.FromSeconds(Mathf.Max(0f, m_ttl - m_time)).Ticks);
        }

        // Kept as its ZDOID, so that a tick still counts as theirs while they're away
        public override void SetAttacker(Character attacker)
        {
            base.SetAttacker(attacker);
            if (attacker)
            {
                m_attacker = attacker.GetZDOID();
            }
        }

        public override void UpdateStatusEffect(float dt)
        {
            base.UpdateStatusEffect(dt);
            m_tick += dt;
            if (m_tick < TickInterval || !m_character || m_character.IsDead())
            {
                return;
            }
            m_tick -= TickInterval;
            // As the reflected hits: untyped, and marked, so that it's never reflected (on a channelling player in PvP)
            HitData hit = new HitData();
            hit.m_damage.m_damage = m_damagePerStack * m_stacks;
            hit.m_point = m_character.GetCenterPoint();
            hit.m_hitType = HitData.HitType.PlayerHit;
            hit.m_blockable = false;
            hit.m_dodgeable = false;
            hit.m_skillRaiseAmount = ParasolShield.ReflectedMark;
            hit.m_attacker = m_attacker;
            TankLog.BurnTick = true;
            try
            {
                m_character.Damage(hit);
            }
            finally
            {
                TankLog.BurnTick = false;
            }
        }
    }
}
