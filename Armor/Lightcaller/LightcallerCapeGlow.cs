using NhxMagicWeapons.Armor;
using NhxMagicWeapons.Weapons.SpringbloomParasol;
using UnityEngine;

namespace NhxMagicWeapons.Armor.Lightcaller
{
    // The Lightcaller cape's glow, toned down, and bright only with its staff, as the Stormcaller and Firecaller sets'
    // are (the user, 2026-11-28: "The Lightcaller cape is very bright. [...] it should light up when holding the
    // parasol, otherwise it should be dimmer. Also, the cape right now is extremely bright and I want that permanently
    // lowered"). Its cloth only (attach_skin/Asksvincape, its own material, LightcallerNewDO4, glowing gold through an
    // emission map): its shoulders' gold trims are the material the whole set's trims share, and stay as they are.
    // ArmorGlow, as on those sets: Bright of the cloth's own glow with the whole set on and the Springbloom Parasol in
    // hand, Dim otherwise, fading between them.
    // And white: the cloth is black under its glow, which turned down showed it (the user, 2026-11-28: "it feels like it
    // doesn't quite match with the white-ish armor"), so its texture is a white copy (Tools\recolor_cape.py), as Magic
    // Supremacy's own icon for it shows it, on a copy of its material
    internal static class LightcallerCapeGlow
    {
        private const string Cloth = "attach_skin/Asksvincape";
        private const string WhiteResource = "lightcaller_cape";
        private const string ClothTexture = "ArmorLightcaller_Cp_A_HD";
        // The set's pieces (LightcallerArmor)
        private static readonly string[] Set = { "NhxLightcallerHood", "NhxLightcallerVestments", "NhxLightcallerLegwraps", "NhxLightcallerCape" };
        // The user's picks (2026-11-28, tried in the game with a console command since removed: "It looks good with the
        // 0.7 and 0.1 glow intensities with and without the parasol")
        private const float Bright = 0.7f;
        private const float Dim = 0.1f;
        private const float Fade = 0.5f;

        // On the cape's item, as LightcallerArmor.Add makes it
        internal static void Add(GameObject cape)
        {
            Transform cloth = cape.transform.Find(Cloth);
            if (!cloth)
            {
                Plugin.Log.LogWarning($"The Lightcaller cape has no {Cloth}: its glow stays as it is.");
                return;
            }
            Whiten(cloth.GetComponent<Renderer>());
            ArmorGlow glow = cloth.gameObject.AddComponent<ArmorGlow>();
            glow.m_set = System.Array.ConvertAll(Set, piece => piece.GetStableHashCode());
            glow.m_staff = ParasolChannel.ItemPrefab.GetStableHashCode();
            glow.m_maxGlow = Bright;
            glow.m_minGlow = Dim;
            glow.m_fadeTime = Fade;
        }

        // The cloth's material, a copy with the white texture (none on a dedicated server, which draws nothing)
        private static void Whiten(Renderer renderer)
        {
            RecoloredTextures white = RecoloredTextures.Load(WhiteResource, "_nhxwhite", "the Lightcaller cape is black under its glow");
            if (!renderer || white == null || !white.Textures.TryGetValue(ClothTexture, out Texture2D texture))
            {
                return;
            }
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material && material.mainTexture && material.mainTexture.name == ClothTexture)
                {
                    materials[i] = new Material(material) { name = material.name + "_nhxwhite" };
                    materials[i].SetTexture("_MainTex", texture);
                }
            }
            renderer.sharedMaterials = materials;
        }
    }
}
