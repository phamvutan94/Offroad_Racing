using System;
using System.Collections.Generic;
using System.Globalization;
using Firebase.Crashlytics;

using UnityEngine;

namespace Core.Services.Google
{
    public class FirebaseCrashlyticsService
    {
        private const int MAX_PENDING_ITEMS = 100;

        // =========================================================
        // STATE
        // =========================================================

        public bool IsInitialized { get; private set; }

        public bool IsAvailable { get; private set; } = true;


        // =========================================================
        // PENDING DATA
        // =========================================================

        private readonly Queue<PendingItem>
            pendingItems =
                new Queue<PendingItem>();


        /*
         * Key chỉ cần giữ giá trị mới nhất.
         *
         * Nếu:
         *
         * level = 10
         * level = 11
         *
         * trước khi Firebase ready,
         * chỉ cần gửi level = 11.
         */
        private readonly Dictionary<string, string>
            pendingKeys =
                new Dictionary<string, string>(
                    StringComparer.Ordinal
                );


        private string pendingUserId;

        private bool? pendingCollectionEnabled;


        // =========================================================
        // INITIALIZE
        // =========================================================

        public void Initialize(
            bool reportUncaughtExceptionsAsFatal = true)
        {
            if (IsInitialized)
                return;

            try
            {
                /*
                 * Uncaught C# exception có thể được report
                 * như Fatal.
                 */
                Crashlytics.ReportUncaughtExceptionsAsFatal =
                    reportUncaughtExceptionsAsFatal;


                // -----------------------------------------
                // Collection setting
                // -----------------------------------------

                if (pendingCollectionEnabled.HasValue)
                {
                    Crashlytics.IsCrashlyticsCollectionEnabled =
                        pendingCollectionEnabled.Value;
                }


                IsInitialized = true;

                IsAvailable = true;


                // -----------------------------------------
                // USER ID
                // -----------------------------------------

                if (pendingUserId != null)
                {
                    Crashlytics.SetUserId(
                        pendingUserId
                    );

                    pendingUserId = null;
                }


                // -----------------------------------------
                // CUSTOM KEYS
                // -----------------------------------------

                FlushPendingKeys();


                // -----------------------------------------
                // LOG / EXCEPTION
                // -----------------------------------------

                FlushPendingItems();


                Debug.Log(
                    "[Crashlytics] Initialized."
                );
            }
            catch (Exception e)
            {
                IsInitialized = false;

                Debug.LogWarning(
                    "[Crashlytics] Initialize failed:\n" +
                    e
                );
            }
        }


        // =========================================================
        // DISABLE
        // =========================================================

        public void Disable()
        {
            IsAvailable = false;

            IsInitialized = false;

            pendingItems.Clear();

            pendingKeys.Clear();

            pendingUserId = null;

            Debug.LogWarning(
                "[Crashlytics] Disabled."
            );
        }


        // =========================================================
        // LOG
        // =========================================================

        /// <summary>
        /// Thêm context log vào crash report.
        ///
        /// Không dùng thay cho Debug.Log mọi nơi.
        /// Chỉ log những dữ liệu hữu ích để debug crash.
        /// </summary>
        public void Log(
            string message)
        {
            if (!IsAvailable)
                return;

            if (string.IsNullOrEmpty(message))
                return;


            if (!IsInitialized)
            {
                Enqueue(
                    new PendingItem
                    {
                        Type =
                            PendingItemType.Log,

                        Message =
                            message
                    }
                );

                return;
            }


            try
            {
                Crashlytics.Log(
                    message
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[Crashlytics] Log failed:\n" +
                    e
                );
            }
        }


        // =========================================================
        // NON-FATAL EXCEPTION
        // =========================================================

        public void LogException(
            Exception exception)
        {
            if (!IsAvailable)
                return;

            if (exception == null)
                return;


            if (!IsInitialized)
            {
                Enqueue(
                    new PendingItem
                    {
                        Type =
                            PendingItemType.Exception,

                        Exception =
                            exception
                    }
                );

                return;
            }


            try
            {
                Crashlytics.LogException(
                    exception
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[Crashlytics] LogException failed:\n" +
                    e
                );
            }
        }


