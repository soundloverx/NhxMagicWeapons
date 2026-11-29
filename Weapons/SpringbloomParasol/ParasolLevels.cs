using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // How the Springbloom Parasol grows with its level, all its numbers here to tweak (the user's design, 2026-11-29:
    // "having them start at worst values and evolve up to the current values at level 10"; for the burn, "keep the maximum
    // of 10 stacks, unlocked at level 20, gaining 1 per 2 levels. 0 stacks at level 1, the only damage will be the
    // reflect and whip"; for the whip, "Let it grow with the parasol's level", +40 a segment at level 1 to +80 at 20).
    // Each value moves in even steps from level 1 to its last level, then stays there; the Forge of Potential takes the
    // parasol past its table levels (Ms317Items). By the level of the parasol in the player's hand, read on their own game
    // as a hit lands on them or as they cast; the burn's cap travels on the hit to the game running the enemy (ParasolBurn)
    internal static class ParasolLevels
    {
        // The item's durability, rising by DurabilityPerLevel for each level above 1, and its last level at the Galdr Table
        // (Parasol), which started as Northern Vengeance's, the game's North staff (moved here from LightcallerArmor,
        // 2026-11-30). The higher MaxLevel, the lower the table level it's crafted at, as each upgrade asks one more
        // (Ms317Items.StationFor: max level 4 is crafted at table level 2, 5 at 1). Past it, the Forge of Potential refines
        // it with a Bloodgold idol each time, with no end (Ms317Items.WeaponIdol)
        internal const float Durability = 400f;
        internal const float DurabilityPerLevel = 50f;
        internal const int MaxLevel = 4;

        // The eitr a hit taken while channelling costs for each 1% of max health it would have taken (ParasolShield)
        private const float EitrPerPercentAt1 = 1.5f;
        private const float EitrPerPercentLast = 1f;
        private const int EitrPerPercentLevel = 10;

        // The share of each such hit sent back to its attacker (ParasolShield)
        private const float ReflectedAt1 = 0.25f;
        private const float ReflectedLast = 0.5f;
        private const int ReflectedLevel = 10;

        // The most stacks of Searing Light the parasol's hits can build on an enemy (ParasolBurn): one more every
        // LevelsPerStack levels, none at level 1, up to MaxStacks (at level 20). None: its hits don't burn at all
        private const int LevelsPerStack = 2;
        internal const int MaxStacks = 10;

        // What each segment of light adds to a tendril's damage, on top of its tap's (ParasolTendrils)
        private const float SegmentDamageAt1 = 40f;
        private const float SegmentDamageLast = 80f;
        private const int SegmentDamageLevel = 20;

        // The level of the parasol in their hand (1 without one)
        internal static int Level(Humanoid humanoid)
        {
            ItemDrop.ItemData weapon = humanoid ? humanoid.GetCurrentWeapon() : null;
            return weapon != null && weapon.m_shared.m_name == ParasolChannel.ItemName ? Mathf.Max(1, weapon.m_quality) : 1;
        }

        internal static float EitrPerPercent(int level)
        {
            return Ramp(EitrPerPercentAt1, EitrPerPercentLast, EitrPerPercentLevel, level);
        }

        internal static float Reflected(int level)
        {
            return Ramp(ReflectedAt1, ReflectedLast, ReflectedLevel, level);
        }

        internal static int BurnCap(int level)
        {
            return Mathf.Clamp(level / LevelsPerStack, 0, MaxStacks);
        }

        internal static float SegmentDamage(int level)
        {
            return Ramp(SegmentDamageAt1, SegmentDamageLast, SegmentDamageLevel, level);
        }

        // At1 at level 1, Last from lastLevel on, in even steps between
        private static float Ramp(float at1, float last, int lastLevel, int level)
        {
            return lastLevel <= 1 ? last : Mathf.Lerp(at1, last, (level - 1f) / (lastLevel - 1f));
        }
    }
}
