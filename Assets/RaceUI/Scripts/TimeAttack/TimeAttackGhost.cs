using System.Collections.Generic;
using ALIyerEdon;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Time attack in the race scene: records the player's car pose from the start, and replays the best run as a
    /// see-through ghost car (visual copy of that car: no physics, no collisions, no scripts). Lives in the shared
    /// race UI prefab and reads the scene from RaceSceneLinks; does nothing outside time attack.
    /// </summary>
    public sealed class TimeAttackGhost : MonoBehaviour
    {
        [SerializeField] private RaceSceneLinks links;
        [Tooltip("See-through material put on every renderer of the ghost car")]
        [SerializeField] private Material ghostMaterial;
        [SerializeField] private float sampleInterval = 0.05f;

        private readonly List<Vector3> positions = new List<Vector3>();
        private readonly List<Quaternion> rotations = new List<Quaternion>();
        private GhostRun best;
        private Transform ghost;
        private readonly List<Transform> wheels = new List<Transform>();
        private readonly List<Quaternion> wheelRest = new List<Quaternion>();
        private float wheelRadius = 0.4f, wheelAngle;
        private Vector3 lastGhostPos;
        private bool running, finished;
        private float clock, nextSample;

        public string Scene => gameObject.scene.name;
        public float BestTime => best != null ? best.time : TimeAttack.Best(Scene);

        private void Start()
        {
            if (!TimeAttack.Active) { enabled = false; return; }
            best = TimeAttack.LoadGhost(Scene);
        }

        private void Update()
        {
            Race_Manager rm = links.RaceManager;
            if (rm == null || rm.PlayerCar == null || finished) return;
            if (!running)
            {
                if (links.PauseMenu == null || !links.PauseMenu.raceIsStarted) return;
                running = true;
                clock = 0f; nextSample = 0f;
                if (best != null && best.positions.Length > 1) SpawnGhost(rm);
            }

            clock += Time.deltaTime;
            Transform car = rm.PlayerCar.transform;
            while (clock >= nextSample)
            {
                positions.Add(car.position);
                rotations.Add(car.rotation);
                nextSample += sampleInterval;
            }
            MoveGhost();
        }

        /// The finished run (null when nothing was recorded).
        public GhostRun Finish(float raceTime, int car)
        {
            finished = true;
            if (ghost != null) ghost.gameObject.SetActive(false);
            if (positions.Count < 2) return null;
            return new GhostRun { car = car, time = raceTime, interval = sampleInterval, positions = positions.ToArray(), rotations = rotations.ToArray() };
        }

        private void MoveGhost()
        {
            if (ghost == null) return;
            float f = clock / best.interval;
            int i = Mathf.FloorToInt(f);
            if (i >= best.positions.Length - 1)
            {
                // the best run is over: park the ghost at its finish
                ghost.SetPositionAndRotation(best.positions[best.positions.Length - 1], best.rotations[best.rotations.Length - 1]);
                return;
            }
            float t = f - i;
            ghost.SetPositionAndRotation(Vector3.Lerp(best.positions[i], best.positions[i + 1], t),
                                         Quaternion.Slerp(best.rotations[i], best.rotations[i + 1], t));
            SpinWheels();
        }

        /// Visual-only copy of the record car: only its meshes are copied (no scripts, physics or colliders).
        private void SpawnGhost(Race_Manager rm)
        {
            GameObject prefab = best.car >= 0 && best.car < rm.playerPrefabs.Length ? rm.playerPrefabs[best.car] : null;
            if (prefab == null) return;
            var root = new GameObject("Ghost").transform;
            CopyMeshes(prefab.transform, root);
            root.SetPositionAndRotation(best.positions[0], best.rotations[0]);
            ghost = root;
            FindWheels(root);
            lastGhostPos = root.position;
        }

        /// The wheel transforms of the copy (named like the car's wheel colliders) and their radius.
        private void FindWheels(Transform root)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>())
            {
                string n = t.name.ToUpperInvariant();
                if (n != "FR" && n != "FL" && n != "BR" && n != "BL") continue;
                // only the transform that carries the wheel mesh (a holder of the same name may sit above it)
                var mf = t.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                wheels.Add(t);
                wheelRest.Add(t.localRotation);
                wheelRadius = Mathf.Max(0.1f, mf.sharedMesh.bounds.extents.y * Mathf.Abs(t.lossyScale.y));
            }
        }

        /// Rolls the wheels by the distance the ghost moved forward since the last frame.
        private void SpinWheels()
        {
            if (wheels.Count == 0) return;
            Vector3 move = ghost.position - lastGhostPos;
            lastGhostPos = ghost.position;
            float forward = Vector3.Dot(move, ghost.forward);
            wheelAngle = (wheelAngle + forward / wheelRadius * Mathf.Rad2Deg) % 360f;
            for (int i = 0; i < wheels.Count; i++)
                wheels[i].localRotation = wheelRest[i] * Quaternion.Euler(wheelAngle, 0f, 0f);
        }

        private void CopyMeshes(Transform src, Transform dst)
        {
            var filter = src.GetComponent<MeshFilter>();
            var meshRenderer = src.GetComponent<MeshRenderer>();
            var skinned = src.GetComponent<SkinnedMeshRenderer>();
            Mesh mesh = filter != null && meshRenderer != null ? filter.sharedMesh : skinned != null ? skinned.sharedMesh : null;
            Renderer source = meshRenderer != null ? (Renderer)meshRenderer : skinned;
            if (mesh != null && source != null && source.enabled && src.gameObject.activeSelf)
            {
                dst.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = dst.gameObject.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, source.sharedMaterials.Length)];
                for (int m = 0; m < mats.Length; m++) mats[m] = ghostMaterial;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            foreach (Transform child in src)
            {
                if (!child.gameObject.activeSelf || child.GetComponent<ParticleSystem>() != null) continue;
                var c = new GameObject(child.name).transform;
                c.SetParent(dst, false);
                c.localPosition = child.localPosition; c.localRotation = child.localRotation; c.localScale = child.localScale;
                CopyMeshes(child, c);
            }
        }
    }
}
