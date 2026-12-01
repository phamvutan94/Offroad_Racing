using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Fits this RectTransform to Screen.safeArea. Children anchor to its corners/edges.
    /// <see cref="BottomReservePixels"/> keeps extra room at the bottom (e.g. a banner ad drawn over the game),
    /// which pushes everything anchored to the bottom up.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(RectTransform))]
    public sealed class SafeArea : MonoBehaviour
    {
        [SerializeField] private RectTransform rectTransform;

        private Rect lastSafeArea;
        private Vector2Int lastScreen;
        private float bottomReserve, lastReserve;

        /// Screen pixels kept free at the bottom of the screen (0 = only the device safe area).
        public float BottomReservePixels
        {
            get => bottomReserve;
            set { bottomReserve = Mathf.Max(0f, value); if (!Mathf.Approximately(bottomReserve, lastReserve)) Fit(); }
        }

        private void Reset() => rectTransform = (RectTransform)transform;
        private void OnEnable() => Fit();

        private void Update()
        {
            if (Screen.safeArea != lastSafeArea || lastScreen.x != Screen.width || lastScreen.y != Screen.height) Fit();
        }

        private void Fit()
        {
            if (rectTransform == null || Screen.width <= 0 || Screen.height <= 0) return;
            lastSafeArea = Screen.safeArea;
            lastScreen = new Vector2Int(Screen.width, Screen.height);
            lastReserve = bottomReserve;
            Vector2 size = new Vector2(Screen.width, Screen.height);
            Vector2 min = lastSafeArea.min;
            min.y = Mathf.Max(min.y, bottomReserve);
            rectTransform.anchorMin = min / size;
            rectTransform.anchorMax = lastSafeArea.max / size;
            rectTransform.offsetMin = Vector2.zero;
            rectTransform.offsetMax = Vector2.zero;
        }
    }
}
