using System;
using System.IO;
using ALIyerEdon;
using UnityEngine;

namespace RaceUI
{
    /// <summary>One recorded run: the car used, the time and the car pose sampled at a fixed rate from the start.</summary>
    public sealed class GhostRun
    {
        public int car;
        public float time;
        public float interval = 0.05f;
        public Vector3[] positions = new Vector3[0];
        public Quaternion[] rotations = new Quaternion[0];
    }

    /// <summary>
    /// Time attack: solo races against the clock and the ghost of the best run. Best time and car per track
    /// (scene name) in PlayerPrefs; the ghost of the best run in a file under persistentDataPath/ghosts.
    /// </summary>
    public static class TimeAttack
    {
        public const int RecordReward = 500;

        /// True while a time attack race is loaded (the race scene spawns only the player).
        public static bool Active
        {
            get => Race_Manager.SoloRace;
            set => Race_Manager.SoloRace = value;
        }

        public static float Best(string scene) => PlayerPrefs.GetFloat("TA_Best_" + scene, 0f);
        public static int BestCar(string scene) => PlayerPrefs.GetInt("TA_Car_" + scene, -1);
        public static int Runs(string scene) => PlayerPrefs.GetInt("TA_Runs_" + scene, 0);
        public static bool HasRecord(string scene) => Best(scene) > 0f;

        /// Starts a time attack on a track with the selected car.
        public static void Start(string scene, Sprite preview, string label, Sprite titleArt)
        {
            Active = true;
            GameAds.ShowInterstitialOnPlay(() => SceneNavigation.Load(scene, preview, label, titleArt));
        }

        /// Saves the run if it beats the record; returns true for a new record.
        public static bool Submit(string scene, GhostRun run)
        {
            PlayerPrefs.SetInt("TA_Runs_" + scene, Runs(scene) + 1);
            float best = Best(scene);
            bool record = best <= 0f || run.time < best;
            if (record)
            {
                PlayerPrefs.SetFloat("TA_Best_" + scene, run.time);
                PlayerPrefs.SetInt("TA_Car_" + scene, run.car);
                SaveGhost(scene, run);
            }
            PlayerPrefs.Save();
            return record;
        }

        private static string GhostPath(string scene) => Path.Combine(Application.persistentDataPath, "ghosts", scene + ".ghost");

        private static void SaveGhost(string scene, GhostRun run)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(GhostPath(scene)));
                using (var w = new BinaryWriter(File.Create(GhostPath(scene))))
                {
                    w.Write(1); // format version
                    w.Write(run.car); w.Write(run.time); w.Write(run.interval);
                    w.Write(run.positions.Length);
                    for (int i = 0; i < run.positions.Length; i++)
                    {
                        Vector3 p = run.positions[i]; Quaternion q = run.rotations[i];
                        w.Write(p.x); w.Write(p.y); w.Write(p.z);
                        w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("Ghost not saved: " + e.Message); }
        }

        public static GhostRun LoadGhost(string scene)
        {
            string path = GhostPath(scene);
            if (!File.Exists(path)) return null;
            try
            {
                using (var r = new BinaryReader(File.OpenRead(path)))
                {
                    if (r.ReadInt32() != 1) return null;
                    var run = new GhostRun { car = r.ReadInt32(), time = r.ReadSingle(), interval = r.ReadSingle() };
                    int n = r.ReadInt32();
                    run.positions = new Vector3[n]; run.rotations = new Quaternion[n];
                    for (int i = 0; i < n; i++)
                    {
                        run.positions[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        run.rotations[i] = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    }
                    return run;
                }
            }
            catch (Exception e) { Debug.LogWarning("Ghost not loaded: " + e.Message); return null; }
        }

        /// "-1.23" / "+0.45" seconds.
        public static string Delta(float seconds) => (seconds < 0 ? "-" : "+") + Mathf.Abs(seconds).ToString("0.00");
    }
}
