using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Firebase.Extensions;
using Firebase.RemoteConfig;

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using UnityEngine;

namespace Core.Services.Google
{
    public class RemoteConfigService
    {
        // =========================================================
        // CONFIG
        // =========================================================

        /// <summary>
        /// File:
        /// Assets/Resources/RemoteConfig/remote_config_defaults.json
        ///
        /// Resources.Load không dùng extension.
        /// </summary>
        private const string LOCAL_CONFIG_PATH =
            "RemoteConfig/remote_config_defaults";

        private const int FETCH_TIMEOUT_SECONDS = 15;

        private const int PRODUCTION_FETCH_INTERVAL_HOURS = 12;


        // =========================================================
        // DEPENDENCIES
        // =========================================================

        private readonly MonoBehaviour runner;

        private FirebaseRemoteConfig remoteConfig;


        // =========================================================
        // RAW CACHE
        // =========================================================

        /// <summary>
        /// Gameplay chỉ đọc dictionary này.
        ///
        /// Không modify trực tiếp dictionary hiện tại.
        /// Khi Remote Config update:
        ///
        /// create new Dictionary
        /// -> fill
        /// -> swap reference
        ///
        /// Nhờ vậy getter rất nhẹ.
        /// </summary>
        private volatile Dictionary<string, string> cache =
            new Dictionary<string, string>(
                StringComparer.Ordinal
            );


        /// <summary>
        /// Snapshot lấy từ remote_config_defaults.json.
        /// </summary>
        private Dictionary<string, string> localDefaults =
            new Dictionary<string, string>(
                StringComparer.Ordinal
            );


        // =========================================================
        // PARSED JSON CACHE
        // =========================================================

        /// <summary>
        /// Cache những JSON đã deserialize.
        ///
        /// Ví dụ:
        ///
        /// event_config -> EventConfig
        /// hard_levels  -> List<int>
        ///
        /// ConcurrentDictionary để GetJsonAsync có thể
        /// deserialize bên worker thread an toàn.
        /// </summary>
        private readonly ConcurrentDictionary<string, object>
            parsedCache =
                new ConcurrentDictionary<string, object>();


        // =========================================================
        // STATE
        // =========================================================

        public bool LocalDefaultsReady { get; private set; }

        public bool LocalDefaultsLoadedSuccessfully
        {
            get;
            private set;
        }

        public bool FirebaseReady { get; private set; }

        public bool FirebaseSetupCompleted { get; private set; }

        public bool IsFetching { get; private set; }

        /// <summary>
        /// Server đã fetch thành công ít nhất một lần
        /// trong session hiện tại.
        /// </summary>
        public bool HasRemoteData { get; private set; }


        private bool isLoadingLocal;

        private bool firebaseSetupStarted;


        // =========================================================
        // EVENTS
        // =========================================================

        /// <summary>
        /// Local JSON đã load xong.
        /// Kể cả load fail event vẫn được gọi.
        /// </summary>
        public event Action OnLocalConfigReady;


        /// <summary>
        /// Cache đã được cập nhật từ Firebase.
        /// </summary>
        public event Action OnRemoteConfigUpdated;


        /// <summary>
        /// Mỗi lần fetch server hoàn thành.
        /// bool = fetch thành công.
        /// </summary>
        public event Action<bool> OnFetchCompleted;


        // =========================================================
        // CONSTRUCTOR
        // =========================================================

        public RemoteConfigService(
            MonoBehaviour coroutineRunner)
        {
            runner = coroutineRunner;
        }


        // =========================================================
        // LOCAL INITIALIZATION
        // =========================================================

        public void InitializeLocalConfig()
        {
            if (LocalDefaultsReady)
                return;

            if (isLoadingLocal)
                return;

            isLoadingLocal = true;

            runner.StartCoroutine(
                LoadLocalConfigRoutine()
            );
        }


        // =========================================================
        // LOAD LOCAL JSON
        // =========================================================

