using HarmonyLib;
using UnityEngine;

namespace NhxMagicWeapons.Armor.Lightcaller
{
    // What Magic Supremacy's code does for the Lightcaller set taken from it (Common\Ms317Items), which its prefab can't do
    // alone: its aura heals friends only. A component put on the prefab it changes (LightcallerArmor.FixAura), so it
    // touches nothing else. Sanguine Concord's and the Candle of Vital Light's went with them (the user, 2026-11-29).

    // The Lightcaller set's aura (aura_lightcaller_set_DO, its set bonus's start effect: an Aoe putting its heal on those in
    // reach, as often and as much as Armor\Lightcaller\LightcallerArmor says) heals friends only: players, tames, and
    // what players summon (tamed, or of the game's PlayerSpawned faction). Not enemies, nor the Dvergr or the training
    // dummies (the Lightcaller tank design's step 6; the user, 2026-11-28: "I want the aura to apply to any friendly
    // units: players, tames, summoned creatures (player owned)"). Not its wearer either: the game's aura skips what
    // it's attached to (Aoe.OnHit, m_hitParent). Its prefab asks only for friends, but against its owner
    // (Aoe.ShouldHit), which Magic Supremacy's code gives it (PrefabOwnerBinder) and ours doesn't: with none, it healed
    // everyone in reach, enemies too.
    // Not who's channelling the Springbloom Parasol, whose own game refuses every heal (ParasolShield.NoHeal)
    public class FriendlyAura : MonoBehaviour
    {
        // On the game that runs the aura (its owner's, the wearer's), for each collider in reach
        [HarmonyPatch(typeof(Aoe), nameof(Aoe.ShouldHit))]
        private static class ShouldHit
        {
            private static bool Prefix(Aoe __instance, Collider collider, ref bool __result)
            {
                if (!__instance.GetComponent<FriendlyAura>())
                {
                    return true;
                }
                GameObject hit = collider ? Projectile.FindHitObject(collider) : null;
                Character character = hit ? hit.GetComponent<Character>() : null;
                __result = character && IsFriend(character);
                return false;
            }
        }

        internal static bool IsFriend(Character character)
        {
            return character.IsPlayer() || character.IsTamed() || character.GetFaction() == Character.Faction.PlayerSpawned;
        }
    }
}
