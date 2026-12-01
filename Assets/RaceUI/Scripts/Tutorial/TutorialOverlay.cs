using System;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Tutorial layer: dims the screen except a rounded hole over one target control, points at it with a tapping
    /// hand and shows the coach with a speech bubble. Clicks pass through the hole to the real control; everything
    /// else is blocked. Animations use unscaled time so they keep running in slow motion.
    /// The root stays active; only <see cref="content"/> is toggled.
    /// </summary>
    public sealed class TutorialOverlay : MonoBehaviour
    {
        [SerializeField] private RectTransform root;
        [SerializeField] private GameObject content;
        [Tooltip("Camera of the canvases that hold the targets (null for Screen Space - Overlay)")]
        [SerializeField] private Camera uiCamera;

        [Header("Dim around the hole")]
        [SerializeField] private RectTransform dimTop;
        [SerializeField] private RectTransform dimBottom;
        [SerializeField] private RectTransform dimLeft;
        [SerializeField] private RectTransform dimRight;
        [Tooltip("tut_hole sprite (Sliced): opaque outside, soft rounded hole inside")]
        [SerializeField] private RectTransform holeFrame;
        [Tooltip("Distance from the frame's outer edge to the hole edge, in canvas units (72 px sprite edge / PPU multiplier)")]
        [SerializeField] private float frameInset = 36f;
        [SerializeField] private float holePadding = 14f;

        [Header("Highlight")]
        [SerializeField] private RectTransform pulse;
        [SerializeField] private Image pulseImage;
        [SerializeField] private RectTransform hand;
        [Tooltip("Fingertip position from the hole centre towards its lower-right corner (fraction of the hole size)")]
        [SerializeField] private float handOffset = 0.3f;

        [Header("Coach")]
        [SerializeField] private RectTransform coach;
        [SerializeField] private Text message;
        [SerializeField] private GameObject tapHint;
        [SerializeField] private float coachMargin = 40f;

        [Header("Buttons")]
        [Tooltip("Full-screen transparent button, active on 'tap to continue' steps")]
        [SerializeField] private Button tapCatcher;
        [SerializeField] private Button skipButton;

        public event Action Tapped;
        public event Action SkipPressed;

        public bool IsShowing => content.activeSelf;

        private RectTransform[] targets;
        private Vector2 coachPosition;
        private bool listening;
        private float shownAt;
        private readonly Vector3[] corners = new Vector3[4];

        private void Reset() => root = (RectTransform)transform;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            tapCatcher.onClick.AddListener(() => { if (Time.unscaledTime - shownAt > 0.35f) Tapped?.Invoke(); });
            skipButton.onClick.AddListener(() => SkipPressed?.Invoke());
        }

        /// Shows a step. highlight null = dim the whole screen; tapToContinue = any tap raises <see cref="Tapped"/>.
        public void Show(string text, RectTransform highlight, bool tapToContinue, Vector2 coachAt = default) =>
            Show(text, highlight != null ? new[] { highlight } : null, tapToContinue, coachAt);

        /// Several controls share one hole around all of them (e.g. the two steering buttons).
        /// coachAt: the coach's centre as a fraction of the screen (0..1); zero = placed automatically away from the hole.
        public void Show(string text, RectTransform[] highlights, bool tapToContinue, Vector2 coachAt = default)
        {
            Listen();
            targets = highlights != null && highlights.Length > 0 ? highlights : null;
            coachPosition = coachAt;
            bool hasTarget = targets != null;
            message.text = text;
            tapHint.SetActive(tapToContinue);
            tapCatcher.gameObject.SetActive(tapToContinue);
            // the hand only points at something to press
            hand.gameObject.SetActive(hasTarget && !tapToContinue);
            pulse.gameObject.SetActive(hasTarget);
            holeFrame.gameObject.SetActive(hasTarget);
            coach.gameObject.SetActive(true);
            content.SetActive(true);
            shownAt = Time.unscaledTime;
            Layout();
        }

        /// Dims and blocks the whole screen without a message (between two steps, while a screen changes).
        public void Block()
        {
            Listen();
            targets = null;
            tapCatcher.gameObject.SetActive(false);
            hand.gameObject.SetActive(false);
            pulse.gameObject.SetActive(false);
            holeFrame.gameObject.SetActive(false);
            coach.gameObject.SetActive(false);
            content.SetActive(true);
            Layout();
        }

        public void Hide()
        {
            targets = null;
            content.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!content.activeSelf) return;
            Layout();
            Animate();
        }

        private void Layout()
        {
            Rect area = root.rect;
            if (!AnyTargetVisible())
            {
                Place(dimTop, area);
                Place(dimBottom, Rect.zero); Place(dimLeft, Rect.zero); Place(dimRight, Rect.zero);
                PlaceCoach(area, null);
                return;
            }

            Rect hole = TargetRect();
            hole = new Rect(hole.xMin - holePadding, hole.yMin - holePadding, hole.width + holePadding * 2f, hole.height + holePadding * 2f);
            Rect frame = new Rect(hole.xMin - frameInset, hole.yMin - frameInset, hole.width + frameInset * 2f, hole.height + frameInset * 2f);

            Place(holeFrame, frame);
            Place(dimTop, Rect.MinMaxRect(area.xMin, frame.yMax, area.xMax, Mathf.Max(frame.yMax, area.yMax)));
            Place(dimBottom, Rect.MinMaxRect(area.xMin, Mathf.Min(area.yMin, frame.yMin), area.xMax, frame.yMin));
            Place(dimLeft, Rect.MinMaxRect(Mathf.Min(area.xMin, frame.xMin), frame.yMin, frame.xMin, frame.yMax));
            Place(dimRight, Rect.MinMaxRect(frame.xMax, frame.yMin, Mathf.Max(area.xMax, frame.xMax), frame.yMax));
            Place(pulse, hole);

            // fingertip (the hand's pivot) just inside the lower right of the hole; mirrored when it would leave the screen
            Vector2 tip = hole.center + new Vector2(hole.width * handOffset, -hole.height * handOffset);
            Vector2 size = hand.rect.size;
            float sx = tip.x + size.x > area.xMax ? -1f : 1f;
            float sy = tip.y - size.y < area.yMin ? -1f : 1f;
            hand.anchoredPosition = tip - area.center;
            hand.localScale = new Vector3(sx, sy, 1f);

            PlaceCoach(area, hole);
        }

        /// The coach sits on the side of the screen away from the hole, never over it.
        private void PlaceCoach(Rect area, Rect? hole)
        {
            Vector2 size = coach.rect.size;
            Vector2 pos;
            if (coachPosition != Vector2.zero) pos = area.min + Vector2.Scale(area.size, coachPosition);
            else if (hole == null) pos = area.center;
            else
            {
                Rect h = hole.Value;
                bool holeRight = h.center.x > area.center.x;
                bool holeLow = h.center.y < area.center.y;
                float x = holeRight ? area.xMin + area.width * 0.38f : area.xMin + area.width * 0.62f;
                float y = holeLow ? area.center.y + area.height * 0.14f : area.center.y - area.height * 0.2f;
                pos = new Vector2(x, y);
                Rect box = new Rect(pos - size * 0.5f, size);
                if (box.Overlaps(h))
                {
                    // move up or down out of the hole
                    pos.y = holeLow ? h.yMax + coachMargin + size.y * 0.5f : h.yMin - coachMargin - size.y * 0.5f;
                }
            }
            pos.x = Mathf.Clamp(pos.x, area.xMin + coachMargin + size.x * 0.5f, area.xMax - coachMargin - size.x * 0.5f);
            pos.y = Mathf.Clamp(pos.y, area.yMin + coachMargin + size.y * 0.5f, area.yMax - coachMargin - size.y * 0.5f);
            coach.anchoredPosition = pos - area.center;
        }

        private bool AnyTargetVisible()
        {
            if (targets == null) return false;
            foreach (RectTransform t in targets) if (t != null && t.gameObject.activeInHierarchy) return true;
            return false;
        }

        /// Bounds of all visible targets in root-local coordinates.
        private Rect TargetRect()
        {
            Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
            foreach (RectTransform t in targets)
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                t.GetWorldCorners(corners);
                for (int i = 0; i < 4; i++)
                {
                    Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[i]);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(root, screen, uiCamera, out Vector2 local);
                    min = Vector2.Min(min, local); max = Vector2.Max(max, local);
                }
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// Places a rect given in root-local coordinates; the element's anchors are at the centre of the root.
        private void Place(RectTransform rt, Rect r)
        {
            Vector2 size = new Vector2(Mathf.Max(0f, r.width), Mathf.Max(0f, r.height));
            rt.sizeDelta = size;
            rt.anchoredPosition = r.min + Vector2.Scale(size, rt.pivot) - root.rect.center;
        }

        private void Animate()
        {
            float t = Time.unscaledTime - shownAt;
            // pulse ring grows and fades every 1.1 s
            float k = (t % 1.1f) / 1.1f;
            pulse.localScale = Vector3.one * (1f + 0.12f * k);
            Color c = pulseImage.color; c.a = 1f - k; pulseImage.color = c;
            // hand taps towards its fingertip
            float press = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 0.9f));
            Vector3 s = hand.localScale;
            float scale = 1f - 0.1f * press;
            hand.localScale = new Vector3(Mathf.Sign(s.x) * scale, Mathf.Sign(s.y) * scale, 1f);
        }
    }
}
