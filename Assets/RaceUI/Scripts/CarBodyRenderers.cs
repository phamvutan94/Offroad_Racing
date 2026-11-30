using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// The body and wheel renderers of a car (filled in the prefab). CarLighting points their reflection-probe
    /// anchor at its car-only probe, so only the cars pick up the brighter reflections.
    /// </summary>
    public sealed class CarBodyRenderers : MonoBehaviour
    {
        [SerializeField] private Renderer[] bodyRenderers;

        public void SetProbeAnchor(Transform anchor)
        {
            foreach (Renderer r in bodyRenderers) if (r != null) r.probeAnchor = anchor;
        }
    }
}
