using TipsyXR.Domain;
using UnityEngine;

namespace TipsyXR.Presentation
{
    public sealed class PatronPatienceMeter : MonoBehaviour
    {
        const float FillWidth = .258f;
        const float FillHeight = .020f;
        const float FillDepth = -.015f;
        static readonly int TintId = Shader.PropertyToID("_BaseColor");
        static readonly Color32 TrackColor = new Color32(54, 43, 34, 255);
        static readonly Color32[] TierColors =
        {
            new Color32(184, 41, 35, 255),
            new Color32(221, 107, 75, 255),
            new Color32(224, 179, 84, 255),
            new Color32(155, 184, 46, 255),
            new Color32(60, 168, 71, 255)
        };

        MaterialPropertyBlock tint;
        Renderer fill;
        int colorTier = -1;

        public float RemainingFraction { get; private set; }

        public static PatronPatienceMeter Create(Transform parent, Vector3 localPosition, Material cream, Material ink, Material fillMaterial)
        {
            var meterObject = new GameObject("Patience meter");
            var meter = meterObject.AddComponent<PatronPatienceMeter>();
            meter.tint = new MaterialPropertyBlock();
            meter.transform.SetParent(parent, false);
            meter.transform.localPosition = localPosition;
            AddFace(meter.transform, "Patience paper", -.003f, new Vector2(.312f, .054f), cream);
            AddFace(meter.transform, "Patience track outline", -.007f, new Vector2(.286f, .036f), ink);
            var track = AddFace(meter.transform, "Patience track", -.011f, new Vector2(.274f, .026f), fillMaterial);
            meter.SetTint(track, TrackColor);
            meter.fill = AddFace(meter.transform, "Patience remaining", FillDepth, new Vector2(FillWidth, FillHeight), fillMaterial);
            meter.SetFraction(1f);
            return meter;
        }

        public void SetFraction(float remaining)
        {
            if (!fill) return;
            RemainingFraction = DomainMath.IsFinite(remaining) ? Mathf.Clamp01(remaining) : 0f;
            fill.enabled = RemainingFraction > 0f;
            if (!fill.enabled) return;

            float width = FillWidth * RemainingFraction;
            fill.transform.localScale = new Vector3(width, FillHeight, .002f);
            fill.transform.localPosition = new Vector3((width - FillWidth) * .5f, 0f, FillDepth);
            int tier = Mathf.Min(Mathf.FloorToInt(RemainingFraction * TierColors.Length), TierColors.Length - 1);
            if (tier == colorTier) return;
            colorTier = tier;
            SetTint(fill, TierColors[tier]);
        }

        static Renderer AddFace(Transform parent, string name, float depth, Vector2 size, Material material)
        {
            var face = GameObject.CreatePrimitive(PrimitiveType.Cube);
            face.name = name;
            face.transform.SetParent(parent, false);
            face.transform.localPosition = new Vector3(0f, 0f, depth);
            face.transform.localScale = new Vector3(size.x, size.y, .002f);
            face.GetComponent<Collider>().enabled = false;
            var renderer = face.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        void SetTint(Renderer renderer, Color color)
        {
            tint.SetColor(TintId, color);
            renderer.SetPropertyBlock(tint);
        }
    }
}
