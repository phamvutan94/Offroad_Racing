using System;
using UnityEngine;

namespace RaceUI
{
    /// <summary>Car paints (body tint). Unlocked from the season pass; each car remembers its own paint.</summary>
    [CreateAssetMenu(menuName = "RaceUI/Paint Config", fileName = "PaintConfig")]
    public sealed class PaintConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Paint
        {
            public string name = "RACING RED";
            public Color color = Color.red;
        }

        public Paint[] paints = new Paint[0];
        [Tooltip("Body material slot to paint per car (garage order); -1 = automatic (largest textured material)")]
        public int[] bodySlots = new int[0];

        public int BodySlot(int car) => bodySlots != null && car >= 0 && car < bodySlots.Length ? bodySlots[car] : -1;

        public Paint At(int i) => paints != null && i >= 0 && i < paints.Length ? paints[i] : null;
    }

    /// <summary>Paint unlocks, the paint chosen per car, and tinting a car's body.</summary>
    public static class CarPaint
    {
        public static event Action Changed;

        public static bool IsUnlocked(int paint) => PlayerPrefs.GetInt("Paint_Unlocked_" + paint, 0) == 1;
        public static void Unlock(int paint) { PlayerPrefs.SetInt("Paint_Unlocked_" + paint, 1); Changed?.Invoke(); }

        /// Paint of a car (-1 = original colours).
        public static int Get(int car) => PlayerPrefs.GetInt("Paint_Car" + car, -1);

        public static void Set(int car, int paint)
        {
            PlayerPrefs.SetInt("Paint_Car" + car, paint);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        /// Tints the body paint of a car: the material with the largest texture on its first body renderer.
        /// slotOverride: body material slot (-1 = automatic).
        public static void Apply(GameObject car, Color? tint, int slotOverride = -1)
        {
            if (car == null) return;
            Renderer body = BodyRenderer(car);
            if (body == null) return;
            int slot = slotOverride >= 0 && slotOverride < body.sharedMaterials.Length ? slotOverride : PaintSlot(body);
            if (slot < 0) return;
            var block = new MaterialPropertyBlock();
            if (tint.HasValue) block.SetColor(ColorId, tint.Value); // the paint colour times the body texture
            body.SetPropertyBlock(block, slot); // an empty block restores the material colour
        }

        public static void ApplySaved(GameObject car, int carIndex, PaintConfig config)
        {
            PaintConfig.Paint p = config != null ? config.At(Get(carIndex)) : null;
            Apply(car, p != null ? (Color?)p.color : null, config != null ? config.BodySlot(carIndex) : -1);
        }

        private static Renderer BodyRenderer(GameObject car)
        {
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
                if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0) return r;
            return null;
        }

        /// The body paint: the textured material covering the most triangles (not glass, wheels or lights).
        private static int PaintSlot(Renderer r)
        {
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
            int best = -1, most = 0;
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null || m.mainTexture == null) continue;
                string n = m.name.ToLowerInvariant();
                if (n.Contains("glass") || n.Contains("wheel") || n.Contains("light")) continue;
                int count = mesh != null && i < mesh.subMeshCount ? mesh.GetSubMesh(i).indexCount : m.mainTexture.width * m.mainTexture.height;
                if (count > most) { most = count; best = i; }
            }
            return best;
        }
    }
}
