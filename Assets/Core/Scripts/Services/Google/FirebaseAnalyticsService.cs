using System;
using System.Collections.Generic;
using Firebase.Analytics;

using UnityEngine;

namespace Core.Services.Google
{
    public class FirebaseAnalyticsService
    {
        // Tránh queue vô hạn nếu Firebase lỗi.
        private const int MAX_PENDING_EVENTS = 100;

        private readonly Queue<PendingEvent>
            pendingEvents = new Queue<PendingEvent>();

        public bool IsInitialized { get; private set; }

        public bool IsAvailable { get; private set; } = true;

        // =========================================================
        // INITIALIZE
        // =========================================================

        public void Initialize()
        {
            if (IsInitialized)
                return;

            IsInitialized = true;
            IsAvailable = true;

            Debug.Log(
                "[Analytics] Initialized."
            );

            FlushPendingEvents();
        }

        // =========================================================
        // FIREBASE INIT FAILED
        // =========================================================

        public void Disable()
        {
            IsAvailable = false;

            pendingEvents.Clear();

            Debug.LogWarning(
                "[Analytics] Disabled because Firebase is unavailable."
            );
        }

        // =========================================================
        // LOG EVENT
        // =========================================================

        public void LogEvent(
            string eventName)
        {
            LogEvent(
                eventName,
                Array.Empty<AnalyticsParam>()
            );
        }

        // =========================================================

        public void LogEvent(
            string eventName,
            params AnalyticsParam[] parameters)
        {
            if (!IsAvailable)
                return;

            if (string.IsNullOrWhiteSpace(eventName))
                return;

            parameters ??=
                Array.Empty<AnalyticsParam>();

            /*
             * Firebase cho tối đa 25 parameters / event.
             */
            if (parameters.Length > 25)
            {
                Debug.LogWarning(
                    $"[Analytics] Event '{eventName}' " +
                    $"has {parameters.Length} params. Max = 25."
                );
            }

            /*
             * Firebase chưa init:
             * giữ event trong RAM.
             *
             * Gameplay không chờ.
             */
            if (!IsInitialized)
            {
                Enqueue(
                    eventName,
                    parameters
                );

                return;
            }

            SendEvent(
                eventName,
                parameters
            );
        }

        // =========================================================
        // QUEUE
        // =========================================================

        private void Enqueue(
            string eventName,
            AnalyticsParam[] parameters)
        {
            /*
             * Không để queue tăng vô hạn.
             */
            if (pendingEvents.Count >=
                MAX_PENDING_EVENTS)
            {
                pendingEvents.Dequeue();
            }

            /*
             * Copy array để tránh caller sửa dữ liệu
             * sau khi gọi LogEvent.
             */
            AnalyticsParam[] copiedParams =
                new AnalyticsParam[
                    parameters.Length
                ];

            Array.Copy(
                parameters,
                copiedParams,
                parameters.Length
            );

            pendingEvents.Enqueue(
                new PendingEvent
                {
                    EventName = eventName,
                    Parameters = copiedParams
                }
            );
        }

        // =========================================================

        private void FlushPendingEvents()
        {
            while (pendingEvents.Count > 0)
            {
                PendingEvent pending =
                    pendingEvents.Dequeue();

                SendEvent(
                    pending.EventName,
                    pending.Parameters
                );
            }
        }

        // =========================================================
        // ACTUAL FIREBASE CALL
        // =========================================================

        private void SendEvent(
            string eventName,
            AnalyticsParam[] parameters)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Offroad Racing: every event sent to Firebase (game and Core's ad events) shows in the console while testing
            var line = new System.Text.StringBuilder("[Firebase event] ").Append(eventName);
            if (parameters != null) foreach (AnalyticsParam p in parameters) line.Append(' ').Append(p.Name).Append('=').Append(p.Value);
            Debug.Log(line.ToString());
#endif
            try
            {
                if (parameters == null ||
                    parameters.Length == 0)
                {
                    FirebaseAnalytics.LogEvent(
                        eventName
                    );

                    return;
                }

                int count =
                    Math.Min(
                        parameters.Length,
                        25
                    );

                Parameter[] firebaseParams =
                    new Parameter[count];

                for (int i = 0; i < count; i++)
                {
                    firebaseParams[i] =
                        CreateFirebaseParameter(
                            parameters[i]
                        );
                }

                FirebaseAnalytics.LogEvent(
                    eventName,
                    firebaseParams
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    $"[Analytics] LogEvent failed: {eventName}\n" +
                    e
                );
            }
        }

        // =========================================================
        // PARAM CONVERSION
        // =========================================================

        private Parameter CreateFirebaseParameter(
            AnalyticsParam param)
        {
            object value =
                param.Value;

            if (value == null)
            {
                return new Parameter(
                    param.Name,
                    string.Empty
                );
            }

            switch (value)
            {
                case string stringValue:
                    return new Parameter(
                        param.Name,
                        stringValue
                    );

                case bool boolValue:
                    return new Parameter(
                        param.Name,
                        boolValue ? 1L : 0L
                    );

                case byte byteValue:
                    return new Parameter(
                        param.Name,
                        (long)byteValue
                    );

                case short shortValue:
                    return new Parameter(
                        param.Name,
                        (long)shortValue
                    );

                case int intValue:
                    return new Parameter(
                        param.Name,
                        (long)intValue
                    );

                case long longValue:
                    return new Parameter(
                        param.Name,
                        longValue
                    );

                case float floatValue:
                    return new Parameter(
                        param.Name,
                        (double)floatValue
                    );

                case double doubleValue:
                    return new Parameter(
                        param.Name,
                        doubleValue
                    );

                case Enum enumValue:
                    return new Parameter(
                        param.Name,
                        enumValue.ToString()
                    );

                default:
                    return new Parameter(
                        param.Name,
                        value.ToString()
                    );
            }
        }

        // =========================================================
        // USER PROPERTY
        // =========================================================

        public void SetUserProperty(
            string propertyName,
            string value)
        {
            if (!IsInitialized ||
                !IsAvailable)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(
                    propertyName))
            {
                return;
            }

            try
            {
                FirebaseAnalytics.SetUserProperty(
                    propertyName,
                    value
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    $"[Analytics] SetUserProperty failed: " +
                    $"{propertyName}\n{e}"
                );
            }
        }

        // =========================================================
        // USER ID
        // =========================================================

        public void SetUserId(
            string userId)
        {
            if (!IsInitialized ||
                !IsAvailable)
            {
                return;
            }

            try
            {
                FirebaseAnalytics.SetUserId(
                    userId
                );
            }
            catch (Exception e)
            {
                Debug.LogWarning(
                    "[Analytics] SetUserId failed:\n" +
                    e
                );
            }
        }

        // =========================================================

        private struct PendingEvent
        {
            public string EventName;

            public AnalyticsParam[] Parameters;
        }
    }
}