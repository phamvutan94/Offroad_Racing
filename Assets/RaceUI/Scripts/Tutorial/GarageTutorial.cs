using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace RaceUI
{
    /// <summary>
    /// Garage tour after the guided first race: coins, tuning (one engine upgrade), daily missions, then RACE.
    /// Steps are set up in the Inspector; each one ends with a tap or with a click on its button.
    /// Progress is saved per step; after a restart the tour resumes at the last resume point at or before it.
    /// </summary>
    public sealed class GarageTutorial : MonoBehaviour
    {
        [Serializable]
        public sealed class Step
        {
            [TextArea] public string text;
            [Tooltip("Control shown through the hole (none = whole screen dimmed)")]
            public RectTransform highlight;
            [Tooltip("The step ends when this button is clicked")]
            public Button waitForClick;
            [Tooltip("The step ends with a tap anywhere")]
            public bool tapToContinue;
            [Tooltip("Wait until every popup in 'Popups' is closed before showing this step")]
            public bool waitForPopups = true;
            [Tooltip("The tour can restart from this step after the game was closed (the screen it needs is open by default)")]
            public bool resumePoint;
            [Tooltip("Coach centre as a fraction of the screen (0..1); (0,0) = automatic, away from the highlight")]
            public Vector2 coachPosition;
        }

        [SerializeField] private TutorialOverlay overlay;
        [SerializeField] private Step[] steps;
        [Tooltip("Popup roots that must be closed before a step shows (reward, dialog ...)")]
        [SerializeField] private GameObject[] popups;
        [Tooltip("The player gets at least this many coins so the first upgrade is affordable")]
        [SerializeField] private int minCoins = 500;
        [Tooltip("Real seconds before the first step: the garage first shows the race reward popup")]
        [SerializeField] private float startDelay = 1.2f;

        private bool clicked, tapped, running;
        private Button listenedButton;

        private void OnEnable()
        {
            overlay.Tapped += OnTapped;
            overlay.SkipPressed += Skip;
        }

        private void OnDisable()
        {
            overlay.Tapped -= OnTapped;
            overlay.SkipPressed -= Skip;
            Unlisten();
        }

        private void OnTapped() => tapped = true;
        private void OnClicked() => clicked = true;

        private IEnumerator Start()
        {
            if (!Tutorial.GarageTourPending || steps == null || steps.Length == 0) yield break;
            running = true;
            if (GameSave.Coins < minCoins) GameSave.Coins = minCoins;

            yield return new WaitForSecondsRealtime(startDelay);
            for (int i = ResumeIndex(); i < steps.Length && running; i++)
            {
                Tutorial.GarageStep = i;
                GameAnalytics.TutorialStep("garage", i + 1, steps[i].highlight != null ? steps[i].highlight.name : "info");
                yield return Run(steps[i]);
            }
            if (running) { Finish(); GameAnalytics.TutorialComplete(); }
        }

        private int ResumeIndex()
        {
            int saved = Mathf.Clamp(Tutorial.GarageStep, 0, steps.Length - 1);
            for (int i = saved; i > 0; i--) if (steps[i].resumePoint) return i;
            return 0;
        }

        private IEnumerator Run(Step step)
        {
            // the screen stays blocked between steps; only an open popup gets it back (the player closes it)
            if (step.waitForPopups)
            {
                // a popup may open a moment after the click that led here
                float settle = Time.unscaledTime + 0.3f;
                while (Time.unscaledTime < settle || AnyPopupOpen())
                {
                    if (AnyPopupOpen()) overlay.Hide(); else overlay.Block();
                    yield return null;
                }
            }
            // the target's screen may still be animating in
            if (step.highlight != null)
                while (!step.highlight.gameObject.activeInHierarchy) { overlay.Block(); yield return null; }

            clicked = tapped = false;
            Listen(step.waitForClick);
            overlay.Show(step.text, step.highlight, step.tapToContinue, step.coachPosition);
            while (running && !(step.tapToContinue && tapped) && !(step.waitForClick != null && clicked))
                yield return null;
            Unlisten();
        }

        private bool AnyPopupOpen()
        {
            foreach (GameObject p in popups) if (p != null && p.activeInHierarchy) return true;
            return false;
        }

        private void Listen(Button button)
        {
            Unlisten();
            if (button == null) return;
            listenedButton = button;
            button.onClick.AddListener(OnClicked);
        }

        private void Unlisten()
        {
            if (listenedButton != null) listenedButton.onClick.RemoveListener(OnClicked);
            listenedButton = null;
        }

        private void Skip()
        {
            if (!running) return;
            running = false;
            GameAnalytics.TutorialSkip("garage", Tutorial.GarageStep + 1);
            Finish();
        }

        private void Finish()
        {
            running = false;
            Unlisten();
            overlay.Hide();
            Tutorial.Complete();
        }
    }
}
