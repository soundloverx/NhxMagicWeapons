using System.Collections.Generic;
using NhxMagicWeapons.Weapons;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol.Effects
{
    // The tendrils' look: whips of light with petals (the Lightcaller tank design's "The look: whips of light"; the user,
    // 2026-11-29: "Is it possible to create a whip-like effect with light tendrils with petals on them? similar to the
    // vortex that swirls while blocking, but behaving like a whip and snapping on creature in a cone in front of the
    // player"; then "Yes, go ahead with the whip look"). Each tendril leaves the parasol's tip and cracks like a whip on
    // its enemy (ParasolWhip: a loop rolling along it, a wave running down it); it snaps on the enemy with the sigils'
    // flash and a burst of petals (the hit lands then: ParasolTendrils.Strike), then goes slack and fades, petals
    // drifting off it. It follows its enemy while it lives. A charged cast's are wider and brighter, with more petals.
    // Every game draws them from what the caster's game put in its player's ZDO (ParasolTendrils.Publish). Its numbers
    // are WhipLook's, tried in game with a command (nhx_lash) and on a preview page until the user picked them, then
    // kept (2026-11-29: "The whip looks good as it is, we can leave it"; the command and the first look, a path bowing
    // sideways, were removed then). The cast keeps the Staff of Embers' thrust (the
    // user, 2026-11-29, after nhx_lashanim, a command for trying the game's other attack animations, failed to change it:
    // "we can keep the default animation"; it was removed).
    internal static class WhipLook
    {
        // Each segment of light in the cast makes the whip this much wider and brighter, with this many more petals in
        // its burst
        internal const float SegmentWidth = 0.2f;
        internal const float SegmentBurst = 4f;
        // A wave swings no farther than this, however long the whip
        internal const float MaxWave = 0.6f;

        // Name, what it is, its first value, and the values it may take. The first values are the user's picks of
        // 2026-11-29 (unroll 0.6, curl 0.1, lift 0.3, waves 2, wavespeed 0.3, petalsize 0.5, petallife 0.7, and wave 0.5, lowered to 0.04 for the whip's loop to show; the
        // rest kept), then the whip's own motion (the user, with a drawing of a whip cracking: "can we replicate the motion
        // of an actual whip?"), and the user's picks for it, made on the preview page (2026-11-29: unroll 0.2, windup 0.2,
        // rise 6, curl 0.24, wave 0.02, waves 1, wavespeed 3, sag 0.1; https://claude.ai/artifact/1ShsqbiRoGoWSR8RsDdNXd)
        internal static readonly (string name, string help, float first, float min, float max)[] Numbers =
        {
            ("unroll", "seconds from the cast to the snap (the hit lands then)", 0.2f, 0.05f, 3f),
            ("windup", "share of that spent raising it up and behind", 0.2f, 0f, 0.9f),
            ("windlength", "how long it is raised behind, in meters", 5f, 0.5f, 30f),
            ("loop", "the rolling loop's size (its radius) in meters, shrinking as it goes", 0.8f, 0f, 5f),
            ("rise", "how steeply what's behind the loop rises, in degrees", 6f, -90f, 90f),
            ("accel", "how the loop speeds up toward the tip (1: steady, higher: snappier)", 2f, 0.5f, 5f),
            ("fade", "seconds it takes to go slack and fade after the snap", 0.45f, 0.02f, 5f),
            ("curl", "how far the loop leans to the side, a share of a right angle ", 0.24f, -2f, 2f),
            ("lift", "how high its front part arches, a share of its length", 0.3f, -2f, 2f),
            ("wave", "how far its waves swing, a share of its length (0.6 m at most)", 0.02f, 0f, 2f),
            ("waves", "how many waves along it", 1f, 0f, 20f),
            ("wavespeed", "waves running down it a second", 3f, -20f, 20f),
            ("width", "its core's width at the parasol, in meters", 0.07f, 0.005f, 1f),
            ("sheath", "its glow's width, times the core's", 3.5f, 0f, 20f),
            ("sag", "how far it droops as it fades, a share of its length", 0.1f, -2f, 2f),
            ("petals", "petals shed a meter of its length as it unrolls", 4f, 0f, 100f),
            ("burst", "petals bursting where it snaps", 12f, 0f, 200f),
            ("petalsize", "a petal's size in meters", 0.3f, 0.005f, 2f),
            ("petallife", "seconds a petal lasts", 0.5f, 0.05f, 10f),
        };

        private static readonly Dictionary<string, float> s_values = new Dictionary<string, float>();

        static WhipLook()
        {
            Reset();
        }

        // When the hits land after the cast (ParasolTendrils)
        internal static float Unroll => Get("unroll");

        internal static void Reset()
        {
            foreach ((string name, string _, float first, float _, float _) in Numbers)
            {
                s_values[name] = first;
            }
        }

        internal static float Get(string name)
        {
            return s_values.TryGetValue(name, out float value) ? value : 0f;
        }

        internal static bool Set(string name, float value)
        {
            foreach ((string known, string _, float _, float min, float max) in Numbers)
            {
                if (known == name)
                {
                    s_values[name] = Mathf.Clamp(value, min, max);
                    return true;
                }
            }
            return false;
        }
    }

    // The cast's sound (the user, 2026-11-30: "can the whip play the sound "parasol-whip.ogg" when it's being cast?"; the
    // file is theirs, in the project's Sounds\, which the DLL carries and Bosses\Audio\TwinsVoices loads): once a cast, on
    // every game, where the parasol's tip is as the whips leave it. It sounds like the tendrils' hit flash (its sound's
    // distances and the game's mixer group, so the game's volume settings reach it), a little higher or lower each time,
    // as the game's own sounds
    internal static class WhipSound
    {
        private const string ClipName = "parasol-whip";
        private const float Volume = 1f;
        private const float PitchSpread = 0.05f;
        // Without the flash's sound to copy: heard this far, full up to MinDistance
        private const float MinDistance = 2f;
        private const float MaxDistance = 40f;

        private static AudioSource s_template;
        private static bool s_looked;

        internal static void Play(Vector3 at)
        {
            AudioClip clip = Bosses.TwinsVoices.Clip(ClipName);
            if (!clip)
            {
                return;
            }
            GameObject go = new GameObject("NhxWhipSound");
            go.transform.position = at;
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = MinDistance;
            source.maxDistance = MaxDistance;
            AudioSource template = Template();
            if (template)
            {
                source.outputAudioMixerGroup = template.outputAudioMixerGroup;
                source.rolloffMode = template.rolloffMode;
                source.minDistance = template.minDistance;
                source.maxDistance = template.maxDistance;
                source.spread = template.spread;
                if (template.rolloffMode == AudioRolloffMode.Custom)
                {
                    source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, template.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
                }
            }
            source.clip = clip;
            source.volume = Volume;
            source.pitch = Random.Range(1f - PitchSpread, 1f + PitchSpread);
            source.Play();
            Object.Destroy(go, clip.length / source.pitch + 0.1f);
        }

        // The tendrils' hit flash's sound (its prefab, routed to the game's mixer by AudioRouting)
        private static AudioSource Template()
        {
            if (!s_looked && ParasolTendrils.HitFlash)
            {
                s_looked = true;
                s_template = ParasolTendrils.HitFlash.GetComponentInChildren<AudioSource>(true);
            }
            return s_template;
        }
    }

    // A player's tendrils, on every game: a whip for each, from what the caster's game put in the player's ZDO
    internal class ParasolLashWhips : MonoBehaviour
    {
        private Player m_player;
        private ZNetView m_nview;
        private int m_seen = -1;
        private GameObject m_item;
        private Transform m_model;
        private Vector3 m_tip;

        private void Awake()
        {
            m_player = GetComponent<Player>();
            m_nview = GetComponent<ZNetView>();
        }

        private void Update()
        {
            if (!m_nview || !m_nview.IsValid() || (ZNet.instance && ZNet.instance.IsDedicated()))
            {
                return;
            }
            ZDO zdo = m_nview.GetZDO();
            int lashes = zdo.GetInt(ParasolTendrils.LashKey);
            if (m_seen < 0 || lashes == m_seen)
            {
                m_seen = lashes;
                return;
            }
            m_seen = lashes;
            int count = Mathf.Min(zdo.GetInt(ParasolTendrils.LashCountKey), ParasolTendrils.LashEndKeys.Length);
            bool hit = zdo.GetBool(ParasolTendrils.LashHitKey);
            int segments = zdo.GetInt(ParasolTendrils.LashSegmentsKey);
            Vector3 from = Origin();
            // One for the cast, however many whips
            WhipSound.Play(from);
            // Each one bows to its own side, alternating, so that several fan out
            float first = Random.value < 0.5f ? 1f : -1f;
            for (int i = 0; i < count; i++)
            {
                Character target = null;
                if (hit)
                {
                    ZDOID id = zdo.GetZDOID(ParasolTendrils.LashTargetKeys[i]);
                    GameObject found = id.IsNone() || !ZNetScene.instance ? null : ZNetScene.instance.FindInstance(id);
                    target = found ? found.GetComponent<Character>() : null;
                }
                Vector3 end = zdo.GetVec3(ParasolTendrils.LashEndKeys[i], from);
                ParasolWhip.Cast(this, target, end, hit, segments, i % 2 == 0 ? first : -first);
            }
        }

        // The tip of the parasol in their hands on this game (the user, 2026-11-29: "connect the tip of the parasol to the
        // target"; the middle of its canopy before), or their chest. Its shaft runs along its model's z through the
        // model's origin, in the hand (Tools\fold_parasol.py), so the tip is the end of the model farthest from it
        internal Vector3 Origin()
        {
            VisEquipment equipment = m_player ? m_player.m_visEquipment : null;
            GameObject item = equipment ? equipment.m_rightItemInstance : null;
            if (item != m_item)
            {
                m_item = item;
                MeshFilter model = item ? item.GetComponentInChildren<MeshFilter>(true) : null;
                m_model = model && model.sharedMesh ? model.transform : null;
                if (m_model)
                {
                    Bounds bounds = model.sharedMesh.bounds;
                    m_tip = new Vector3(0f, 0f, Mathf.Abs(bounds.max.z) >= Mathf.Abs(bounds.min.z) ? bounds.max.z : bounds.min.z);
                }
            }
            return m_model ? m_model.TransformPoint(m_tip) : m_player ? m_player.GetCenterPoint() + m_player.transform.forward * 0.4f : transform.position;
        }
    }

    // One tendril. Its motion (style 1) is a whip's crack (the user's drawing: raised up behind, a loop rolling forward
    // from the hand, then straight out, cracking at the tip): it first grows out of the parasol up and back over the
    // player, as a whip raised behind; then a loop forms at the parasol and rolls along it toward the enemy, faster and
    // faster, shrinking as it goes, the part ahead of it lying straight toward the enemy and the part behind it still up
    // and back, getting shorter (and the whip longer, to reach the enemy); when the loop reaches the tip, the whip lies
    // straight out and cracks on the enemy.
    internal class ParasolWhip : MonoBehaviour
    {
        private const int Points = 48;
        private const string FlashMaterialEffect = "fx_stormcaller_staff_shock_DO";
        private const string FlashMaterialChild = "Flash";
        private static readonly Color CoreColor = new Color(1f, 0.97f, 0.9f, 1f);
        private static readonly Color SheathColor = new Color(1f, 0.8f, 0.45f, 0.55f);
        // At the snap, the tip flares this much wider for this long
        private const float SnapFlare = 0.6f;
        private const float SnapTime = 0.08f;
        // What's behind the loop droops this much (meters, for each square meter of its length from the loop)
        private const float Droop = 0.03f;
        private static Material s_core;
        private static Material s_sheath;
        private static ParticleSystem s_petals;

        private ParasolLashWhips m_owner;
        private Character m_target;
        private Vector3 m_end;
        private bool m_hit;
        private int m_segments;
        private float m_side;
        private float m_phase;
        private float m_time;
        private bool m_snapped;
        private LineRenderer m_coreLine;
        private LineRenderer m_sheathLine;
        private readonly Vector3[] m_points = new Vector3[Points];
        // What WhipLook said as it was cast
        private float m_unroll, m_windup, m_windLength, m_loop, m_rise, m_accel, m_fade, m_curl, m_lift;
        private float m_wave, m_waves, m_waveSpeed, m_width, m_sheathWidth, m_sag, m_petalsPerMeter, m_burst;

        internal static void Cast(ParasolLashWhips owner, Character target, Vector3 end, bool hit, int segments, float side)
        {
            GameObject go = new GameObject("NhxParasolWhip");
            ParasolWhip whip = go.AddComponent<ParasolWhip>();
            whip.m_owner = owner;
            whip.m_target = target;
            whip.m_end = end;
            whip.m_hit = hit;
            whip.m_segments = Mathf.Max(0, segments);
            whip.m_side = side;
            whip.m_phase = Random.Range(0f, Mathf.PI * 2f);
            whip.Begin();
        }

        private void Begin()
        {
            float strength = 1f + WhipLook.SegmentWidth * m_segments;
            m_unroll = WhipLook.Get("unroll");
            m_windup = WhipLook.Get("windup");
            m_windLength = WhipLook.Get("windlength");
            m_loop = WhipLook.Get("loop");
            m_rise = WhipLook.Get("rise");
            m_accel = WhipLook.Get("accel");
            m_fade = WhipLook.Get("fade");
            m_curl = WhipLook.Get("curl");
            m_lift = WhipLook.Get("lift");
            m_wave = WhipLook.Get("wave");
            m_waves = WhipLook.Get("waves");
            m_waveSpeed = WhipLook.Get("wavespeed");
            m_width = WhipLook.Get("width") * strength;
            m_sheathWidth = WhipLook.Get("sheath");
            m_sag = WhipLook.Get("sag");
            m_petalsPerMeter = WhipLook.Get("petals");
            m_burst = WhipLook.Get("burst") + WhipLook.SegmentBurst * m_segments;
            Materials();
            m_sheathLine = Line("Sheath", s_sheath);
            m_coreLine = Line("Core", s_core);
            m_coreLine.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 0.6f), new Keyframe(1f, 0.25f));
            m_sheathLine.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.45f));
            Draw(0f, 0f);
        }

        private static void Materials()
        {
            if (s_core)
            {
                return;
            }
            s_core = LineMaterials.Copy(FlashMaterialEffect, FlashMaterialChild);
            s_core.SetColor("_TintColor", new Color(0.75f, 0.75f, 0.75f, 0.75f));
            s_core.mainTexture = LineMaterials.Band("nhx_whip_core", across => 1f - across * across * across * across);
            s_sheath = LineMaterials.Additive(s_core);
            s_sheath.mainTexture = LineMaterials.Band("nhx_whip_sheath", across => (1f - across) * (1f - across));
        }

        private LineRenderer Line(string name, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.positionCount = Points;
            line.numCapVertices = 3;
            line.numCornerVertices = 2;
            line.textureMode = LineTextureMode.Stretch;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private void Update()
        {
            m_time += Time.deltaTime;
            if (m_time >= m_unroll + m_fade)
            {
                Destroy(gameObject);
                return;
            }
            Draw(m_time, Time.deltaTime);
        }

        private void Draw(float time, float dt)
        {
            if (m_target && !m_target.IsDead())
            {
                m_end = m_target.GetCenterPoint();
            }
            Vector3 from = m_owner ? m_owner.Origin() : transform.position;
            Vector3 to = m_end;
            Vector3 span = to - from;
            float length = Mathf.Max(0.01f, span.magnitude);
            Vector3 dir = span / length;
            // Up, square to the whip, leaning to its side by curl
            Vector3 up = Vector3.up - dir * Vector3.Dot(Vector3.up, dir);
            up = up.sqrMagnitude > 0.0001f ? up.normalized : Vector3.Cross(dir, Vector3.right).normalized;
            Vector3 side = Vector3.Cross(dir, up);
            float fade = time < m_unroll ? 0f : (time - m_unroll) / m_fade;

            Roll(time, from, dir, length, Quaternion.AngleAxis(m_side * m_curl * 90f, dir) * up, fade);
            m_coreLine.SetPositions(m_points);
            m_sheathLine.SetPositions(m_points);

            float flare = time >= m_unroll && time < m_unroll + SnapTime ? 1f + SnapFlare * (1f - (time - m_unroll) / SnapTime) : 1f;
            float left = 1f - fade;
            float bright = Mathf.Min(1f, 0.85f + 0.05f * m_segments);
            Color core = CoreColor;
            core.a = left * bright;
            Color sheath = SheathColor;
            sheath.a = SheathColor.a * left * bright;
            m_coreLine.startColor = core;
            m_coreLine.endColor = core;
            m_sheathLine.startColor = sheath;
            m_sheathLine.endColor = sheath;
            m_coreLine.widthMultiplier = m_width * flare * (0.3f + 0.7f * left);
            m_sheathLine.widthMultiplier = m_width * m_sheathWidth * flare * (0.3f + 0.7f * left);

            if (time < m_unroll)
            {
                Shed(length * m_petalsPerMeter * dt / m_unroll, side);
            }
            if (!m_snapped && time >= m_unroll)
            {
                m_snapped = true;
                Snap(to, dir);
            }
        }

        // The whip's crack, its points along its length
        private void Roll(float time, Vector3 from, Vector3 dir, float length, Vector3 up, float fade)
        {
            float rise = m_rise * Mathf.Deg2Rad;
            Vector3 back = (-dir * Mathf.Cos(rise) + up * Mathf.Sin(rise)).normalized;
            float windLength = Mathf.Min(length, m_windLength);
            float windTime = m_unroll * m_windup;
            // How long it is now, how far along it the loop is, how big the loop is, and how much of it shows
            float total;
            float fold;
            float radius;
            float shown;
            if (time < windTime)
            {
                // Raised up and behind, growing out of the parasol
                float grow = time / windTime;
                total = windLength;
                fold = 0f;
                radius = m_loop;
                shown = total * (1f - (1f - grow) * (1f - grow));
            }
            else if (time < m_unroll)
            {
                // The loop rolling toward the tip, faster and faster
                float roll = Mathf.Pow((time - windTime) / Mathf.Max(0.0001f, m_unroll - windTime), m_accel);
                total = Mathf.Lerp(windLength, length, roll);
                fold = total * roll;
                radius = m_loop * (1f - roll);
                shown = total;
            }
            else
            {
                total = length;
                fold = length;
                radius = 0f;
                shown = length;
            }
            radius = Mathf.Clamp(radius, 0f, Mathf.Max(0f, (total - fold) / Mathf.PI));
            float loopLength = Mathf.PI * radius;
            Vector3 top = from + dir * fold + up * (2f * radius);
            float arch = m_lift * 0.25f * fold * (1f - fade);
            float amplitude = Mathf.Min(m_wave * length, WhipLook.MaxWave) * (1f - fade);
            Vector3 side = Vector3.Cross(dir, up);
            for (int i = 0; i < Points; i++)
            {
                float s = shown * i / (Points - 1f);
                Vector3 point;
                if (s <= fold)
                {
                    // Ahead of the loop: straight toward the enemy, arching a little
                    point = from + dir * s + up * (arch * Mathf.Sin(Mathf.PI * s / Mathf.Max(0.0001f, fold)));
                }
                else if (s <= fold + loopLength)
                {
                    // The loop: from below, forward and over, to above
                    float turn = (s - fold) / Mathf.Max(0.0001f, radius);
                    point = from + dir * (fold + radius * Mathf.Sin(turn)) + up * (radius * (1f - Mathf.Cos(turn)));
                }
                else
                {
                    // Behind it: up and back, drooping
                    float behind = s - fold - loopLength;
                    point = top + back * behind - up * (Droop * behind * behind);
                }
                // Slack after the snap
                point += Vector3.down * (m_sag * length * fade * Mathf.Sin(Mathf.PI * Mathf.Clamp01(s / length)));
                // The wave, running down it, pinned at both ends
                float envelope = Mathf.Sin(Mathf.PI * Mathf.Clamp01(s / Mathf.Max(0.0001f, total)));
                float angle = 2f * Mathf.PI * (m_waves * s / Mathf.Max(0.0001f, total) - m_waveSpeed * time) + m_phase;
                point += (side * Mathf.Sin(angle) + up * (0.5f * Mathf.Cos(angle))) * (amplitude * envelope);
                m_points[i] = point;
            }
        }

        // Petals off its far half as it moves: `count` this frame, on average
        private void Shed(float count, Vector3 side)
        {
            int petals = Mathf.FloorToInt(count + Random.value);
            for (int i = 0; i < petals; i++)
            {
                Vector3 at = m_points[Random.Range(Points / 2, Points)];
                Emit(at, side * Random.Range(-0.6f, 0.6f) + Random.insideUnitSphere * 0.4f + Vector3.up * 0.2f);
            }
        }

        // Where it snaps: the flash on an enemy, and a burst of petals
        private void Snap(Vector3 at, Vector3 dir)
        {
            if (m_hit && ParasolTendrils.HitFlash)
            {
                Instantiate(ParasolTendrils.HitFlash, at, Quaternion.identity);
            }
            int count = Mathf.RoundToInt(m_burst);
            for (int i = 0; i < count; i++)
            {
                Emit(at, (Random.onUnitSphere + dir * 0.5f) * Random.Range(1f, 2.5f));
            }
        }

        private static void Emit(Vector3 at, Vector3 velocity)
        {
            ParticleSystem petals = Petals();
            if (!petals)
            {
                return;
            }
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = at,
                velocity = velocity,
                startSize = WhipLook.Get("petalsize") * Random.Range(0.7f, 1.3f),
                startLifetime = WhipLook.Get("petallife") * Random.Range(0.7f, 1.3f),
                rotation = Random.Range(0f, 360f),
                applyShapeToPosition = false,
            };
            petals.Emit(emit, 1);
        }

        // One petal emitter for every whip on this game: a copy of the parasol's own drifting petals (white and gold,
        // ParasolLook), emitting only what the whips ask, in the world
        private static ParticleSystem Petals()
        {
            if (s_petals)
            {
                return s_petals;
            }
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(ParasolChannel.ItemPrefab) : null;
            Transform source = prefab ? prefab.transform.Find(ParasolLook.Petals) : null;
            if (!source || !source.GetComponent<ParticleSystem>())
            {
                return null;
            }
            GameObject go = Instantiate(source.gameObject);
            go.SetActive(true);
            go.name = "NhxWhipPetals";
            go.transform.SetParent(null, false);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (Transform child in go.transform)
            {
                Destroy(child.gameObject);
            }
            ParticleSystem petals = go.GetComponent<ParticleSystem>();
            petals.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = petals.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.maxParticles = 1000;
            main.gravityModifier = 0.08f;
            ParticleSystem.EmissionModule emission = petals.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = petals.shape;
            shape.enabled = false;
            // The vortex's swirl would turn them around the world's middle
            ParticleSystem.VelocityOverLifetimeModule velocity = petals.velocityOverLifetime;
            velocity.enabled = false;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = petals.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.6f;
            limit.dampen = 0.08f;
            ParticleSystem.ForceOverLifetimeModule force = petals.forceOverLifetime;
            force.enabled = false;
            ParticleSystem.InheritVelocityModule inherit = petals.inheritVelocity;
            inherit.enabled = false;
            ParticleSystem.SubEmittersModule sub = petals.subEmitters;
            sub.enabled = false;
            petals.Play();
            s_petals = petals;
            return s_petals;
        }
    }
}
