using System.Collections.Generic;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol.Effects
{
    // Petal Step's look (PetalStep; the user, 2026-11-30: "it's instant, the teleport leaving behind a cloud of petals
    // which dissipate outwards", then, of the stream offered, "let's do that instead, I think it's better than what I was
    // thinking"). On every game, from what the player's game put in its player's ZDO:
    // - the player is hidden at once, and petals in the shape of their body, as it stands, take their place (PetalStream);
    // - a share of them stays behind and spreads out, fading, where they were; the rest stream to where they went,
    //   leaving one after another, twisting around their way, swelling and arcing up halfway, a few falling off on the
    //   way, and come together in the shape of their body there;
    // - once that's whole, the player appears among them with a white and gold glow (ParasolFlash's, on their armor) and
    //   the tendrils' flash (ParasolTendrils.HitFlash: its sparkles and sound; the user, 2026-11-30: "I don't like the
    //   expanding sphere of light at the destination, it looks out of place", so its shockwave went, then from the
    //   whip's too), and the petals spread out and fade.
    // Its numbers are StepLook's.
    internal static class StepLook
    {
        // The user's picks (2026-11-30, tried in game with a command since removed, nhx_petalstep): "petals = 400, size =
        // 0.1, travel = 0.18, stagger = 0.06, hold = 0.1, linger = 0.5, shed = 0.15, fade = 0.5, spread = 2, swirl = 1,
        // bulge = 0.6, arc = 1, flash = 1.5, flashtime = 0.35"
        // Petals making up the body, and a petal's size (meters)
        internal const int Petals = 400;
        internal const float Size = 0.1f;
        // Seconds each petal takes from where the player was to where they are, between the first petals leaving and the
        // last, and the body of petals is whole before the player appears in it
        internal const float Travel = 0.18f;
        internal const float Stagger = 0.06f;
        internal const float Hold = 0.1f;
        // Petals left behind where the player was, as a share of the body's; share of the streaming petals falling off on
        // the way
        internal const float Linger = 0.5f;
        internal const float Shed = 0.15f;
        // Seconds the petals take to spread out and fade, and how fast they spread (meters a second)
        internal const float Fade = 0.5f;
        internal const float Spread = 2f;
        // Whole turns the stream twists around its way (so that it ends as the body is), how much wider it swells halfway
        // (a share of the body's width), and how high it arcs halfway (meters)
        internal const int Swirl = 1;
        internal const float Bulge = 0.6f;
        internal const float Arc = 1f;
        // How bright the player glows as they appear, and the seconds it fades over
        internal const float Flash = 1.5f;
        internal const float FlashTime = 0.35f;
    }

    // A player's steps, on every game: each one's petals (PetalStream), and the player hidden until they appear
    internal class PetalStepLook : MonoBehaviour
    {
        private const string FlashName = "NhxPetalStepFlash";
        private static readonly Color FlashColor = new Color(1f, 0.88f, 0.62f);

        private Player m_player;
        private ZNetView m_nview;
        private int m_seen = -1;
        // When they appear, or below 0 when they aren't hidden; and what was hidden
        private float m_appearAt = -1f;
        private readonly List<Renderer> m_hidden = new List<Renderer>();
        private ParasolFlash m_flash;

        private void Awake()
        {
            m_player = GetComponent<Player>();
            m_nview = GetComponent<ZNetView>();
            m_flash = new ParasolFlash(m_player, FlashName, FlashColor);
        }

        private void OnDestroy()
        {
            Show();
            m_flash.Free();
        }

        private void Update()
        {
            if (!m_nview || !m_nview.IsValid() || (ZNet.instance && ZNet.instance.IsDedicated()))
            {
                return;
            }
            ZDO zdo = m_nview.GetZDO();
            int steps = zdo.GetInt(PetalStep.StepKey);
            if (m_seen >= 0 && steps != m_seen)
            {
                Begin(zdo);
            }
            m_seen = steps;
            if (m_appearAt >= 0f && Time.time >= m_appearAt)
            {
                Appear();
            }
            m_flash.Update(Time.deltaTime);
        }

        private void Begin(ZDO zdo)
        {
            Vector3 to = zdo.GetVec3(PetalStep.ToKey, transform.position);
            Vector3 from = zdo.GetVec3(PetalStep.FromKey, to);
            Quaternion facing = Quaternion.Euler(0f, zdo.GetFloat(PetalStep.YawKey, transform.eulerAngles.y), 0f);
            float appear = PetalStream.Create(m_player, from, to, facing);
            if (appear <= 0f)
            {
                return;
            }
            Hide();
            m_appearAt = Mathf.Max(m_appearAt, Time.time + appear);
        }

        // Everything of the player that shows: their body, armor, cape, what they hold or carry on the back, its effects
        private void Hide()
        {
            Transform visual = m_player.m_visual ? m_player.m_visual.transform : transform;
            foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>())
            {
                if (renderer.enabled && !m_hidden.Contains(renderer))
                {
                    renderer.enabled = false;
                    m_hidden.Add(renderer);
                }
            }
        }

        private void Appear()
        {
            m_appearAt = -1f;
            if (!Show())
            {
                return;
            }
            if (StepLook.Flash > 0f)
            {
                m_flash.m_brightness = StepLook.Flash;
                m_flash.m_fadeTime = StepLook.FlashTime;
                m_flash.Start();
            }
            if (ParasolTendrils.HitFlash)
            {
                Instantiate(ParasolTendrils.HitFlash, m_player.GetCenterPoint(), Quaternion.identity);
            }
        }

        // What Hide hid, back (what's gone since, as gear changed, stays gone): whether there was any
        private bool Show()
        {
            bool any = m_hidden.Count > 0;
            foreach (Renderer renderer in m_hidden)
            {
                if (renderer)
                {
                    renderer.enabled = true;
                }
            }
            m_hidden.Clear();
            return any;
        }
    }

    // One step's petals, in a particle system of their own (a copy of the parasol's drifting petals, in its white and
    // gold: ParasolLook) whose particles are all placed here every frame, none moved by the system
    internal class PetalStream : MonoBehaviour
    {
        // The body's parts, from bone to bone, and how thick (meters, from its middle line to its surface); the head goes
        // up from its bone, along the neck, by HeadLength
        private static readonly (HumanBodyBones from, HumanBodyBones to, float radius)[] Limbs =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Chest, 0.15f),
            (HumanBodyBones.Chest, HumanBodyBones.Neck, 0.17f),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, 0.08f),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.07f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.06f),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.07f),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.06f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.09f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.07f),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.09f),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.07f),
        };
        private const float HeadLength = 0.24f;
        private const float HeadRadius = 0.11f;
        // Without the bones: a body this tall and thick
        private const float FallbackHeight = 1.8f;
        private const float FallbackRadius = 0.22f;
        // Spreading petals slow down this much (a second) and fall this fast (meters a second, each second)
        private const float Drag = 4f;
        private const float Fall = 1f;
        // Petals falling off along the way keep this share of the stream's speed
        private const float ShedCarry = 0.08f;

        private struct Petal
        {
            // Where it is on the body, in the player's frame (from their feet)
            internal Vector3 m_point;
            // When it leaves, and the share of the way at which it falls off (above 1: it doesn't)
            internal float m_delay;
            internal float m_shedAt;
            // Spreading out: since when, from where, how fast
            internal bool m_drifting;
            internal float m_driftStart;
            internal Vector3 m_driftFrom;
            internal Vector3 m_driftVelocity;
            internal float m_size;
            internal Vector3 m_rotation;
            internal Vector3 m_spin;
            internal Color32 m_color;
        }

        private static GameObject s_template;
        private static bool s_warned;

        private Character m_player;
        private Vector3 m_from;
        private Quaternion m_fromFacing;
        // Where the body is now: the player's, followed (another game's copy of them catches up with the step over a few
        // frames, and they may move on), or where it was last
        private Vector3 m_to;
        private Quaternion m_toFacing;
        // The body's middle, in its frame
        private Vector3 m_middle;
        private Petal[] m_petals;
        private ParticleSystem.Particle[] m_particles;
        private ParticleSystem m_system;
        private bool m_rotation3D;
        private float m_time;
        private float m_appear;

        // On every game, as a step begins: its petals, and when the player appears among them (0: there are no petals to
        // show, so they aren't hidden)
        internal static float Create(Player player, Vector3 from, Vector3 to, Quaternion fromFacing)
        {
            GameObject template = Template();
            if (!template || !player)
            {
                return 0f;
            }
            GameObject go = Instantiate(template);
            go.name = "NhxPetalStream";
            PetalStream stream = go.AddComponent<PetalStream>();
            float appear = stream.Begin(player, from, to, fromFacing);
            go.SetActive(true);
            stream.m_system.Play();
            stream.Place();
            return appear;
        }

        private float Begin(Player player, Vector3 from, Vector3 to, Quaternion fromFacing)
        {
            m_system = GetComponent<ParticleSystem>();
            m_player = player;
            m_from = from;
            m_fromFacing = fromFacing;
            m_to = to;
            m_toFacing = player.transform.rotation;
            m_appear = StepLook.Stagger + StepLook.Travel + StepLook.Hold;

            int body = StepLook.Petals;
            int behind = Mathf.RoundToInt(body * StepLook.Linger);
            List<Vector3> points = Shape(player, body + behind);
            m_middle = Vector3.zero;
            foreach (Vector3 point in points)
            {
                m_middle += point;
            }
            m_middle /= Mathf.Max(1, points.Count);

            ParticleSystem.MainModule main = m_system.main;
            main.maxParticles = Mathf.Max(main.maxParticles, points.Count);
            m_rotation3D = main.startRotation3D;
            Vector3 way = Way();
            m_petals = new Petal[points.Count];
            m_particles = new ParticleSystem.Particle[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                Petal petal = new Petal
                {
                    m_point = points[i],
                    m_size = StepLook.Size * Random.Range(0.7f, 1.3f),
                    m_rotation = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                    m_spin = Random.insideUnitSphere * 360f,
                    m_color = PetalColor(main.startColor),
                    m_shedAt = 2f,
                };
                if (i >= body)
                {
                    // Left behind: spreading out from the start
                    Vector3 at = m_from + m_fromFacing * petal.m_point;
                    Drift(ref petal, 0f, at, Outward(at, m_from + m_fromFacing * m_middle) * StepLook.Spread * Random.Range(0.6f, 1.2f));
                }
                else
                {
                    // The front of the body leaves first, give or take
                    float front = Vector3.Dot(m_fromFacing * (petal.m_point - m_middle), way);
                    petal.m_delay = StepLook.Stagger * Mathf.Clamp01(0.5f - front * 1.5f + Random.Range(-0.3f, 0.3f));
                    if (Random.value < StepLook.Shed)
                    {
                        petal.m_shedAt = Random.Range(0.15f, 0.85f);
                    }
                }
                m_petals[i] = petal;
                m_particles[i] = new ParticleSystem.Particle
                {
                    randomSeed = (uint)Random.Range(1, int.MaxValue),
                    startLifetime = 1f,
                    remainingLifetime = 1f,
                    velocity = Vector3.zero,
                };
            }
            return m_appear;
        }

        private void LateUpdate()
        {
            m_time += Time.deltaTime;
            if (m_time > m_appear + StepLook.Fade + 0.1f)
            {
                Destroy(gameObject);
                return;
            }
            Place();
        }

        // Every petal where it is now
        private void Place()
        {
            if (m_player && !m_player.IsDead())
            {
                m_to = m_player.transform.position;
                m_toFacing = m_player.transform.rotation;
            }
            Vector3 way = Way();
            float speed = Vector3.Distance(m_from, m_to) / StepLook.Travel;
            for (int i = 0; i < m_petals.Length; i++)
            {
                Petal petal = m_petals[i];
                if (!petal.m_drifting)
                {
                    float share = Mathf.Clamp01((m_time - petal.m_delay) / StepLook.Travel);
                    if (share >= petal.m_shedAt)
                    {
                        Vector3 at = Streaming(petal, petal.m_shedAt, way, out Vector3 middle);
                        Drift(ref petal, m_time, at, Outward(at, middle) * StepLook.Spread * Random.Range(0.4f, 1f) + way * speed * ShedCarry);
                    }
                    else if (m_time >= m_appear)
                    {
                        Vector3 at = Streaming(petal, 1f, way, out Vector3 middle);
                        Drift(ref petal, m_time, at, Outward(at, middle) * StepLook.Spread * Random.Range(0.6f, 1.2f));
                    }
                }

                float alpha = 1f;
                float grow = 1f;
                Vector3 position;
                if (petal.m_drifting)
                {
                    float age = m_time - petal.m_driftStart;
                    float faded = Mathf.Clamp01(age / StepLook.Fade);
                    alpha = 1f - faded * faded * (3f - 2f * faded);
                    grow = 1f + 0.3f * faded;
                    position = petal.m_driftFrom + petal.m_driftVelocity * ((1f - Mathf.Exp(-Drag * age)) / Drag) + Vector3.down * (0.5f * Fall * age * age);
                }
                else
                {
                    float share = Mathf.Clamp01((m_time - petal.m_delay) / StepLook.Travel);
                    position = Streaming(petal, share, way, out _);
                }
                m_petals[i] = petal;

                ParticleSystem.Particle particle = m_particles[i];
                particle.position = position;
                particle.velocity = Vector3.zero;
                particle.remainingLifetime = 1f;
                particle.startSize = alpha > 0f ? petal.m_size * grow : 0f;
                Color32 color = petal.m_color;
                color.a = (byte)Mathf.RoundToInt(color.a * alpha);
                particle.startColor = color;
                if (m_rotation3D)
                {
                    particle.rotation3D = petal.m_rotation + petal.m_spin * m_time;
                }
                else
                {
                    particle.rotation = petal.m_rotation.z + petal.m_spin.z * m_time;
                }
                m_particles[i] = particle;
            }
            m_system.SetParticles(m_particles, m_particles.Length);
        }

        // A streaming petal `share` of the way along (eased: slow to leave and to arrive), and the body's middle there.
        // The body turns from how the player faced to how they face, the stream twists around the way (whole turns, so it
        // ends as the body is), swells and arcs up halfway
        private Vector3 Streaming(Petal petal, float share, Vector3 way, out Vector3 middle)
        {
            float eased = share * share * (3f - 2f * share);
            float halfway = Mathf.Sin(Mathf.PI * share);
            Quaternion facing = Quaternion.Slerp(m_fromFacing, m_toFacing, eased);
            middle = Vector3.Lerp(m_from + m_fromFacing * m_middle, m_to + m_toFacing * m_middle, eased) + Vector3.up * (StepLook.Arc * halfway);
            Vector3 offset = facing * (petal.m_point - m_middle) * (1f + StepLook.Bulge * halfway);
            if (StepLook.Swirl != 0)
            {
                offset = Quaternion.AngleAxis(360f * StepLook.Swirl * eased, way) * offset;
            }
            return middle + offset;
        }

        // Which way the step goes, level
        private Vector3 Way()
        {
            Vector3 way = m_to - m_from;
            way.y = 0f;
            return way.sqrMagnitude > 0.0001f ? way.normalized : m_toFacing * Vector3.forward;
        }

        // Away from the body's middle line (up through `middle`), a little up, a little anywhere
        private static Vector3 Outward(Vector3 at, Vector3 middle)
        {
            Vector3 out_ = at - middle;
            out_.y *= 0.3f;
            out_ = out_.sqrMagnitude > 0.0001f ? out_.normalized : Random.onUnitSphere;
            return (out_ + Random.insideUnitSphere * 0.5f + Vector3.up * 0.2f).normalized;
        }

        private static void Drift(ref Petal petal, float time, Vector3 from, Vector3 velocity)
        {
            petal.m_drifting = true;
            petal.m_driftStart = time;
            petal.m_driftFrom = from;
            petal.m_driftVelocity = velocity;
        }

        // `count` points on the player's body as it stands now, in their frame: on the surface of its parts, each part
        // getting its share by its size (length times thickness), from the bones as the animation has them
        private static List<Vector3> Shape(Character player, int count)
        {
            List<Vector3> points = new List<Vector3>(count);
            Animator animator = player.m_animator;
            List<(Vector3 from, Vector3 to, float radius)> parts = new List<(Vector3, Vector3, float)>();
            if (animator && animator.isHuman)
            {
                foreach ((HumanBodyBones from, HumanBodyBones to, float radius) in Limbs)
                {
                    Transform a = Bone(animator, from);
                    Transform b = Bone(animator, to);
                    if (a && b && a != b)
                    {
                        parts.Add((a.position, b.position, radius));
                    }
                }
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform neck = Bone(animator, HumanBodyBones.Neck);
                if (head)
                {
                    Vector3 up = neck && neck != head ? (head.position - neck.position).normalized : Vector3.up;
                    parts.Add((head.position, head.position + up * HeadLength, HeadRadius));
                }
            }
            Transform frame = player.transform;
            if (parts.Count == 0)
            {
                // A plain body: a standing column
                for (int i = 0; i < count; i++)
                {
                    float angle = Random.Range(0f, Mathf.PI * 2f);
                    float radius = FallbackRadius * Random.Range(0.75f, 1.05f);
                    points.Add(new Vector3(Mathf.Cos(angle) * radius, Random.Range(0.1f, FallbackHeight), Mathf.Sin(angle) * radius));
                }
                return points;
            }
            float total = 0f;
            float[] weights = new float[parts.Count];
            for (int i = 0; i < parts.Count; i++)
            {
                weights[i] = Vector3.Distance(parts[i].from, parts[i].to) * parts[i].radius;
                total += weights[i];
            }
            for (int n = 0; n < count; n++)
            {
                float pick = Random.value * total;
                int i = 0;
                while (i < parts.Count - 1 && pick > weights[i])
                {
                    pick -= weights[i];
                    i++;
                }
                (Vector3 from, Vector3 to, float radius) part = parts[i];
                Vector3 axis = part.to - part.from;
                Vector3 across = Vector3.Cross(axis, Mathf.Abs(Vector3.Dot(axis.normalized, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up).normalized;
                Vector3 around = Quaternion.AngleAxis(Random.Range(0f, 360f), axis) * across;
                Vector3 world = part.from + axis * Random.value + around * (part.radius * Random.Range(0.75f, 1.05f));
                points.Add(frame.InverseTransformPoint(world));
            }
            return points;
        }

        // A bone, or the one the game's body has instead (some bones are optional to a humanoid)
        private static Transform Bone(Animator animator, HumanBodyBones bone)
        {
            Transform found = animator.GetBoneTransform(bone);
            if (found)
            {
                return found;
            }
            switch (bone)
            {
                case HumanBodyBones.Chest:
                    return animator.GetBoneTransform(HumanBodyBones.Spine);
                case HumanBodyBones.Neck:
                    return animator.GetBoneTransform(HumanBodyBones.Head);
                default:
                    return null;
            }
        }

        // A petal's colour as the parasol's start them (ParasolLook: between two)
        private static Color32 PetalColor(ParticleSystem.MinMaxGradient colors)
        {
            float pick = Random.value;
            switch (colors.mode)
            {
                case ParticleSystemGradientMode.TwoColors:
                    return Color.Lerp(colors.colorMin, colors.colorMax, pick);
                case ParticleSystemGradientMode.Gradient:
                case ParticleSystemGradientMode.RandomColor:
                    return colors.gradient != null ? colors.gradient.Evaluate(pick) : Color.white;
                case ParticleSystemGradientMode.TwoGradients:
                    return colors.gradientMin != null && colors.gradientMax != null
                        ? Color.Lerp(colors.gradientMin.Evaluate(pick), colors.gradientMax.Evaluate(pick), Random.value) : Color.white;
                default:
                    return colors.color;
            }
        }

        // Made once a world: a copy of the parasol's drifting petals, hidden, with nothing of its own moving or emitting
        // them, colouring, sizing or turning them over their life
        private static GameObject Template()
        {
            if (s_template)
            {
                return s_template;
            }
            GameObject prefab = ObjectDB.instance ? ObjectDB.instance.GetItemPrefab(ParasolChannel.ItemPrefab) : null;
            Transform source = prefab ? prefab.transform.Find(ParasolLook.Petals) : null;
            if (!source || !source.GetComponent<ParticleSystem>())
            {
                if (!s_warned)
                {
                    s_warned = true;
                    Plugin.Log.LogWarning($"The Springbloom Parasol has no {ParasolLook.Petals}: Petal Step shows no petals.");
                }
                return null;
            }
            GameObject go = Instantiate(source.gameObject);
            go.SetActive(false);
            go.name = "NhxPetalStreamTemplate";
            go.transform.SetParent(null, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            for (int i = go.transform.childCount - 1; i >= 0; i--)
            {
                DestroyImmediate(go.transform.GetChild(i).gameObject);
            }
            ParticleSystem system = go.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.gravityModifier = 0f;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;
            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = false;
            ParticleSystem.LimitVelocityOverLifetimeModule limit = system.limitVelocityOverLifetime;
            limit.enabled = false;
            ParticleSystem.ForceOverLifetimeModule force = system.forceOverLifetime;
            force.enabled = false;
            ParticleSystem.InheritVelocityModule inherit = system.inheritVelocity;
            inherit.enabled = false;
            ParticleSystem.SubEmittersModule sub = system.subEmitters;
            sub.enabled = false;
            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = system.colorOverLifetime;
            colorOverLifetime.enabled = false;
            ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = system.sizeOverLifetime;
            sizeOverLifetime.enabled = false;
            ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = system.rotationOverLifetime;
            rotationOverLifetime.enabled = false;
            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = false;
            ParticleSystem.CollisionModule collision = system.collision;
            collision.enabled = false;
            ParticleSystem.TrailModule trails = system.trails;
            trails.enabled = false;
            ParticleSystem.LightsModule lights = system.lights;
            lights.enabled = false;
            ParticleSystem.ExternalForcesModule external = system.externalForces;
            external.enabled = false;
            ParticleSystem.ColorBySpeedModule colorBySpeed = system.colorBySpeed;
            colorBySpeed.enabled = false;
            ParticleSystem.SizeBySpeedModule sizeBySpeed = system.sizeBySpeed;
            sizeBySpeed.enabled = false;
            ParticleSystem.RotationBySpeedModule rotationBySpeed = system.rotationBySpeed;
            rotationBySpeed.enabled = false;
            // Stretched by their speed, or turned along it, petals standing still (as the system has them: placed, not
            // moving) wouldn't show
            ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
            if (renderer && renderer.renderMode == ParticleSystemRenderMode.Stretch)
            {
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
            }
            if (renderer && renderer.alignment == ParticleSystemRenderSpace.Velocity)
            {
                renderer.alignment = ParticleSystemRenderSpace.View;
            }
            s_template = go;
            return s_template;
        }
    }
}
