using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol
{
    // The Springbloom Parasol's secondary attack with the Lightcaller set: Stored Light spent on healing sigils (the
    // Lightcaller tank design's step 5, the user, 2026-11-28: "go ahead with step 5"; the doc's "Secondary attack: the
    // sigils"). Instead of Magic Supremacy's petal buff.
    // - The cast: the parasol's own shield cast (its animation, staff_shield, and its burst), the burst without its
    //   camera shake. It needs a full segment of light (SegmentLight) to start (ParasolChannel.CheckSet), and costs
    //   nothing else: no eitr, no stamina (the doc's open question, its suggestion: "only the light").
    // - As it goes off (Attack.OnAttackTrigger), every full segment of light goes, a bolt for each, and what's left of a
    //   segment stays. They fly out of the burst all around, each its own way, landing BoltMinDistance to BoltMaxDistance
    //   away on flat ground (the doc's suggestion), wherever they come down: a ledge, a roof.
    // - Where each lands, a sigil. The first player who steps in is healed SigilHeal at once, and it goes, as the Candle
    //   of Vital Light's do. A channelling player wastes it: it goes and heals nothing. It lasts SigilLifetime if no one
    //   comes.
    // - All five segments at once (a full bar): each sigil also gives RadianceHeal over RadianceTime (SE_NhxRadiance),
    //   which a second one restarts rather than adds to.
    // The bolt and the sigil are our own copies of the Candle of Vital Light's, which is gone from the mod (2026-11-29) but
    // whose bolt, sigil, flash and heal stay in our bundle for these (Tools\slim_bundle.py); its sigil's flash and the
    // burst are Magic Supremacy's, from that bundle
    [HarmonyPatch]
    internal static class ParasolSigils
    {
        internal const float SegmentLight = 20f;
        private const int FullBar = 5;
        private const float SigilHeal = 70f;
        private const float SigilLifetime = 120f;
        private const float RadianceHeal = 300f;
        private const float RadianceTime = 10f;
        private const float BoltMinDistance = 4f;
        private const float BoltMaxDistance = 10f;
        // How fast the bolts fall (m/s²; the Candle's 2 is nearly straight at its 20 m/s), so they arc out and down in
        // a second or so; each launched at 45°, and up to BoltSpread degrees off an even share of the circle
        private const float BoltGravity = 10f;
        private const float BoltSpread = 20f;
        // From about the parasol's top as it's raised
        private const float BoltRise = 0.8f;

        private const string BoltSource = "projectile_lightcaller_staff_sigil_DO";
        private const string SigilSource = "aoe_lightcaller_staff_sigil_DO";
        private const string SigilFlash = "fx_lightcaller_staff_sigil_hit_DO";
        private const string BurstSource = "fx_windcaller_staff_shield_start_DO";
        private const string RadianceLook = "SE_LightcallerHeal_DO";
        internal const string RadianceName = "SE_NhxRadiance";

        private static GameObject s_bolt;
        private static GameObject s_sigil;
        private static string s_castAnimation;

        // On the parasol's item (ParasolChannel.Add), with its own shield attack, Magic Supremacy's main one
        internal static void Add(ItemDrop.ItemData.SharedData shared, Attack shield)
        {
            s_bolt = CreateBolt();
            s_sigil = CreateSigil();
            AddRadiance();
            Attack cast = shield.Clone();
            cast.m_attackType = Attack.AttackType.None;
            cast.m_attackProjectile = null;
            cast.m_attackEitr = 0f;
            cast.m_attackStamina = 0f;
            cast.m_attackHealth = 0f;
            cast.m_attackHealthPercentage = 0f;
            cast.m_startEffect = WithoutShake(shield.m_startEffect);
            s_castAnimation = cast.m_attackAnimation;
            shared.m_secondaryAttack = cast;
        }

        // The cast's effects, its burst our copy without the camera shake
        private static EffectList WithoutShake(EffectList effects)
        {
            GameObject burst = Plugin.Assets317.LoadAsset<GameObject>(BurstSource);
            GameObject quiet = null;
            if (burst)
            {
                quiet = PrefabManager.Instance.CreateClonedPrefab("NhxParasolBurst", burst);
                foreach (CamShaker shaker in quiet.GetComponentsInChildren<CamShaker>(true))
                {
                    Object.DestroyImmediate(shaker);
                }
                PrefabManager.Instance.AddPrefab(quiet);
                AudioRouting.Add(quiet);
            }
            EffectList list = new EffectList();
            EffectList.EffectData[] from = effects != null ? effects.m_effectPrefabs : new EffectList.EffectData[0];
            list.m_effectPrefabs = new EffectList.EffectData[from.Length];
            for (int i = 0; i < from.Length; i++)
            {
                EffectList.EffectData data = from[i];
                list.m_effectPrefabs[i] = new EffectList.EffectData
                {
                    m_prefab = burst && data.m_prefab == burst ? quiet : data.m_prefab,
                    m_enabled = data.m_enabled,
                    m_variant = data.m_variant,
                    m_attach = data.m_attach,
                    m_follow = data.m_follow,
                    m_inheritParentRotation = data.m_inheritParentRotation,
                    m_inheritParentScale = data.m_inheritParentScale,
                    m_multiplyParentVisualScale = data.m_multiplyParentVisualScale,
                    m_randomRotation = data.m_randomRotation,
                    m_scale = data.m_scale,
                    m_childTransform = data.m_childTransform,
                };
            }
            return list;
        }

        // The Candle's bolt, falling faster, quiet when it lands (no noise for the creatures around), and spawning
        // nothing itself: the sigil is spawned where it lands (Cast)
        private static GameObject CreateBolt()
        {
            GameObject source = Plugin.Assets317.LoadAsset<GameObject>(BoltSource);
            if (!source)
            {
                Plugin.Log.LogWarning($"{BoltSource} isn't in the asset bundle: the Springbloom Parasol casts no sigils.");
                return null;
            }
            GameObject bolt = PrefabManager.Instance.CreateClonedPrefab("NhxParasolBolt", source);
            Projectile projectile = bolt.GetComponent<Projectile>();
            projectile.m_spawnOnHit = null;
            projectile.m_gravity = BoltGravity;
            projectile.m_hitNoise = 0f;
            PrefabManager.Instance.AddPrefab(bolt);
            AudioRouting.Add(bolt);
            return bolt;
        }

        // The Candle's sigil, as it looks, with this one's rules instead of its area effect, and without its camera shake
        // as it appears
        private static GameObject CreateSigil()
        {
            GameObject source = Plugin.Assets317.LoadAsset<GameObject>(SigilSource);
            if (!source)
            {
                Plugin.Log.LogWarning($"{SigilSource} isn't in the asset bundle: the Springbloom Parasol casts no sigils.");
                return null;
            }
            GameObject sigil = PrefabManager.Instance.CreateClonedPrefab("NhxParasolSigil", source);
            Object.DestroyImmediate(sigil.GetComponent<Aoe>());
            foreach (CamShaker shaker in sigil.GetComponentsInChildren<CamShaker>(true))
            {
                Object.DestroyImmediate(shaker);
            }
            ParasolSigil rules = sigil.AddComponent<ParasolSigil>();
            rules.m_heal = SigilHeal;
            rules.m_lifetime = SigilLifetime;
            rules.m_radiance = RadianceName.GetStableHashCode();
            rules.m_flash = Plugin.Assets317.LoadAsset<GameObject>(SigilFlash);
            PrefabManager.Instance.AddPrefab(sigil);
            AudioRouting.Add(sigil);
            return sigil;
        }

        // The full bar's heal over time, looking like the Candle's own (its icon and swirl), without its arms-raised
        // animation
        private static void AddRadiance()
        {
            StatusEffect look = Plugin.Assets317.LoadAsset<StatusEffect>(RadianceLook);
            SE_NhxRadiance radiance = ScriptableObject.CreateInstance<SE_NhxRadiance>();
            radiance.name = RadianceName;
            radiance.m_name = "$se_nhx_radiance";
            radiance.m_tooltip = "$se_nhx_radiance_tooltip";
            radiance.m_icon = look ? look.m_icon : null;
            radiance.m_startEffects = look ? look.m_startEffects : new EffectList();
            radiance.m_ttl = RadianceTime;
            radiance.m_healthOverTime = RadianceHeal;
            radiance.m_healthOverTimeDuration = RadianceTime;
            radiance.m_healthOverTimeInterval = 1f;
            ItemManager.Instance.AddStatusEffect(new CustomStatusEffect(radiance, false));
        }

        internal static bool IsCast(Attack attack)
        {
            return attack != null && attack.m_attackType == Attack.AttackType.None && attack.m_attackAnimation == s_castAnimation
                && attack.m_weapon != null && attack.m_weapon.m_shared.m_name == ParasolChannel.ItemName;
        }

        // On the caster's game, as the cast goes off
        [HarmonyPostfix, HarmonyPatch(typeof(Attack), nameof(Attack.OnAttackTrigger))]
        private static void Cast(Attack __instance)
        {
            if (!IsCast(__instance) || !(__instance.m_character is Player player) || player != Player.m_localPlayer || player.IsStaggering())
            {
                return;
            }
            int bolts = ParasolChannel.SpendSegments(player, SegmentLight);
            TankLog.Cast(player, bolts, bolts * SegmentLight);
            if (bolts <= 0 || !s_bolt || !s_sigil)
            {
                return;
            }
            bool full = bolts >= FullBar;
            Vector3 from = player.GetCenterPoint() + Vector3.up * BoltRise;
            float start = Random.Range(0f, 360f);
            for (int i = 0; i < bolts; i++)
            {
                float angle = start + 360f * i / bolts + Random.Range(-BoltSpread, BoltSpread);
                float distance = Random.Range(BoltMinDistance, BoltMaxDistance);
                // At 45°, on flat ground, a bolt lands distance away at speed √(distance × gravity)
                Vector3 out45 = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 1f, 1f).normalized;
                Vector3 velocity = out45 * Mathf.Sqrt(distance * BoltGravity);
                GameObject bolt = Object.Instantiate(s_bolt, from, Quaternion.LookRotation(velocity));
                Projectile projectile = bolt.GetComponent<Projectile>();
                projectile.Setup(player, velocity, 0f, new HitData(), null, null);
                projectile.m_onHit = (collider, point, water) => Land(point, full);
            }
        }

        private static void Land(Vector3 point, bool full)
        {
            GameObject sigil = Object.Instantiate(s_sigil, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            sigil.GetComponent<ParasolSigil>().SetFull(full);
        }
    }

    // A sigil where a bolt landed, on the game that owns it (the caster's, unless they leave): the first living player
    // to step in takes it
    internal class ParasolSigil : MonoBehaviour
    {
        // Within this far of its middle across the ground, and this far above or below it
        private const float Reach = 1f;
        private const float Height = 1.5f;
        private const float CheckEvery = 0.1f;
        private static readonly int s_fullKey = "nhx_sigil_full".GetStableHashCode();
        // When it first ran (network time, ticks), so that its lifetime goes on counting from there when another game
        // takes it over, or when someone comes back to one left behind
        private static readonly int s_bornKey = "nhx_sigil_born".GetStableHashCode();

        public float m_heal;
        public float m_lifetime;
        public int m_radiance;
        public GameObject m_flash;

        private ZNetView m_nview;
        private float m_check;

        private void Awake()
        {
            m_nview = GetComponent<ZNetView>();
        }

        internal void SetFull(bool full)
        {
            if (m_nview && m_nview.IsValid())
            {
                m_nview.GetZDO().Set(s_fullKey, full);
            }
        }

        private void Update()
        {
            if (!m_nview || !m_nview.IsValid() || !m_nview.IsOwner())
            {
                return;
            }
            if (Age() >= m_lifetime)
            {
                ZNetScene.instance.Destroy(gameObject);
                return;
            }
            m_check -= Time.deltaTime;
            if (m_check > 0f)
            {
                return;
            }
            m_check = CheckEvery;
            Vector3 here = transform.position;
            foreach (Player player in Player.GetAllPlayers())
            {
                if (!player || player.IsDead())
                {
                    continue;
                }
                Vector3 offset = player.transform.position - here;
                if (Mathf.Abs(offset.y) > Height || new Vector2(offset.x, offset.z).sqrMagnitude > Reach * Reach)
                {
                    continue;
                }
                Take(player);
                return;
            }
        }

        // Seconds since it first ran, on whichever game
        private float Age()
        {
            ZDO zdo = m_nview.GetZDO();
            long now = ZNet.instance.GetTime().Ticks;
            long born = zdo.GetLong(s_bornKey);
            if (born == 0L)
            {
                zdo.Set(s_bornKey, now);
                return 0f;
            }
            return (float)System.TimeSpan.FromTicks(now - born).TotalSeconds;
        }

        // Healed, unless channelling: then it's wasted
        private void Take(Player player)
        {
            if (!ParasolChannel.IsChannelling(player))
            {
                // Named for the tank log, when the sigil's game is the player's
                TankLog.HealSource = "sigil";
                try
                {
                    player.Heal(m_heal);
                }
                finally
                {
                    TankLog.HealSource = null;
                }
                if (m_nview.GetZDO().GetBool(s_fullKey))
                {
                    player.GetSEMan().AddStatusEffect(m_radiance, resetTime: true);
                }
            }
            else
            {
                TankLog.SigilWasted(player, m_heal);
            }
            if (m_flash)
            {
                Instantiate(m_flash, transform.position, Quaternion.identity);
            }
            ZNetScene.instance.Destroy(gameObject);
        }
    }

    // The full bar's heal over time. Taken again while it runs, it starts over: the game's own heals over time keep the
    // ticks they have left when their time is reset (SE_Stats.Setup counts them once), so a second sigil would only
    // have stretched the first one's (the doc: "a second sigil gives its 70 and restarts the 300 over 10 s")
    internal class SE_NhxRadiance : SE_Stats
    {
        public override void ResetTime()
        {
            base.ResetTime();
            if (m_healthOverTimeInterval > 0f)
            {
                m_healthOverTimeTicks = m_healthOverTimeDuration / m_healthOverTimeInterval;
                m_healthOverTimeTimer = 0f;
            }
        }
    }
}
