using System.Collections.Generic;
using ALIyerEdon;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Safety net that keeps the player's car on the circuit: when the car is outside the track limit (or far below
    /// the road) for a moment, it is put back on the centreline at the nearest point, facing the race direction.
    /// The invisible guard walls along the track stop most cars; this catches the rest (e.g. huge jumps).
    /// The limit follows the guard walls at each point (RaceSceneLinks.GuardWalls), TrackLimit where there is none.
    /// Lives in the shared race UI prefab; the scene data comes from RaceSceneLinks.
    /// </summary>
    public sealed class PlayerTrackGuard : MonoBehaviour
    {
        [SerializeField] private RaceSceneLinks links;
        [Tooltip("Seconds outside the limit before the car is put back")]
        [SerializeField] private float delay = 0.75f;
        [Tooltip("Car this many metres below the road counts as off the track (fell off a cliff / through the map)")]
        [SerializeField] private float maxDrop = 12f;
        [Tooltip("Speed kept after the reset, as a fraction (capped)")]
        [SerializeField] private float keepSpeed = 0.35f;
        [SerializeField] private float maxResetSpeed = 25f;
        [SerializeField] private float lift = 1.2f;
        [Tooltip("Optional message shown briefly when the car is put back")]
        [SerializeField] private GameObject notice;
        [SerializeField] private float noticeTime = 1.2f;

        [Tooltip("Off-track distance beyond the guard wall at that point (the car's centre past the wall line)")]
        [SerializeField] private float wallMargin = 3f;

        private readonly List<Vector3> line = new List<Vector3>();
        private float[] limit; // per centreline sample: distance of the farther guard wall + margin (0 = use TrackLimit)
        private int nearest, lastGood = -1;
        private float outFor, noticeUntil, fullSearchAt;

        private void Start() => BuildCentreline();

        // every lane, densified: the car counts as on the road near any of them
        private readonly List<Vector3> lanePoints = new List<Vector3>();
        [Tooltip("Lane points closer than this to a point of the first lane are averaged into the centreline")]
        [SerializeField] private float laneMatchDistance = 20f;

        private void BuildCentreline()
        {
            line.Clear(); lanePoints.Clear();
            if (links == null || links.TrackLanes == null || links.TrackLanes.Length == 0) return;
            var lanes = new List<List<Vector3>>();
            foreach (var l in links.TrackLanes)
            {
                if (l == null || l.waypoints == null || l.waypoints.Count < 3) continue;
                var pts = Densify(l.waypoints);
                lanes.Add(pts); lanePoints.AddRange(pts);
            }
            if (lanes.Count == 0) return;
            // The lanes' waypoint indices do not line up on every map (Race_Track_1: same index up to 275 m apart),
            // so each point of the first lane is averaged with the nearest point of the other lanes, when close.
            float match = laneMatchDistance * laneMatchDistance;
            foreach (Vector3 p in lanes[0])
            {
                Vector3 sum = p; int n = 1;
                for (int li = 1; li < lanes.Count; li++)
                {
                    float best = match; Vector3 bp = p; bool found = false;
                    foreach (Vector3 q in lanes[li]) { float dx = q.x - p.x, dz = q.z - p.z, dy = (q.y - p.y) * 0.5f, s = dx * dx + dz * dz + dy * dy; if (s < best) { best = s; bp = q; found = true; } }
                    if (found) { sum += bp; n++; }
                }
                line.Add(sum / n);
            }
            BuildLimits();
        }

        private static List<Vector3> Densify(List<Transform> wps)
        {
            var ctrl = new List<Vector3>(wps.Count);
            foreach (var w in wps) if (w != null) ctrl.Add(w.position);
            int count = ctrl.Count;
            var pts = new List<Vector3>();
            for (int i = 0; i < count; i++)
            {
                Vector3 p0 = ctrl[(i - 1 + count) % count], p1 = ctrl[i], p2 = ctrl[(i + 1) % count], p3 = ctrl[(i + 2) % count];
                int k = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 4f));
                for (int j = 0; j < k; j++)
                {
                    float t = j / (float)k;
                    pts.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t));
                }
            }
            return pts;
        }

        /// Horizontal distance to the nearest lane point at about the car's level.
        private float LaneDistance(Vector3 p)
        {
            float best = float.MaxValue;
            foreach (Vector3 q in lanePoints)
            {
                float dy = q.y - p.y; if (dy > 8f || dy < -8f) continue;
                float dx = q.x - p.x, dz = q.z - p.z, s = dx * dx + dz * dz;
                if (s < best) best = s;
            }
            return Mathf.Sqrt(best);
        }

        /// The limit at each sample follows the guard walls there, so the car is put back right after it passes the
        /// fence line instead of at one distance for the whole track.
        private void BuildLimits()
        {
            limit = null;
            Transform walls = links.GuardWalls;
            if (walls == null || walls.childCount == 0) return;
            int n = line.Count;
            var raw = new float[n];
            const float cell = 20f;
            var grid = new Dictionary<long, List<int>>();
            for (int i = 0; i < n; i++)
            {
                long key = Key(Mathf.FloorToInt(line[i].x / cell), Mathf.FloorToInt(line[i].z / cell));
                if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>();
                l.Add(i);
            }
            foreach (Transform w in walls)
            {
                var box = w.GetComponent<BoxCollider>();
                Vector3 c = box != null ? w.TransformPoint(box.center) : w.position;
                Vector3 half = w.forward * (box != null ? box.size.z * 0.5f : 3f);
                // the two ends and the middle of the panel, each against its nearest sample
                for (int e = -1; e <= 1; e++)
                {
                    Vector3 p = c + half * e;
                    int best = -1; float bd = float.MaxValue;
                    int cx = Mathf.FloorToInt(p.x / cell), cz = Mathf.FloorToInt(p.z / cell);
                    for (int r = 1; r <= 4 && best < 0; r++) // walls stand up to ~50 m from the centre
                        for (int x = cx - r; x <= cx + r; x++)
                            for (int z = cz - r; z <= cz + r; z++)
                                if (grid.TryGetValue(Key(x, z), out var l))
                                    foreach (int i in l) { Vector3 d = line[i] - p; d.y *= 0.5f; float s = d.sqrMagnitude; if (s < bd) { bd = s; best = i; } }
                    if (best < 0) continue;
                    float h = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(line[best].x, line[best].z));
                    if (h > raw[best]) raw[best] = h;
                }
            }
            // spread over ±4 samples (~16 m) so every sample sees the walls beside it
            limit = new float[n];
            for (int i = 0; i < n; i++)
            {
                float m = 0f;
                for (int k = -4; k <= 4; k++) m = Mathf.Max(m, raw[((i + k) % n + n) % n]);
                limit[i] = m > 0f ? m + wallMargin : 0f;
            }
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        private float LimitAt(int i) => limit != null && limit[i] > 0f ? limit[i] : links.TrackLimit;

        private void Update()
        {
            if (notice != null && notice.activeSelf && Time.unscaledTime > noticeUntil) notice.SetActive(false);
            Race_Manager rm = links != null ? links.RaceManager : null;
            if (line.Count == 0 || rm == null || rm.raceUI == null || !rm.raceUI.activeInHierarchy) { outFor = 0f; return; }
            EasyCarController car = rm.PlayerCar;
            if (car == null) { outFor = 0f; return; }

            Vector3 p = car.transform.position;
            FindNearest(p);
            Vector3 c = line[nearest];
            float horizontal = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(c.x, c.z));
            float limitHere = LimitAt(nearest);
            // a lane counts as road too (the centreline can be off where the lanes split)
            if (horizontal > limitHere) horizontal = Mathf.Min(horizontal, LaneDistance(p));
            bool off = horizontal > limitHere || c.y - p.y > maxDrop;
            if (!off) lastGood = nearest;
            outFor = off ? outFor + Time.deltaTime : 0f;
            if (outFor >= delay) { outFor = 0f; PutBack(car); }
        }

        /// Nearest centreline sample; a local search around the last one, a full search now and then.
        private void FindNearest(Vector3 p)
        {
            int n = line.Count;
            bool full = Time.time >= fullSearchAt;
            int from = full ? 0 : nearest - 60, to = full ? n : nearest + 60;
            if (full) fullSearchAt = Time.time + 1.5f;
            float best = float.MaxValue; int bestI = nearest;
            for (int i = from; i < to; i++)
            {
                int k = ((i % n) + n) % n;
                Vector3 d = line[k] - p; d.y *= 0.5f; // prefer the road at the car's level (bridges, tunnels)
                float sq = d.sqrMagnitude;
                if (sq < best) { best = sq; bestI = k; }
            }
            nearest = bestI;
        }

        private void PutBack(EasyCarController car)
        {
            int n = line.Count;
            // back where the car left the track (not the geometrically nearest stretch, which may be a shortcut)
            int at = lastGood >= 0 ? lastGood : nearest;
            nearest = at;
            Vector3 c = line[at], next = line[(at + 3) % n];
            Vector3 forward = Vector3.ProjectOnPlane(next - c, Vector3.up).normalized;
            if (forward.sqrMagnitude < 1e-4f) forward = car.transform.forward;
            Vector3 pos = c;
            foreach (var hit in Physics.RaycastAll(c + Vector3.up * 8f, Vector3.down, 30f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.transform.root != car.transform.root && (pos == c || hit.point.y > pos.y)) pos = hit.point;
            pos += Vector3.up * lift;

            Rigidbody body = car.GetComponent<Rigidbody>();
            Quaternion rot = Quaternion.LookRotation(forward, Vector3.up);
            float speed = body != null ? Mathf.Min(body.linearVelocity.magnitude * keepSpeed, maxResetSpeed) : 0f;
            if (body != null)
            {
                body.position = pos; body.rotation = rot;
                body.linearVelocity = forward * speed; body.angularVelocity = Vector3.zero;
            }
            car.transform.SetPositionAndRotation(pos, rot);
            if (notice != null) { notice.SetActive(true); noticeUntil = Time.unscaledTime + noticeTime; }
        }
    }
}