        private IEnumerator LoadLocalConfigRoutine()
        {
            ResourceRequest request =
                Resources.LoadAsync<TextAsset>(
                    LOCAL_CONFIG_PATH
                );

            /*
             * Không busy wait.
             * Unity tiếp tục chạy frame.
             */
            yield return request;

            TextAsset asset =
                request.asset as TextAsset;

            if (asset == null)
            {
                Debug.LogError(
                    "[RemoteConfig] Local config not found: " +
                    LOCAL_CONFIG_PATH
                );

                FinishLocalLoadingFailed();

                yield break;
            }

            /*
             * Unity Object chỉ đọc trên main thread.
             */
            string json =
                asset.text;

            /*
             * Parse JSON ở worker thread.
             */
            Task
                .Run(() =>
                {
                    return ParseLocalDefaultFile(json);
                })
                .ContinueWithOnMainThread(task =>
                {
                    isLoadingLocal = false;

                    if (task.IsCanceled)
                    {
                        Debug.LogError(
                            "[RemoteConfig] Local config parsing canceled."
                        );

                        FinishLocalLoadingFailed();

                        return;
                    }

                    if (task.IsFaulted)
                    {
                        Debug.LogError(
                            "[RemoteConfig] Local config parsing failed:\n" +
                            task.Exception
                        );

                        FinishLocalLoadingFailed();

                        return;
                    }

                    Dictionary<string, string> values =
                        task.Result;

                    localDefaults =
                        values;

                    /*
                     * Copy -> swap.
                     */
                    cache =
                        new Dictionary<string, string>(
                            values,
                            StringComparer.Ordinal
                        );

                    parsedCache.Clear();

                    LocalDefaultsReady = true;

                    LocalDefaultsLoadedSuccessfully = true;

                    Debug.Log(
                        "[RemoteConfig] Local defaults ready. Count: " +
                        values.Count
                    );

                    OnLocalConfigReady?.Invoke();

                    /*
                     * Firebase có thể init xong trước local JSON.
                     */
                    TrySetupFirebase();
                });
        }


        // =========================================================
        // PARSE LOCAL FILE
        // =========================================================

        /// <summary>
        /// Hàm này chạy worker thread.
        /// Không dùng Unity API bên trong.
        /// </summary>
        private Dictionary<string, string>
            ParseLocalDefaultFile(
                string json)
        {
            Dictionary<string, JToken> source =
                JsonConvert.DeserializeObject<
                    Dictionary<string, JToken>
                >(json);

            Dictionary<string, string> result =
                new Dictionary<string, string>(
                    StringComparer.Ordinal
                );

            if (source == null)
                return result;

            foreach (
                KeyValuePair<string, JToken> pair
                in source)
            {
                JToken token =
                    pair.Value;

                if (token == null ||
                    token.Type == JTokenType.Null)
                {
                    result[pair.Key] =
                        string.Empty;

                    continue;
                }

                switch (token.Type)
                {
                    case JTokenType.String:
                        {
                            result[pair.Key] =
                                token.Value<string>();

                            break;
                        }

                    case JTokenType.Boolean:
                        {
                            result[pair.Key] =
                                token.Value<bool>()
                                    ? "true"
                                    : "false";

                            break;
                        }

                    case JTokenType.Integer:
                        {
                            result[pair.Key] =
                                token
                                    .Value<long>()
                                    .ToString(
                                        CultureInfo.InvariantCulture
                                    );

                            break;
                        }

                    case JTokenType.Float:
                        {
                            result[pair.Key] =
                                token
                                    .Value<double>()
                                    .ToString(
                                        CultureInfo.InvariantCulture
                                    );

                            break;
                        }

                    default:
                        {
                            /*
                             * Nếu JSON local chứa trực tiếp
                             * object hoặc array.
                             */
                            result[pair.Key] =
                                token.ToString(
                                    Formatting.None
                                );

                            break;
                        }
                }
            }

            return result;
        }


        // =========================================================