        // =========================================================
        // CUSTOM KEY - GENERIC
        // =========================================================

        public void SetKey<T>(
            string key,
            T value)
        {
            if (!IsAvailable)
                return;

            if (string.IsNullOrWhiteSpace(key))
                return;


            string stringValue =
                ConvertValueToString(
                    value
                );


            if (!IsInitialized)
            {
                pendingKeys[key] =
                    stringValue;

                return;
            }


            try
            {
                Crashlytics.SetCustomKey(
                    key,
                    stringValue
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    $"[Crashlytics] SetKey failed: {key}\n" +
                    e
                );
            }
        }


        // =========================================================
        // VALUE -> STRING
        // =========================================================

        private string ConvertValueToString<T>(
            T value)
        {
            if (value == null)
                return string.Empty;


            switch (value)
            {
                case float floatValue:

                    return floatValue.ToString(
                        CultureInfo.InvariantCulture
                    );


                case double doubleValue:

                    return doubleValue.ToString(
                        CultureInfo.InvariantCulture
                    );


                case decimal decimalValue:

                    return decimalValue.ToString(
                        CultureInfo.InvariantCulture
                    );


                case bool boolValue:

                    return boolValue
                        ? "true"
                        : "false";


                default:

                    return value.ToString();
            }
        }


        // =========================================================
        // USER ID
        // =========================================================

        public void SetUserId(
            string userId)
        {
            if (!IsAvailable)
                return;


            /*
             * Firebase cho phép "" để clear user id.
             */
            userId ??=
                string.Empty;


            if (!IsInitialized)
            {
                pendingUserId =
                    userId;

                return;
            }


            try
            {
                Crashlytics.SetUserId(
                    userId
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[Crashlytics] SetUserId failed:\n" +
                    e
                );
            }
        }


        // =========================================================
        // COLLECTION
        // =========================================================

        public void SetCollectionEnabled(
            bool enabled)
        {
            pendingCollectionEnabled =
                enabled;


            if (!IsInitialized)
                return;


            try
            {
                Crashlytics.IsCrashlyticsCollectionEnabled =
                    enabled;
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[Crashlytics] SetCollectionEnabled failed:\n" +
                    e
                );
            }
        }


        // =========================================================
        // QUEUE
        // =========================================================

        private void Enqueue(
            PendingItem item)
        {
            if (pendingItems.Count >=
                MAX_PENDING_ITEMS)
            {
                pendingItems.Dequeue();
            }


            pendingItems.Enqueue(
                item
            );
        }


        // =========================================================
        // FLUSH KEYS
        // =========================================================

        private void FlushPendingKeys()
        {
            if (pendingKeys.Count == 0)
                return;


            foreach (
                KeyValuePair<string, string> pair
                in pendingKeys)
            {
                try
                {
                    Crashlytics.SetCustomKey(
                        pair.Key,
                        pair.Value
                    );
                }
                catch (Exception e)
                {
                    Debug.LogWarning(
                        $"[Crashlytics] Flush key failed: {pair.Key}\n" +
                        e
                    );
                }
            }


            pendingKeys.Clear();
        }


        // =========================================================
        // FLUSH EVENTS
        // =========================================================

        private void FlushPendingItems()
        {
            while (pendingItems.Count > 0)
            {
                PendingItem item =
                    pendingItems.Dequeue();


                try
                {
                    switch (item.Type)
                    {
                        case PendingItemType.Log:

                            Crashlytics.Log(
                                item.Message
                            );

                            break;


                        case PendingItemType.Exception:

                            if (item.Exception != null)
                            {
                                Crashlytics.LogException(
                                    item.Exception
                                );
                            }

                            break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning(
                        "[Crashlytics] Flush failed:\n" +
                        e
                    );
                }
            }
        }


        // =========================================================
        // INTERNAL TYPES
        // =========================================================

        private enum PendingItemType
        {
            Log,
            Exception
        }


        private struct PendingItem
        {
            public PendingItemType Type;

            public string Message;

            public Exception Exception;
        }
    }
}