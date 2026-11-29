using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol.Effects
{
    // The Springbloom Parasol's Stored Light on the HUD (the Lightcaller tank design's step 4, the user, 2026-11-28: "go
    // ahead with step 4"; the doc's "Stored Light"): a fourth bar above the eitr bar, 0 to 100 in 5 segments of 20, shown
    // only while the full Lightcaller set is on with the parasol in hand. How much there is, is the local player's
    // ParasolChannel's.
    // A copy of the game's eitr bar (Hud.m_eitrBarRoot, "eitrpanel": its frame, its two GuiBars and its number, faded in
    // and out by its Animator), next to it under the HUD's root. The game's stamina, eitr and adrenaline panels all sit
    // at the same spot, each with its bar a row apart inside it (stamina at 0, eitr 23 px up, adrenaline 22.7 down, as in
    // the game's _GameMain): this one's bar is a row above the eitr bar's, and follows the eitr panel where the game moves
    // it (up, over the build and ship HUDs). Its segments are the game's bar picture's own (Width). No HUD mod in the
    // user's profiles moves these bars (2026-11-28); one that does would leave this where the eitr bar was.
    // White, not the design's warm gold (the user, 2026-11-28: "with a name like "stored light" maybe we should go for a
    // whiter color?"), its number outlined to read on white. A glow around it was tried and taken out (the user: "just
    // stick to the white color and remove the glow part")
    [HarmonyPatch]
    internal static class StoredLightBar
    {
        private const float RowStep = 23f;
        // The game's bar picture repeats every 32 px (it gives eitr 32 px for each 25), each repeat a segment with a notch
        // where the next begins: one for each 20 light, so its own notches mark the 5 segments where the fill has reached
        // (the user, 2026-11-28, seeing them at 25-light steps beside the lines drawn here at 20: "If we make it longer,
        // will it show 5 segments and we don't have to draw our own?")
        private const int Segments = 5;
        private const float Width = Segments * 32f;
        // What's filled, warm white; and the bar that catches up when it changes (the game's slow bar), soft gold
        private static readonly Color Fill = new Color(1f, 0.97f, 0.9f);
        private static readonly Color Trail = new Color(1f, 0.82f, 0.45f);
        private static readonly Color Outline = new Color(0.1f, 0.07f, 0.03f, 1f);
        private const float OutlineWidth = 0.25f;
        private static readonly int s_visible = Animator.StringToHash("Visible");

        private static Hud s_hud;
        private static RectTransform s_root;
        private static Animator s_animator;
        private static GuiBar[] s_bars;
        private static TMP_Text s_text;

        // Every frame, after the game has placed and filled the eitr bar
        [HarmonyPostfix, HarmonyPatch(typeof(Hud), nameof(Hud.UpdateEitr))]
        private static void Show(Hud __instance, Player player)
        {
            if (!ParasolChannel.ShowsLight(player, out float light))
            {
                if (s_root)
                {
                    s_root.gameObject.SetActive(false);
                }
                return;
            }
            if (!Build(__instance))
            {
                return;
            }
            s_root.gameObject.SetActive(true);
            s_root.anchoredPosition = __instance.m_eitrBarRoot.anchoredPosition;
            if (s_animator)
            {
                s_animator.SetBool(s_visible, true);
            }
            foreach (GuiBar bar in s_bars)
            {
                // Its full length again, should anything have taken it from what it showed (GuiBar.Awake does)
                bar.m_width = Width;
                bar.SetValue(light / ParasolChannel.MaxLight);
            }
            if (s_text)
            {
                s_text.text = Mathf.FloorToInt(light).ToString();
            }
        }

        // Once for each HUD the game makes
        private static bool Build(Hud hud)
        {
            if (s_root && s_hud == hud)
            {
                return true;
            }
            RectTransform source = hud.m_eitrBarRoot;
            if (!source || source.childCount == 0)
            {
                return false;
            }
            GameObject copy = Object.Instantiate(source.gameObject, source.parent, false);
            copy.name = "NhxStoredLight";
            s_hud = hud;
            s_root = (RectTransform)copy.transform;
            s_animator = copy.GetComponent<Animator>();
            // Its bar ("Stamina" in the game's eitr panel too), a row above the eitr bar. On before anything is set: the
            // panel's Animator turns it off while the eitr bar is hidden (full eitr), and copied off, its GuiBars woke up
            // only once it came on, taking their full length from what they showed then, nothing (the user, 2026-11-28:
            // "It doesn't fill anymore", the bar built at full eitr)
            RectTransform row = (RectTransform)copy.transform.GetChild(0);
            row.gameObject.SetActive(true);
            row.anchoredPosition += new Vector2(0f, RowStep);
            s_root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Width + hud.m_staminaBarBorderBuffer);
            s_bars = copy.GetComponentsInChildren<GuiBar>(true);
            foreach (GuiBar bar in s_bars)
            {
                bar.gameObject.SetActive(true);
                // Its full length, and from empty. Set here, as the copy doesn't have them: a GuiBar keeps them in private
                // fields, which Unity doesn't copy. Its m_firstSet came back true, so its first SetValue took its full
                // length from what it showed then, nothing, and it never filled (the user, 2026-11-28: "the bar doesn't
                // fill, only the number grows to 100")
                bar.m_firstSet = false;
                bar.m_width = Width;
                bar.m_value = 0f;
                bar.m_smoothValue = 0f;
                bar.m_delayTimer = 0f;
                bar.SetBar(0f);
                // On its image itself, which GuiBar.SetColor reaches only once it's awake
                Color color = bar.name.Contains("slow") ? Trail : Fill;
                Image image = bar.m_bar ? bar.m_bar.GetComponent<Image>() : null;
                if (image)
                {
                    image.color = color;
                }
                bar.m_originalColor = color;
            }
            s_text = copy.GetComponentInChildren<TMP_Text>(true);
            if (s_text)
            {
                s_text.outlineColor = Outline;
                s_text.outlineWidth = OutlineWidth;
            }
            return true;
        }
    }
}
