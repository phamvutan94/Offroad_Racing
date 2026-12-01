using UnityEngine;

namespace RaceUI
{
    /// <summary>Red dot on the garage SHOP button while a free gift waits in the shop (the shop screen itself is hidden then).</summary>
    public sealed class ShopBadge : MonoBehaviour
    {
        [SerializeField] private GameObject dot;

        private float nextTick;

        private void OnEnable() => Refresh();

        private void Update()
        {
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            Refresh();
        }

        private void Refresh()
        {
            bool on = Shop.HasFreeGift;
            if (dot != null && dot.activeSelf != on) dot.SetActive(on);
        }
    }
}
