using UnityEngine;

namespace RaceUI
{
    /// <summary>
    /// Counts the player's crashes for the "no crashes" star: hits on static world colliders (walls, fences,
    /// rocks) whose speed into the surface is above minImpactKmh. Scraping along a wall, landing on the ground
    /// and contacts with other cars do not count.
    /// </summary>
    public sealed class CarImpactCounter : MonoBehaviour
    {
        [Tooltip("Speed into the surface (km/h) from which a hit counts as a crash")]
        [SerializeField] private float minImpactKmh = 30f;
        [Tooltip("Contacts whose normal points up more than this are ground, not walls")]
        [SerializeField] private float maxNormalUp = 0.6f;

        public int Crashes { get; private set; }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision.rigidbody != null) return; // other cars and loose props
            if (collision.contactCount == 0) return;
            ContactPoint contact = collision.GetContact(0);
            if (Mathf.Abs(contact.normal.y) > maxNormalUp) return;
            float intoSurface = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)) * 3.6f;
            if (intoSurface >= minImpactKmh) Crashes++;
        }
    }
}
