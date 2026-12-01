/* Đọc Remote Config:
 * var getValue = GoogleServicesManager.Instance.RemoteConfig.(GetType của value -ví dụ)GetBool("value_name");
 * 
 * Nhận sự kiện khi server config tải xong
 * GoogleServicesManager.Instance.RemoteConfig.OnRemoteConfigUpdated +=OnRemoteConfigUpdated;
 * 
 * Refresh Remote Config thủ công
 * GoogleServicesManager.Instance?.RemoteConfig?.Fetch();
 * 
 * Bắn event
 * Không parameter:
 * GoogleServicesManager.Instance.Analytics.LogEvent("level_start");
 * 
 * Một parameter:
 * GoogleServicesManager.Instance.Analytics.LogEvent("level_start", new AnalyticsParam("cellCount", 25));
 * 
 * Nhiều parameter:
    GoogleServicesManager.Instance.Analytics.LogEvent("level_end",
        new AnalyticsParam("cellCount", 25),
        new AnalyticsParam("result", "win"),
        new AnalyticsParam("play_time",63.5f),
        new AnalyticsParam("booster_used",2)
    );
 */


using UnityEngine;

namespace Core.Services.Google
{
    [DefaultExecutionOrder(-10000)]
    public class GoogleServicesManager : MonoBehaviour
    {
        public static GoogleServicesManager Instance { get; private set; }

        public FirebaseService Firebase { get; private set; }

        public RemoteConfigService RemoteConfig { get; private set; }

        public FirebaseAnalyticsService Analytics { get; private set; }
        public FirebaseCrashlyticsService Crashlytics { get; private set; }
        // =========================================================
        // RESET STATIC
        // =========================================================

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        // =========================================================
        // AUTO CREATE BEFORE FIRST SCENE
        // =========================================================

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null)
                return;
            GameObject go = new GameObject("[Google Services]");
            go.AddComponent<GoogleServicesManager>();
        }

        // =========================================================

        private void Awake()
        {
            if (Instance != null &&
                Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            DontDestroyOnLoad(gameObject);

            CreateServices();

            // Fire-and-forget.
            // Gameplay KHÔNG chờ đoạn này.
            StartServices();
        }

        // =========================================================

        private void CreateServices()
        {
            RemoteConfig = new RemoteConfigService(this);
            // Load file local async.
            RemoteConfig.InitializeLocalConfig();

            Firebase = new FirebaseService();
            Analytics = new FirebaseAnalyticsService();
            Crashlytics = new FirebaseCrashlyticsService();
        }

        // =========================================================

        private void StartServices()
        {
            Firebase.Initialize(
                OnFirebaseInitialized
            );
        }

        // =========================================================

        private void OnFirebaseInitialized(bool success)
        {
            if (!success)
            {
                Analytics.Disable();
                Crashlytics.Disable();
                GameLog.LogWarning("[GoogleServices] Firebase unavailable.");
                return;
            }

            // Analytics ready.
            Analytics.Initialize();

            // Remote Config chạy async riêng.
            RemoteConfig.InitializeFirebase();

            // CRASHLYTICS
            Crashlytics.Initialize(reportUncaughtExceptionsAsFatal: true);
        }
    }
}