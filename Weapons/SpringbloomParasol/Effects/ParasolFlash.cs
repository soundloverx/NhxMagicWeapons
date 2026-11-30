using System.Collections.Generic;
using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol.Effects
{
    // The red flash on a channelling player when a hit with an attacker lands (the Lightcaller tank design's "Feedback
    // on you": "a red rim of light flashes around you on each hit you take while channelling", rebuilt from scratch, as
    // the legendary looks' rim test was never committed). It's the game's own blood glow: the swirling red shell Valheim
    // draws around its blood weapons (shader Unlit/WeaponGlow: the mesh pushed out along its normals by _VertPush, with
    // curling noise), put on every mesh of the armor the player wears for a moment as one more material, the way the
    // game puts it on the Berzerkr axe's skinned mesh, and faded out. All on the GPU: the armor's meshes aren't readable,
    // so nothing of them is read. Each game draws it on its own copy of the player, from the hits its ZDO counts
    // (ParasolChannel.Flash).
    // Only the armor (helmet, chest, legs, shoulders): not what's in hand or on the back (the user, 2026-11-28: "We can
    // exclude the umbrella from the flash"), nor the body, hair and beard, whose materials the game copies every frame
    // (VisEquipment.UpdateColors asks the body's Renderer.materials, which makes the renderer its own copy of each). On
    // the body that kept a copy of the glow for good, frozen as it was copied, which Stop didn't know to take off: on the
    // body's last submesh, the hair-coloured parts of the face, pushed out as far as the first flash had it, "a floating
    // red 'shield' in front of my character at all times" (the user, 2026-11-28). Stop takes off any copy now, by name.
    // The user's picks (2026-11-28, tried in the game with a console command since removed: "I landed on
    // nhx_parasolflash 4 0.4 0.0003")
    // Petal Step's glow as the player appears (PetalStepLook) is another one, in the parasol's white and gold: its own
    // name, colour, brightness and time
    internal class ParasolFlash
    {
        // Where the glow comes from: the blood variants' glow material (the Berzerkr axe's, made for a skinned mesh)
        private static readonly string[] Sources = { "AxeBerzerkrBlood", "SwordNiedhoggBlood" };
        private const string SourceMaterial = "BloodGlow";
        private const string FlashName = "NhxParasolFlash";

        // Times the glow's own dark red (0.42, 0, 0.01), the seconds it fades over, and how far out the shell is pushed
        // (in each mesh's own units)
        private const float Brightness = 4f;
        private const float FadeTime = 0.4f;
        private const float Push = 0.0003f;

        private static readonly int s_colorId = Shader.PropertyToID("_Color");
        private static readonly int s_pushId = Shader.PropertyToID("_VertPush");
        private static Material s_template;
        private static bool s_looked;

        private readonly Character m_character;
        // Its material's name (what Stop takes off), its colour instead of the glow's own, how bright and how long
        private readonly string m_name;
        private readonly Color? m_tint;
        internal float m_brightness = Brightness;
        internal float m_fadeTime = FadeTime;
        // This player's copy of the glow, faded by itself, and the renderers it's on
        private Material m_material;
        private Color m_color;
        private readonly List<Renderer> m_renderers = new List<Renderer>();
        // Since the last hit, or below 0 when not flashing
        private float m_age = -1f;

        internal ParasolFlash(Character character) : this(character, FlashName, null)
        {
        }

        internal ParasolFlash(Character character, string name, Color? tint)
        {
            m_character = character;
            m_name = name;
            m_tint = tint;
        }

        // A hit: from full again, on the armor the player shows now
        internal void Start()
        {
            if (!Template())
            {
                return;
            }
            if (m_age < 0f)
            {
                Attach();
            }
            m_age = 0f;
            Show();
        }

        internal void Update(float dt)
        {
            if (m_age < 0f)
            {
                return;
            }
            m_age += dt;
            if (m_age >= m_fadeTime)
            {
                Stop();
                return;
            }
            Show();
        }

        // Off the meshes, with any copy something made of it
        internal void Stop()
        {
            foreach (Renderer renderer in m_renderers)
            {
                if (!renderer)
                {
                    continue;
                }
                Material[] materials = renderer.sharedMaterials;
                List<Material> kept = new List<Material>(materials.Length);
                foreach (Material material in materials)
                {
                    if (!material || !material.name.StartsWith(m_name))
                    {
                        kept.Add(material);
                    }
                }
                if (kept.Count != materials.Length)
                {
                    renderer.sharedMaterials = kept.ToArray();
                }
            }
            m_renderers.Clear();
            m_age = -1f;
        }

        // For good, as its player goes (ParasolChannel.OnDestroy): off the meshes, and its copy of the glow freed, which
        // Unity would otherwise keep for as long as the game runs
        internal void Free()
        {
            Stop();
            if (m_material)
            {
                Object.Destroy(m_material);
                m_material = null;
            }
        }

        private void Show()
        {
            float left = 1f - Mathf.Clamp01(m_age / Mathf.Max(0.01f, m_fadeTime));
            Color color = m_color * (m_brightness * left);
            color.a = m_color.a * left;
            m_material.SetColor(s_colorId, color);
        }

        private void Attach()
        {
            if (!m_material)
            {
                m_material = new Material(s_template) { name = m_name };
                m_material.SetFloat(s_pushId, Push);
                m_color = s_template.GetColor(s_colorId);
                if (m_tint.HasValue)
                {
                    float alpha = m_color.a;
                    m_color = m_tint.Value;
                    m_color.a = alpha;
                }
            }
            m_renderers.Clear();
            VisEquipment equipment = m_character is Humanoid humanoid ? humanoid.m_visEquipment : null;
            if (!equipment)
            {
                return;
            }
            Add(equipment.m_helmetItemInstance);
            Add(equipment.m_chestItemInstances);
            Add(equipment.m_legItemInstances);
            Add(equipment.m_shoulderItemInstances);
        }

        private void Add(List<GameObject> pieces)
        {
            if (pieces == null)
            {
                return;
            }
            foreach (GameObject piece in pieces)
            {
                Add(piece);
            }
        }

        // Its meshes, not its particles, lines or trails
        private void Add(GameObject piece)
        {
            if (!piece)
            {
                return;
            }
            foreach (Renderer renderer in piece.GetComponentsInChildren<Renderer>())
            {
                if (!(renderer is SkinnedMeshRenderer || renderer is MeshRenderer) || !renderer.enabled || m_renderers.Contains(renderer))
                {
                    continue;
                }
                Material[] materials = renderer.sharedMaterials;
                Material[] withFlash = new Material[materials.Length + 1];
                materials.CopyTo(withFlash, 0);
                withFlash[materials.Length] = m_material;
                renderer.sharedMaterials = withFlash;
                m_renderers.Add(renderer);
            }
        }

        // Found once, in the game's items
        private static bool Template()
        {
            if (s_template)
            {
                return true;
            }
            if (s_looked || !ObjectDB.instance)
            {
                return false;
            }
            s_looked = true;
            foreach (string name in Sources)
            {
                GameObject item = ObjectDB.instance.GetItemPrefab(name);
                if (!item)
                {
                    continue;
                }
                foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
                {
                    foreach (Material material in renderer.sharedMaterials)
                    {
                        if (material && material.name.Contains(SourceMaterial) && material.HasProperty(s_pushId) && material.HasProperty(s_colorId))
                        {
                            s_template = material;
                            return true;
                        }
                    }
                }
            }
            Plugin.Log.LogWarning($"None of {string.Join(", ", Sources)} has its blood glow: the Springbloom Parasol's channel doesn't flash when hit.");
            return false;
        }
    }
}
