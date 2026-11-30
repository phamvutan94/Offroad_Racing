using System.Collections.Generic;
using ALIyerEdon;
using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Brightens the cars without touching the map:
    /// - a fill light whose culling mask is only the CarBody layer, turned with the chase camera so it lights
    ///   the side of the car the player sees;
    /// - a custom reflection probe with the map's baked cubemap at a higher intensity. In the built-in pipeline a
    ///   probe affects every renderer whose bounds touch it, so the probe sits far below the map and the car body
    ///   renderers are anchored there (CarBodyRenderers) — nothing else reaches it.
    /// In a race it lives in the shared race UI prefab and reads the scene from RaceSceneLinks (cars come from
    /// Race_Manager). In the garage the camera and probe are set directly and GarageCarSelector registers its car.
    /// </summary>
    public sealed class CarLighting : MonoBehaviour
    {
        [Tooltip("Race scenes: camera, map probe and cars come from here. Leave empty in the garage.")]
        [SerializeField] private RaceSceneLinks links;
        [Tooltip("Garage: the camera the fill light follows (race: RaceSceneLinks.FinishCamera)")]
        [SerializeField] private Transform cameraOverride;
        [Tooltip("Garage: the baked probe whose cubemap the car reuses (race: RaceSceneLinks.EnvironmentProbe)")]
        [SerializeField] private ReflectionProbe environmentOverride;
        [Header("Fill light (culling mask = CarBody layer only)")]
        [SerializeField] private Light fillLight;
        [Tooltip("Light direction relative to the camera: x = tilt down, y = turn right (degrees)")]
        [SerializeField] private Vector2 fillAngles = new Vector2(30f, 25f);
        [Header("Car reflections")]
        [SerializeField] private ReflectionProbe carProbe;
        [SerializeField] private Transform probeAnchor;
        [Tooltip("Intensity of the map cubemap on the cars (the map's own probe uses about 0.8)")]
        [SerializeField] private float reflectionIntensity = 2f;
        [Tooltip("Empty spot far from the map where the car-only probe and its anchor sit")]
        [SerializeField] private Vector3 probeSpot = new Vector3(0f, -5000f, 0f);

        private readonly HashSet<Car_Position> anchored = new HashSet<Car_Position>();
        private bool probeReady;

        private void Start()
        {
            if (carProbe == null || probeAnchor == null) return;
            ReflectionProbe env = environmentOverride != null ? environmentOverride : (links != null ? links.EnvironmentProbe : null);
            Texture cube = env != null ? env.texture : null;
            if (cube == null) { carProbe.enabled = false; return; }
            carProbe.mode = UnityEngine.Rendering.ReflectionProbeMode.Custom;
            carProbe.customBakedTexture = cube;
            carProbe.intensity = reflectionIntensity;
            carProbe.transform.position = probeSpot;
            probeAnchor.position = probeSpot;
            probeReady = true;
        }

        /// Points a car's body renderers at the car-only probe (the garage calls this for every car it shows).
        public void RegisterCar(GameObject car)
        {
            if (car == null) return;
            if (!probeReady) Start();
            if (!probeReady) return;
            var body = car.GetComponent<CarBodyRenderers>();
            if (body != null) body.SetProbeAnchor(probeAnchor);
        }

        private void LateUpdate()
        {
            Transform cam = cameraOverride != null ? cameraOverride : (links != null ? links.FinishCamera : null);
            if (fillLight != null && cam != null)
                fillLight.transform.rotation = cam.rotation * Quaternion.Euler(fillAngles.x, fillAngles.y, 0f);

            // race: cars are spawned by Race_Manager after the scene starts, anchor each one once
            if (links == null) return;
            Race_Manager rm = links.RaceManager;
            if (!probeReady || rm == null || rm.CarPositions == null) return;
            foreach (Car_Position car in rm.CarPositions)
            {
                if (car == null || anchored.Contains(car)) continue;
                anchored.Add(car);
                var body = car.GetComponent<CarBodyRenderers>();
                if (body != null) body.SetProbeAnchor(probeAnchor);
            }
        }
    }
}