        private void FinishLocalLoadingFailed()
        {
            isLoadingLocal = false;

            LocalDefaultsReady = true;

            LocalDefaultsLoadedSuccessfully = false;

            OnLocalConfigReady?.Invoke();

            /*
             * Local fail vẫn cho Firebase hoạt động.
             */
            TrySetupFirebase();
        }


        // =========================================================
        // FIREBASE INITIALIZATION
        // =========================================================

        public void InitializeFirebase()
        {
            if (FirebaseReady)
                return;

            try
            {
                remoteConfig =
                    FirebaseRemoteConfig.DefaultInstance;

                FirebaseReady = true;

                TrySetupFirebase();
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "[RemoteConfig] Firebase init failed:\n" +
                    e
                );
            }
        }


        // =========================================================
        // INITIALIZATION GATE
        // =========================================================

        private void TrySetupFirebase()
        {
            /*
             * Không bên nào chờ bên nào.
             *
             * Firebase init xong -> gọi hàm này.
             * Local JSON xong    -> gọi hàm này.
             *
             * Ai xong sau sẽ bắt đầu setup.
             */

            if (!FirebaseReady)
                return;

            if (!LocalDefaultsReady)
                return;

            if (firebaseSetupStarted)
                return;

            firebaseSetupStarted = true;

            SetupFirebaseDefaults();
        }


        // =========================================================
        // FIREBASE DEFAULTS
        // =========================================================

        private void SetupFirebaseDefaults()
        {
            Dictionary<string, object> defaults =
                new Dictionary<string, object>(
                    localDefaults.Count
                );

            foreach (
                KeyValuePair<string, string> pair
                in localDefaults)
            {
                defaults[pair.Key] =
                    pair.Value;
            }

            if (defaults.Count == 0)
            {
                SetupSettings();

                return;
            }

            /*
             * Async.
             * Không Wait()
             * Không .Result trước completion.
             */
            remoteConfig
                .SetDefaultsAsync(defaults)
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted)
                    {
                        Debug.LogWarning(
                            "[RemoteConfig] SetDefaults failed:\n" +
                            task.Exception
                        );
                    }
                    else if (task.IsCanceled)
                    {
                        Debug.LogWarning(
                            "[RemoteConfig] SetDefaults canceled."
                        );
                    }
                    else
                    {
                        /*
                         * Firebase có thể đã có activated config
                         * từ session trước.
                         *
                         * Activated config sẽ override local default.
                         */
                        ApplyFirebaseValues();
                    }

