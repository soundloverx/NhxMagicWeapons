using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace NhxMagicWeapons.Weapons.SpringbloomParasol.Effects
{
    // The burn's stacks on an enemy's health bar (ParasolBurn; the user, 2026-11-28: "would it be possible to show
    // the debuff on the enemies? something like an icon with an arrow pointing down and the number of stacks next to
    // it"): an icon just right of the bar, and the count beside it, for as long as it burns. The icon is the parasol's
    // petal buff's flower, its secondary attack before the sigils (the user, 2026-11-28, after a drawn down arrow: "Maybe
    // we can use that icon (scaled down) instead of the arrow?"). On every game, from what burns' ZDO
    // (SE_NhxSearingLight publishes it), each frame after the game has updated its bars (EnemyHud.UpdateHuds), on every
    // bar it shows, bosses' too
    [HarmonyPatch]
    internal static class SearingIndicator
    {
        private const string Name = "NhxSearing";
        private const string IconSource = "SE_WindcallerPetal_DO";
        // The icon's size and gap from the bar, and the count's size (UI pixels)
        private const float Icon = 14f;
        private const float Gap = 4f;
        private const float CountWidth = 28f;
        private const float MaxFontSize = 14f;

        private static Sprite s_icon;
        private static bool s_looked;

        [HarmonyPostfix, HarmonyPatch(typeof(EnemyHud), nameof(EnemyHud.UpdateHuds))]
        private static void Show(EnemyHud __instance)
        {
            if (__instance.m_huds == null || !ZNet.instance)
            {
                return;
            }
            long now = ZNet.instance.GetTime().Ticks;
            foreach (EnemyHud.HudData hud in __instance.m_huds.Values)
            {
                if (hud == null || !hud.m_gui || !hud.m_character)
                {
                    continue;
                }
                ZNetView nview = hud.m_character.m_nview;
                ZDO zdo = nview && nview.IsValid() ? nview.GetZDO() : null;
                int stacks = zdo != null && zdo.GetLong(SE_NhxSearingLight.EndKey) > now ? zdo.GetInt(SE_NhxSearingLight.StacksKey) : 0;
                Transform shown = hud.m_gui.transform.Find("Health/" + Name);
                if (stacks <= 0)
                {
                    if (shown)
                    {
                        shown.gameObject.SetActive(false);
                    }
                    continue;
                }
                if (!shown)
                {
                    shown = Build(hud);
                    if (!shown)
                    {
                        continue;
                    }
                }
                shown.gameObject.SetActive(true);
                TMP_Text count = shown.GetComponentInChildren<TMP_Text>(true);
                if (count)
                {
                    count.text = stacks.ToString();
                }
            }
        }

        // Once for each bar: under its Health, from its right edge
        private static Transform Build(EnemyHud.HudData hud)
        {
            Transform health = hud.m_gui.transform.Find("Health");
            if (!health)
            {
                return null;
            }
            GameObject root = new GameObject(Name, typeof(RectTransform));
            RectTransform rect = (RectTransform)root.transform;
            rect.SetParent(health, false);
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(Gap, 0f);
            rect.sizeDelta = new Vector2(Icon + 2f + CountWidth, Icon);

            GameObject icon = new GameObject("icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform iconRect = (RectTransform)icon.transform;
            iconRect.SetParent(rect, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(Icon, Icon);
            Image image = icon.GetComponent<Image>();
            image.sprite = IconSprite();
            image.preserveAspect = true;
            image.raycastTarget = false;
            // Without one, an image is a white square
            image.enabled = image.sprite;

            // The count in the bar's own lettering: a copy of its name's
            if (hud.m_name)
            {
                GameObject text = Object.Instantiate(hud.m_name.gameObject, rect, false);
                text.name = "count";
                RectTransform textRect = (RectTransform)text.transform;
                textRect.anchorMin = textRect.anchorMax = new Vector2(0f, 0.5f);
                textRect.pivot = new Vector2(0f, 0.5f);
                textRect.anchoredPosition = new Vector2(Icon + 2f, 0f);
                textRect.sizeDelta = new Vector2(CountWidth, Icon + 6f);
                TMP_Text count = text.GetComponent<TMP_Text>();
                count.enableAutoSizing = false;
                count.fontSize = Mathf.Min(count.fontSize, MaxFontSize);
                count.alignment = TextAlignmentOptions.Left;
                count.textWrappingMode = TextWrappingModes.NoWrap;
                count.raycastTarget = false;
            }
            return rect;
        }

        // The petal buff's own icon (its status effect's, in our bundle), found once; without it, the count shows alone
        private static Sprite IconSprite()
        {
            if (!s_looked)
            {
                s_looked = true;
                StatusEffect petal = Plugin.Assets317 ? Plugin.Assets317.LoadAsset<StatusEffect>(IconSource) : null;
                s_icon = petal ? petal.m_icon : null;
                if (!s_icon)
                {
                    Plugin.Log.LogWarning($"{IconSource} has no icon in the asset bundle: the burn's count shows without one.");
                }
            }
            return s_icon;
        }
    }
}
