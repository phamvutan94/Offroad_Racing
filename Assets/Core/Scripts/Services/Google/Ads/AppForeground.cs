namespace Core.Services.Google.Ads
{
    using System;
    using UnityEngine;

    /// <summary>
    /// What Android says about the app right now, as the GMA Next-Gen SDK reads it before it opens a full-screen
    /// ad: the screen is on (interactive), the device is not locked (keyguard) and the app's process is at
    /// IMPORTANCE_FOREGROUND (100). Any one of them off and the SDK refuses with "Fullscreen ads that show when your
    /// app is in the background...". Logged when a rewarded ad does not open, so the log says which one it was.
    /// </summary>
    public static class AppForeground
    {
        private const int ImportanceForeground = 100;

        public static string Describe()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var thread = new AndroidJavaClass("android.app.ActivityThread");
                using var app = thread.CallStatic<AndroidJavaObject>("currentApplication");
                using var power = app.Call<AndroidJavaObject>("getSystemService", "power");
                using var keyguard = app.Call<AndroidJavaObject>("getSystemService", "keyguard");
                using var manager = app.Call<AndroidJavaObject>("getSystemService", "activity");
                using var process = new AndroidJavaClass("android.os.Process");

                int pid = process.CallStatic<int>("myPid");
                int importance = -1;
                using (var processes = manager.Call<AndroidJavaObject>("getRunningAppProcesses"))
                {
                    int count = processes != null ? processes.Call<int>("size") : 0;
                    for (int i = 0; i < count; i++)
                    {
                        using var info = processes.Call<AndroidJavaObject>("get", i);
                        if (info.Get<int>("pid") != pid) continue;
                        importance = info.Get<int>("importance");
                        break;
                    }
                }

                bool interactive = power.Call<bool>("isInteractive");
                bool locked = keyguard.Call<bool>("isKeyguardLocked");
                bool foreground = interactive && !locked && importance == ImportanceForeground;
                return $"sdkForeground={foreground} interactive={interactive} keyguardLocked={locked} " +
                       $"importance={importance} (needs {ImportanceForeground}) focused={Application.isFocused}";
            }
            catch (Exception e)
            {
                return "foreground check failed: " + e.Message;
            }
#else
            return "focused=" + Application.isFocused;
#endif
        }
    }
}