                    SetupSettings();
                });
        }


        // =========================================================
        // SETTINGS
        // =========================================================

        private void SetupSettings()
        {
            ulong fetchInterval;

#if UNITY_EDITOR || DEVELOPMENT_BUILD

            fetchInterval = 0;

#else

        fetchInterval =
            (ulong)TimeSpan
                .FromHours(
                    PRODUCTION_FETCH_INTERVAL_HOURS
                )
                .TotalMilliseconds;

#endif

            ConfigSettings settings =
                new ConfigSettings
                {
                    FetchTimeoutInMilliseconds =
                        (ulong)TimeSpan
                            .FromSeconds(
                                FETCH_TIMEOUT_SECONDS
                            )
                            .TotalMilliseconds,

                    MinimumFetchIntervalInMilliseconds =
                        fetchInterval
                };

            remoteConfig
                .SetConfigSettingsAsync(settings)
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsFaulted)
                    {
                        Debug.LogWarning(
                            "[RemoteConfig] SetConfigSettings failed:\n" +
                            task.Exception
                        );
                    }

                    FirebaseSetupCompleted = true;

                    /*
                     * Fire-and-forget fetch.
                     */
                    Fetch();
                });
        }


        // =========================================================
        // FETCH
        // =========================================================

        public void Fetch(
            Action<bool> callback = null)
        {
            if (!FirebaseReady ||
                remoteConfig == null)
            {
                callback?.Invoke(false);

                return;
            }

            if (IsFetching)
            {
                callback?.Invoke(false);

                return;
            }

            IsFetching = true;

            remoteConfig
                .FetchAndActivateAsync()
                .ContinueWithOnMainThread(task =>
                {
                    IsFetching = false;

                    if (task.IsCanceled)
                    {
                        Debug.LogWarning(
                            "[RemoteConfig] Fetch canceled."
                        );

                        FinishFetch(
                            false,
                            callback
                        );

                        return;
                    }

                    if (task.IsFaulted)
                    {
                        Debug.LogWarning(
                            "[RemoteConfig] Fetch failed:\n" +
                            task.Exception
                        );

                        FinishFetch(
                            false,
                            callback
                        );

                        return;
                    }

                    ConfigInfo info =
                        remoteConfig.Info;

                    if (info.LastFetchStatus !=
                        LastFetchStatus.Success)
                    {
                        Debug.LogWarning(
                            "[RemoteConfig] Fetch status: " +
                            info.LastFetchStatus
                        );

                        FinishFetch(
                            false,
                            callback
                        );

                        return;
                    }

                    HasRemoteData = true;

                    ApplyFirebaseValues();

                    FinishFetch(
                        true,
                        callback
                    );
                });
        }


        // =========================================================

        private void FinishFetch(
            bool success,
            Action<bool> callback)
        {
            callback?.Invoke(success);

            OnFetchCompleted?.Invoke(success);
        }


        // =========================================================
        // APPLY FIREBASE -> CACHE
        // =========================================================

        private void ApplyFirebaseValues()
        {
            if (remoteConfig == null)
                return;

            Dictionary<string, string> oldCache =
                cache;

            Dictionary<string, string> newCache =
                new Dictionary<string, string>(
                    oldCache,
                    StringComparer.Ordinal
                );

            foreach (
                KeyValuePair<string, ConfigValue> pair
                in remoteConfig.AllValues)
            {
                newCache[pair.Key] =
                    pair.Value.StringValue;
            }

            /*
             * Atomic-style swap reference.
             */
            cache =
                newCache;

            /*
             * JSON object/list cache có thể đã cũ.
             */
            parsedCache.Clear();

            OnRemoteConfigUpdated?.Invoke();
        }


        // =========================================================
        // GENERAL API
        // =========================================================

        /// <summary>
        /// Getter generic.
        ///
        /// Hỗ trợ:
        ///
        /// Get<int>()
        /// Get<long>()
        /// Get<float>()
        /// Get<double>()
        /// Get<bool>()
        /// Get<string>()
        /// Get<MyEnum>()
        /// Get<MyClass>()
        /// Get<List<T>>()
        /// Get<Dictionary<K,V>>()
        ///
        /// Object/List/Dictionary sẽ deserialize JSON sync.
        /// Với JSON lớn dùng GetAsync<T>().
        /// </summary>
        public T Get<T>(
            string key,
            T fallback = default)
        {
            Type type =
                typeof(T);

            // STRING
            if (type == typeof(string))
            {
                return (T)(object)GetString(
                    key,
                    fallback == null
                        ? string.Empty
                        : fallback.ToString()
                );
            }

            // BOOL
            if (type == typeof(bool))
            {
                bool defaultValue =
                    fallback is bool b
                        ? b
                        : false;

                return (T)(object)GetBool(
                    key,
                    defaultValue
                );
            }

            // INT
            if (type == typeof(int))
            {
                int defaultValue =
                    fallback is int i
                        ? i
                        : 0;

                return (T)(object)GetInt(
                    key,
                    defaultValue
                );
            }

            // LONG
            if (type == typeof(long))
            {
                long defaultValue =
                    fallback is long l
                        ? l
                        : 0L;

                return (T)(object)GetLong(
                    key,
                    defaultValue
                );
            }

            // FLOAT
            if (type == typeof(float))
            {
                float defaultValue =
                    fallback is float f
                        ? f
                        : 0f;

                return (T)(object)GetFloat(
                    key,
                    defaultValue
                );
            }

            // DOUBLE
            if (type == typeof(double))
            {
                double defaultValue =
                    fallback is double d
                        ? d
                        : 0d;

                return (T)(object)GetDouble(
                    key,
                    defaultValue
                );
            }

            // ENUM
            if (type.IsEnum)
            {
                return GetEnum(
                    key,
                    fallback
                );
            }

            /*
             * Class / List / Dictionary / custom struct...
             */
            return GetJson(
                key,
                fallback
            );
        }


        // =========================================================
        // ASYNC GENERIC API
        // =========================================================

        /// <summary>
        /// Primitive vẫn trả ngay.
        ///
        /// Object/List/Dictionary sẽ deserialize bằng Task.Run.
        /// Dùng cho JSON lớn.
        /// </summary>
        public Task<T> GetAsync<T>(
            string key,
            T fallback = default)
        {
            Type type =
                typeof(T);

            if (IsPrimitiveType(type))
            {
                return Task.FromResult(
                    Get(
                        key,
                        fallback
                    )
                );
            }

            return GetJsonAsync(
                key,
                fallback
            );
        }


        // =========================================================

        private bool IsPrimitiveType(
            Type type)
        {
            return
                type == typeof(string) ||
                type == typeof(bool) ||
                type == typeof(int) ||
                type == typeof(long) ||
                type == typeof(float) ||
                type == typeof(double) ||
                type.IsEnum;
        }


        // =========================================================
        // EXISTS
        // =========================================================

        public bool HasKey(
            string key)
        {
            Dictionary<string, string> current =
                cache;

            return current.ContainsKey(key);
        }


        // =========================================================
        // GET ALL
        // =========================================================

        public Dictionary<string, string>
            GetAllValues()
        {
            return new Dictionary<string, string>(
                cache,
                StringComparer.Ordinal
            );
        }


        // =========================================================
        // PREFIX
        // =========================================================

        public Dictionary<string, string>
            GetByPrefix(
                string prefix)
        {
            Dictionary<string, string> result =
                new Dictionary<string, string>(
                    StringComparer.Ordinal
                );

            Dictionary<string, string> current =
                cache;

            foreach (
                KeyValuePair<string, string> pair
                in current)
            {
                if (pair.Key.StartsWith(
                        prefix,
                        StringComparison.Ordinal))
                {
                    result[pair.Key] =
                        pair.Value;
                }
            }

            return result;
        }


        // =========================================================
        // STRING
        // =========================================================

        public string GetString(
            string key,
            string fallback = "")
        {
            Dictionary<string, string> current =
                cache;

            if (current.TryGetValue(
                    key,
                    out string value))
            {
                return value;
            }

            return fallback;
        }


        // =========================================================
        // BOOL
        // =========================================================

        public bool GetBool(
            string key,
            bool fallback = false)
        {
            string value =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrWhiteSpace(value))
                return fallback;

            if (bool.TryParse(
                    value,
                    out bool result))
            {
                return result;
            }

            if (value == "1")
                return true;

            if (value == "0")
                return false;

            return fallback;
        }


        // =========================================================
        // INT
        // =========================================================

        public int GetInt(
            string key,
            int fallback = 0)
        {
            string value =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrEmpty(value))
                return fallback;

            if (int.TryParse(
                    value,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int result))
            {
                return result;
            }

            return fallback;
        }


        // =========================================================
        // LONG
        // =========================================================

        public long GetLong(
            string key,
            long fallback = 0L)
        {
            string value =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrEmpty(value))
                return fallback;

            if (long.TryParse(
                    value,
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out long result))
            {
                return result;
            }

            return fallback;
        }


        // =========================================================
        // FLOAT
        // =========================================================

        public float GetFloat(
            string key,
            float fallback = 0f)
        {
            string value =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrEmpty(value))
                return fallback;

            if (float.TryParse(
                    value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out float result))
            {
                return result;
            }

            return fallback;
        }


        // =========================================================
        // DOUBLE
        // =========================================================

        public double GetDouble(
            string key,
            double fallback = 0d)
        {
            string value =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrEmpty(value))
                return fallback;

            if (double.TryParse(
                    value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double result))
            {
                return result;
            }

            return fallback;
        }


        // =========================================================
        // ENUM
        // =========================================================

        public T GetEnum<T>(
            string key,
            T fallback = default)
        {
            if (!typeof(T).IsEnum)
                return fallback;

            string value =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrEmpty(value))
                return fallback;

            if (Enum.TryParse(
                    typeof(T),
                    value,
                    true,
                    out object result))
            {
                return (T)result;
            }

            return fallback;
        }


        // =========================================================
        // JSON SYNC
        // =========================================================

        /// <summary>
        /// Có parsed cache.
        ///
        /// Phù hợp JSON nhỏ/trung bình.
        /// Không gọi trong Update liên tục với key thay đổi.
        /// </summary>
        public T GetJson<T>(
            string key,
            T fallback = default)
        {
            string parsedKey =
                CreateParsedCacheKey<T>(
                    key
                );

            if (parsedCache.TryGetValue(
                    parsedKey,
                    out object cached))
            {
                if (cached is T typed)
                    return typed;
            }

            string json =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrWhiteSpace(json))
                return fallback;

            try
            {
                T result =
                    JsonConvert.DeserializeObject<T>(
                        json
                    );

                object boxed =
                    result;

                if (boxed != null)
                {
                    parsedCache[parsedKey] =
                        boxed;
                }

                return result;
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"[RemoteConfig] JSON parse failed: {key}\n" +
                    e
                );

                return fallback;
            }
        }


        // =========================================================
        // JSON ASYNC
        // =========================================================

        /// <summary>
        /// JSON deserialize chạy worker thread.
        ///
        /// Không sử dụng Unity API bên trong Task.Run.
        /// </summary>
        public async Task<T> GetJsonAsync<T>(
            string key,
            T fallback = default)
        {
            string parsedKey =
                CreateParsedCacheKey<T>(
                    key
                );

            if (parsedCache.TryGetValue(
                    parsedKey,
                    out object cached))
            {
                if (cached is T typed)
                    return typed;
            }

            /*
             * Copy string trước khi sang worker thread.
             */
            string json =
                GetString(
                    key,
                    null
                );

            if (string.IsNullOrWhiteSpace(json))
                return fallback;

            try
            {
                T result =
                    await Task.Run(() =>
                    {
                        return JsonConvert
                            .DeserializeObject<T>(
                                json
                            );
                    });

                object boxed =
                    result;

                if (boxed != null)
                {
                    parsedCache[parsedKey] =
                        boxed;
                }

                return result;
            }
            catch (Exception e)
            {
                Debug.LogError(
                    $"[RemoteConfig] Async JSON parse failed: {key}\n" +
                    e
                );

                return fallback;
            }
        }


        // =========================================================
        // LIST
        // =========================================================

        public List<T> GetList<T>(
            string key)
        {
            return GetJson(
                key,
                new List<T>()
            );
        }


        public Task<List<T>> GetListAsync<T>(
            string key)
        {
            return GetJsonAsync(
                key,
                new List<T>()
            );
        }


        // =========================================================
        // DICTIONARY
        // =========================================================

        public Dictionary<TKey, TValue>
            GetDictionary<TKey, TValue>(
                string key)
        {
            return GetJson(
                key,
                new Dictionary<TKey, TValue>()
            );
        }


        public Task<Dictionary<TKey, TValue>>
            GetDictionaryAsync<TKey, TValue>(
                string key)
        {
            return GetJsonAsync(
                key,
                new Dictionary<TKey, TValue>()
            );
        }


        // =========================================================
        // PARSED CACHE KEY
        // =========================================================

        private string CreateParsedCacheKey<T>(
            string key)
        {
            return
                key +
                "|" +
                typeof(T).AssemblyQualifiedName;
        }


        // =========================================================
        // CACHE CONTROL
        // =========================================================

        /// <summary>
        /// Thường không cần gọi.
        /// Cache tự clear khi Remote Config update.
        /// </summary>
        public void ClearParsedCache()
        {
            parsedCache.Clear();
        }
    }
}