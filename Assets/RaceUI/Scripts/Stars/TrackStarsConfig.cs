using UnityEngine;

namespace RaceUI
{
    /// <summary>3-star goals per track: win, finish under the target time (per levelID), no crashes.</summary>
    [CreateAssetMenu(fileName = "TrackStarsConfig", menuName = "RaceUI/Track Stars Config")]
    public sealed class TrackStarsConfig : ScriptableObject
    {
        [Tooltip("Target race time in seconds, indexed by Race_Manager.levelID (World Tour card index)")]
        public float[] targetSeconds;
        [Tooltip("Coins given the first time each star is earned")]
        public int coinsPerStar = 500;

        public float TargetFor(int level) =>
            targetSeconds != null && level >= 0 && level < targetSeconds.Length ? targetSeconds[level] : 0f;
    }
}
