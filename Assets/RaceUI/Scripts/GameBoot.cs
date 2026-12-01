using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaceUI
{
    /// <summary>
    /// Boot scene entry point. The managers in the Boot scene (audio, loading screen) make themselves persistent;
    /// this then opens the first game scene through the loading screen.
    /// In the Editor, playing any other scene loads Boot additively first (see EnsureBootLoaded) so the managers
    /// always exist; in that case Boot just unloads itself and leaves the current scene running.
    /// </summary>
    public sealed class GameBoot : MonoBehaviour
    {
        public const string BootSceneName = "Boot";

        [SerializeField] private SceneLoadingService loadingService;
        [SerializeField] private string firstScene = "Garage";
        [SerializeField] private string tutorialLabel = "PRACTICE LAP";

        [Header("First launch (same values as MainUtility in the Garage scene)")]
        [SerializeField] private ALIyerEdon.Quality_Level defaultQualityLevel = ALIyerEdon.Quality_Level.Low;
        [SerializeField] private int startingCoins = 123000;

        private static bool loadedAdditively;

        private void Start()
        {
            if (loadedAdditively)
            {
                loadedAdditively = false;
                SceneManager.UnloadSceneAsync(gameObject.scene);
                return;
            }
            // the garage used to set these up; the tutorial race now comes first
            ALIyerEdon.MainUtility.ApplyFirstRunDefaults(defaultQualityLevel, startingCoins);
            // a new player starts with the guided first race instead of the garage
            if (Tutorial.Current == Tutorial.Stage.Race) loadingService.Load(Tutorial.RaceScene, null, tutorialLabel);
            else loadingService.Load(firstScene);
        }

#if UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureBootLoaded()
        {
            if (SceneManager.GetActiveScene().name == BootSceneName) return;
            loadedAdditively = true;
            SceneManager.LoadScene(BootSceneName, LoadSceneMode.Additive);
        }
#endif
    }
}
