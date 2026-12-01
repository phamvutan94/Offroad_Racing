using System;
using Firebase;
using Firebase.Extensions;
using UnityEngine;

namespace Core.Services.Google
{
    public class FirebaseService
    {
        public bool IsInitialized { get; private set; }

        public bool IsInitializing { get; private set; }

        public FirebaseApp App { get; private set; }

        // =========================================================

        public void Initialize(
            Action<bool> onCompleted = null)
        {
            if (IsInitialized)
            {
                onCompleted?.Invoke(true);
                return;
            }

            if (IsInitializing)
                return;

            IsInitializing = true;
            GameLog.Log("[Firebase] Checking dependencies...");

            FirebaseApp
                .CheckAndFixDependenciesAsync()
                .ContinueWithOnMainThread(task =>
                {
                    if (task.IsCanceled)
                    {
                        HandleInitializeFailed("Dependency check canceled.", onCompleted);
                        return;
                    }

                    if (task.IsFaulted)
                    {
                        HandleInitializeFailed(task.Exception?.ToString(), onCompleted);
                        return;
                    }

                    DependencyStatus status =
                        task.Result;

                    if (status !=
                        DependencyStatus.Available)
                    {
                        HandleInitializeFailed($"Dependency status: {status}", onCompleted);
                        return;
                    }
                    try
                    {
                        App = FirebaseApp.DefaultInstance;

                        IsInitialized = true;
                        IsInitializing = false;

                        GameLog.Log("[Firebase] Initialized.");

                        onCompleted?.Invoke(true);
                    }
                    catch (Exception e)
                    {
                        HandleInitializeFailed(e.ToString(), onCompleted);
                    }
                });
        }

        // =========================================================

        private void HandleInitializeFailed(string error, Action<bool> callback)
        {
            IsInitializing = false;
            IsInitialized = false;
            GameLog.LogError($"[Firebase] Initialize failed:\n{error}");
            callback?.Invoke(false);
        }
    }
}