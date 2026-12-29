using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowQuest.UI
{
    /// <summary>Shared layout for popups: dimmed backdrop, frosty panel, ribbon title and close button.</summary>
    public static class PopupFrame
    {
        public static RectTransform Build(RectTransform root, string title, Vector2 size, Action onClose, out TextMeshProUGUI titleText)
        {
            Image dim = UIFactory.Image(root, "Dim", null, UITheme.Dim);
            UIFactory.Stretch(dim.rectTransform, -400, -400, -400, -400);
            dim.raycastTarget = true; // swallow taps meant for the board

            RectTransform panel = UIFactory.Panel(root, size, UITheme.PanelTop, UITheme.PanelBottom);
            UIFactory.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), size);

            if (Visuals.SampleLook.Enabled) panel.gameObject.AddComponent<PopupBounce>();

            Image ribbon = UIFactory.Image(panel, "Ribbon", Visuals.TextureFactory.RoundedRect, Color.white, true);
            UIFactory.Place(ribbon.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(size.x * 0.78f, 130f));
            ribbon.gameObject.AddComponent<UIGradient>().Set(UITheme.Lighten(UITheme.Ribbon, 0.2f), UITheme.Darken(UITheme.Ribbon, 0.85f));
            titleText = UIFactory.Heading(ribbon.rectTransform, title, UITheme.FontTitle * 0.85f, Color.white);
            UIFactory.Stretch(titleText.rectTransform, 30, 30, 10, 18);

            if (onClose != null)
            {
                UIButton close = UIFactory.RoundButton(panel, "close", UITheme.Red, 104f, onClose);
                UIFactory.Place(close.Rect, new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(104f, 104f));
            }
            return panel;
        }
    }
}
