using UnityEngine;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol.Effects
{
    // The Springbloom Parasol in the Lightcaller set's white and gold (the user, 2026-11-28: "Can we also play with the
    // color of the flowers on the parasol and the petals floating around it? Maybe we can make them fit the outfit a bit
    // better"), instead of Magic Supremacy's pink cherry blossoms and teal leaves:
    // - the canopy's flowers glow warm white, their leaves, branches and centres and the ring of dots gold: its glow map
    //   recoloured (Tools\recolor_parasol.py), on a copy of its material;
    // - the petals drifting around it while it's held are warm white glowing soft gold, and the leaves gold: their
    //   pictures greyed by the same tool, and coloured here, on copies of their materials, and through their start
    //   colours (Magic Supremacy picks each between teal and pink; their colours over lifetime are white).
    // On the parasol's prefab before its look on the back is copied from it (Parasol.AddBackLook), so that the closed
    // parasol is the same
    internal static class ParasolLook
    {
        private const string Resource = "springbloom_parasol";
        private const string Glow = "StaffWindcallerBuff_02_E_HD";
        private const string Petal = "Petal_DO";
        private const string Leaf = "pngtree-tea-leaf-png-png-image_10117348";
        internal const string Petals = "attach/equiped/VortexLeft (1)";
        private const string Leaves = "attach/equiped/VortexLeft (2)";

        // Each particle's colour picked between the two; the material's tint over it, and its glow
        private static readonly Color PetalLight = new Color(1f, 0.98f, 0.92f);
        private static readonly Color PetalWarm = new Color(1f, 0.88f, 0.62f);
        private static readonly Color PetalTint = new Color(1f, 0.96f, 0.88f);
        private static readonly Color PetalGlow = new Color(1f, 0.88f, 0.6f);
        private static readonly Color LeafLight = new Color(1f, 0.86f, 0.42f);
        private static readonly Color LeafDeep = new Color(0.9f, 0.7f, 0.28f);
        private static readonly Color LeafTint = new Color(1f, 0.86f, 0.45f);
        private static readonly Color LeafGlow = new Color(0.9f, 0.7f, 0.3f);

        private static readonly int s_emissionMap = Shader.PropertyToID("_EmissionMap");
        private static readonly int s_mainTex = Shader.PropertyToID("_MainTex");
        private static readonly int s_tintColor = Shader.PropertyToID("_TintColor");
        private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");

        internal static void Apply(GameObject prefab)
        {
            RecoloredTextures recolored = RecoloredTextures.Load(Resource, "_nhxlight", "the Springbloom Parasol keeps its pink and teal");
            Transform attach = prefab.transform.Find("attach");
            if (recolored == null || !attach)
            {
                return;
            }
            if (recolored.Textures.TryGetValue(Glow, out Texture2D glow))
            {
                foreach (Renderer renderer in attach.GetComponentsInChildren<Renderer>(true))
                {
                    Recanopy(renderer, glow);
                }
            }
            recolored.Textures.TryGetValue(Petal, out Texture2D petal);
            recolored.Textures.TryGetValue(Leaf, out Texture2D leaf);
            Particles(prefab, Petals, petal, PetalLight, PetalWarm, PetalTint, PetalGlow);
            Particles(prefab, Leaves, leaf, LeafLight, LeafDeep, LeafTint, LeafGlow);
        }

        // The materials glowing through the canopy's glow map, copies with the recoloured one
        private static void Recanopy(Renderer renderer, Texture2D glow)
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                Texture map = material && material.HasProperty(s_emissionMap) ? material.GetTexture(s_emissionMap) : null;
                if (map && map.name == Glow)
                {
                    materials[i] = new Material(material) { name = material.name + "_nhxlight" };
                    materials[i].SetTexture(s_emissionMap, glow);
                    changed = true;
                }
            }
            if (changed)
            {
                renderer.sharedMaterials = materials;
            }
        }

        private static void Particles(GameObject prefab, string path, Texture2D picture, Color one, Color other, Color tint, Color glow)
        {
            Transform found = prefab.transform.Find(path);
            ParticleSystem particles = found ? found.GetComponent<ParticleSystem>() : null;
            ParticleSystemRenderer renderer = found ? found.GetComponent<ParticleSystemRenderer>() : null;
            if (!particles || !renderer || !renderer.sharedMaterial)
            {
                Plugin.Log.LogWarning($"The Springbloom Parasol has no {path} as expected: its colours stay Magic Supremacy's.");
                return;
            }
            ParticleSystem.MainModule main = particles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(one, other);
            Material material = new Material(renderer.sharedMaterial) { name = renderer.sharedMaterial.name + "_nhxlight" };
            if (picture)
            {
                material.SetTexture(s_mainTex, picture);
            }
            if (material.HasProperty(s_tintColor))
            {
                tint.a = material.GetColor(s_tintColor).a;
                material.SetColor(s_tintColor, tint);
            }
            if (material.HasProperty(s_emissionColor))
            {
                material.SetColor(s_emissionColor, glow);
            }
            renderer.sharedMaterial = material;
        }
    }
}
