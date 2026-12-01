using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Personal time attack board: best time, car and runs for every track, with a GO button that starts a time
    /// attack there. Lives on an always-active object in the garage overlay; the Root child is toggled.
    /// </summary>
    public sealed class TimeAttackRecordsPopup : MonoBehaviour
    {
        [SerializeField] private LevelSelector levels;
        [SerializeField] private GarageCarSelector cars;
        [SerializeField] private GameObject root;
        [SerializeField] private RectTransform panel;
        [SerializeField] private RecordRowView[] rows;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Text tipText;
        [SerializeField] private Button closeButton;

        private bool listening;

        private void Awake() => Listen();

        private void Listen()
        {
            if (listening) return;
            listening = true;
            closeButton.onClick.AddListener(Close);
            for (int i = 0; i < rows.Length; i++)
            {
                int track = i;
                rows[i].GoButton.onClick.AddListener(() => Go(track));
            }
        }

        public void Open()
        {
            GameAnalytics.FeatureOpen("time_attack_records");
            Listen();
            Refresh();
            root.SetActive(true);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
            StopAllCoroutines();
            StartCoroutine(Pop());
        }

        public void Close() => root.SetActive(false);

        private void Refresh()
        {
            if (levels == null) return;
            int count = Mathf.Min(rows.Length, levels.TrackCount), records = 0;
            for (int i = 0; i < rows.Length; i++)
            {
                bool used = i < count;
                rows[i].gameObject.SetActive(used);
                if (!used) continue;
                string scene = levels.SceneNameAt(i);
                float best = TimeAttack.Best(scene);
                if (best > 0f) records++;
                int car = TimeAttack.BestCar(scene);
                string carName = cars != null && car >= 0 && car < cars.CarCount ? cars.NameAt(car) : "";
                rows[i].Set(levels.ThumbnailAt(i), levels.TitleAt(i), levels.SubtitleAt(i), GameSave.IsLevelUnlocked(i),
                            best, carName, TimeAttack.Runs(scene), false);
            }
            if (tipText != null)
                tipText.text = records + " / " + count + " tracks with a record. Race alone against the ghost of your best run.";
        }

        private void Go(int track)
        {
            if (levels == null || !GameSave.IsLevelUnlocked(track)) return;
            GameSave.SelectedLevel = track;
            TimeAttack.Start(levels.SceneNameAt(track), levels.ThumbnailAt(track), levels.TitleAt(track) + "  /  TIME ATTACK", levels.TitleArtAt(track));
        }

        private IEnumerator Pop()
        {
            for (float t = 0f; t < 0.22f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.22f;
                panel.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(k * Mathf.PI) - 0.25f * (1f - k) * (1f - k));
                yield return null;
            }
            panel.localScale = Vector3.one;
        }
    }
}
