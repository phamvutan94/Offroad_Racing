using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Free card pack popup (garage tile). Lives on an always-active object in the garage overlay; the Root child is toggled.
    /// Shows the countdown while waiting; OPEN shakes the pack, tears it open and shows the coins or the car shards.
    /// Also keeps the garage tile (countdown / READY, red badge) up to date.
    /// </summary>
    public sealed class FreeChestPopup : MonoBehaviour
    {
        [SerializeField] private ChestConfig config;
        [SerializeField] private GarageCarSelector cars;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;

        [Header("Chest")]
        [SerializeField] private RectTransform chest;
        [SerializeField] private Image chestImage;
        [SerializeField] private Sprite closedSprite;
        [SerializeField] private Sprite openSprite;
        [Tooltip("Golden glow behind the chest, pulsing while it is ready / open")]
        [SerializeField] private RectTransform glow;
        [SerializeField] private Text timerText;
        [Tooltip("Number in the circle above the pack card: packs ready to open (1 / 0)")]
        [SerializeField] private Text countBadge;
        [SerializeField] private Button openButton;
        [SerializeField] private Text openLabel;
        [SerializeField] private Button closeButton;
        [Tooltip("Rewarded ad: open the pack now instead of waiting (shown in place of WAIT)")]
        [SerializeField] private RewardedAdButton openNow;

        [Header("Reward")]
        [SerializeField] private RectTransform rewardGroup;
        [SerializeField] private GameObject coinsGroup;
        [SerializeField] private Text coinsText;
        [SerializeField] private GameObject shardGroup;
        [SerializeField] private Image carArt;
        [SerializeField] private Text carName;
        [SerializeField] private Text shardsText;
        [SerializeField] private Slider shardBar;
        [SerializeField] private Text shardCount;
        [SerializeField] private GameObject unlockedLabel;

        [Header("Garage tile")]
        [SerializeField] private Text tileSubtitle;
        [Tooltip("Red dot on the garage tile, shown while the chest is ready")]
        [SerializeField] private GameObject badge;

        private bool listening, opened, busy;
        private ChestReward last;
        private float nextTick;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            openButton.onClick.AddListener(OnOpenButton);
            closeButton.onClick.AddListener(Close);
            if (openNow != null) openNow.Rewarded += () => { FreeChest.SkipWait(); OnOpenButton(); };
        }

        private void Start() => RefreshTile();

        private void Update()
        {
            if (root.activeSelf && glow != null && glow.gameObject.activeSelf)
                glow.localScale = Vector3.one * (1f + 0.07f * Mathf.Sin(Time.unscaledTime * 3f));
            if (Time.unscaledTime < nextTick) return;
            nextTick = Time.unscaledTime + 1f;
            RefreshTile();
            if (root.activeSelf && !opened && !busy) RefreshWaiting();
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("free_pack");
            Listen();
            StopAllCoroutines();
            opened = busy = false;
            chestImage.sprite = closedSprite;
            chest.localScale = Vector3.one;
            chest.localRotation = Quaternion.identity;
            rewardGroup.gameObject.SetActive(false);
            RefreshWaiting();
            root.SetActive(true);
            StartCoroutine(Pop(panel));
        }

        public void Close()
        {
            StopAllCoroutines();
            root.SetActive(false);
            // a car unlocked by shards: show it in the showroom
            if (opened && last.unlocked && cars != null) cars.ShowCarAt(last.car);
            opened = busy = false;
        }

        private void OnOpenButton()
        {
            if (busy) return;
            if (opened) { Close(); return; }
            if (!FreeChest.TryOpen(config, out last)) { RefreshWaiting(); return; }
            if (last.unlocked && cars != null) cars.RefreshView();
            RefreshTile();
            StartCoroutine(OpenChest());
        }

        private void RefreshWaiting()
        {
            bool ready = FreeChest.IsReady(config);
            openButton.interactable = ready;
            openLabel.text = ready ? "OPEN" : "WAIT";
            // waiting: the ad button takes the place of WAIT
            if (openNow != null) { openNow.gameObject.SetActive(!ready); openNow.Label = "OPEN NOW"; }
            openButton.gameObject.SetActive(ready || openNow == null);
            timerText.text = ready ? "You can win coins or car shards" : "Next pack in " + FreeChest.Countdown(config);
            if (countBadge != null) countBadge.text = ready ? "1" : "0";
            if (glow != null) glow.gameObject.SetActive(ready);
        }

        private void RefreshTile()
        {
            bool ready = FreeChest.IsReady(config);
            if (badge != null && badge.activeSelf != ready) badge.SetActive(ready);
            if (tileSubtitle != null) tileSubtitle.text = ready ? "READY!" : FreeChest.Countdown(config);
        }

        private IEnumerator OpenChest()
        {
            busy = true;
            if (openNow != null) openNow.gameObject.SetActive(false);
            openButton.gameObject.SetActive(true);
            openButton.interactable = false;
            timerText.text = "";
            if (countBadge != null) countBadge.text = "0";
            // shake, faster and faster
            for (float t = 0f; t < 0.7f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.7f;
                chest.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * (30f + 30f * k)) * 8f * k);
                chest.localScale = Vector3.one * (1f - 0.06f * k);
                yield return null;
            }
            chest.localRotation = Quaternion.identity;
            chestImage.sprite = openSprite;
            if (glow != null) glow.gameObject.SetActive(true);
            StartCoroutine(Pop(chest));

            ShowReward();
            rewardGroup.gameObject.SetActive(true);
            yield return Pop(rewardGroup);
            if (!last.unlocked && last.car >= 0 && shardBar != null)
            {
                float from = (last.total - last.shards) / (float)last.needed, to = last.total / (float)last.needed;
                for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
                {
                    shardBar.value = Mathf.Lerp(from, to, t / 0.5f);
                    yield return null;
                }
                shardBar.value = to;
            }

            opened = true;
            busy = false;
            openButton.interactable = true;
            openLabel.text = last.unlocked ? "SEE CAR" : "COLLECT";
            timerText.text = "Next pack in " + FreeChest.Countdown(config);
        }

        private void ShowReward()
        {
            bool shards = last.car >= 0;
            coinsGroup.SetActive(!shards);
            shardGroup.SetActive(shards);
            if (!shards) { coinsText.text = "+" + last.coins.ToString("N0"); return; }

            Sprite art = cars != null ? cars.TitleAt(last.car) : null;
            carArt.sprite = art;
            carArt.enabled = art != null;
            carName.text = cars != null ? cars.NameAt(last.car) : "";
            shardsText.text = "+" + last.shards + " SHARDS";
            shardBar.value = last.unlocked ? 1f : (last.total - last.shards) / (float)last.needed;
            shardCount.text = last.total + " / " + last.needed;
            unlockedLabel.SetActive(last.unlocked);
        }

        private static IEnumerator Pop(RectTransform target)
        {
            for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                target.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(k * Mathf.PI) - 0.25f * (1f - k) * (1f - k));
                yield return null;
            }
            target.localScale = Vector3.one;
        }
    }
}
