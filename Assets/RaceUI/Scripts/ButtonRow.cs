using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Lays out the bottom buttons of a popup: one button is centred; with a second (secondary / cancel) button both
    /// sit side by side as a centred pair, secondary on the left, shrunk if the pair would not fit the panel.
    /// </summary>
    public static class ButtonRow
    {
        // designed width of each button, so a shrunk pair goes back to full size later
        private static readonly System.Collections.Generic.Dictionary<RectTransform, float> widths =
            new System.Collections.Generic.Dictionary<RectTransform, float>();

        private static float Width(RectTransform r)
        {
            if (!widths.TryGetValue(r, out float w)) { w = r.sizeDelta.x; widths[r] = w; }
            r.sizeDelta = new Vector2(w, r.sizeDelta.y);
            return w;
        }

        public static void Arrange(RectTransform primary, RectTransform secondary, bool showSecondary, float bottom,
                                   float gap = 28f, float margin = 40f)
        {
            if (primary == null) return;
            bool two = showSecondary && secondary != null;
            if (secondary != null) secondary.gameObject.SetActive(two);
            float pw = Width(primary);
            if (!two) { Place(primary, new Vector2(0.5f, 0f), 0f, bottom); return; }

            float sw = Width(secondary);
            var parent = primary.parent as RectTransform;
            float room = parent != null ? parent.rect.width - 2f * margin : float.MaxValue;
            float total = pw + gap + sw;
            if (total > room && room > gap)
            {
                float k = (room - gap) / (pw + sw);
                pw *= k; sw *= k; total = room;
                primary.sizeDelta = new Vector2(pw, primary.sizeDelta.y);
                secondary.sizeDelta = new Vector2(sw, secondary.sizeDelta.y);
            }
            float left = -total * 0.5f;
            Place(secondary, new Vector2(0f, 0f), left, bottom);
            Place(primary, new Vector2(0f, 0f), left + sw + gap, bottom);
        }

        private static void Place(RectTransform r, Vector2 pivot, float x, float bottom)
        {
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0f);
            r.pivot = pivot;
            r.anchoredPosition = new Vector2(x, bottom);
        }
    }
}
