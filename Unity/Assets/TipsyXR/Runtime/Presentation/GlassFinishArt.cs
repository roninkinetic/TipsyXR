using System.Collections.Generic;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR.Presentation
{
    sealed class GlassFinishArt : MonoBehaviour
    {
        const int MaximumGarnishes = 10;
        const int RowWidth = 5;
        const string ArtPath = "Upstream/Pixel/Garnishes/";
        readonly Dictionary<string, Sprite> sprites = new();
        readonly SpriteRenderer[] garnishSlots = new SpriteRenderer[MaximumGarnishes];
        readonly SpriteRenderer[] iceSlots = new SpriteRenderer[2];
        Material spriteMaterial;
        DrinkVessel vessel;

        public void Bind(DrinkVessel glass) => vessel = glass;

        void LateUpdate()
        {
            if (!vessel || vessel.Mix == null) return;
            var mix = vessel.Mix;
            if (spriteMaterial == null && (mix.HasIce || mix.Garnishes.Count > 0))
                spriteMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            if (!spriteMaterial) return;

            float iceLevel = Mathf.Lerp(-.067f, .076f, mix.FillRatio);
            for (int i = 0; i < iceSlots.Length; i++)
            {
                if (mix.HasIce)
                {
                    var ice = iceSlots[i] ??= AddMarker("Ice in glass", 1);
                    Show(ice, "ice", new Vector3(i == 0 ? -.020f : .017f, iceLevel - .012f * i, -.003f),
                        .029f, i == 0 ? -12f : 16f);
                }
                else if (iceSlots[i]) iceSlots[i].enabled = false;
            }

            int count = Mathf.Min(MaximumGarnishes, mix.Garnishes.Count);
            for (int i = 0; i < count; i++)
            {
                var garnish = garnishSlots[i] ??= AddMarker("Garnish on rim", 2);
                int rowStart = i / RowWidth * RowWidth;
                int rowCount = Mathf.Min(RowWidth, count - rowStart);
                float x = (i - rowStart - (rowCount - 1) * .5f) * .030f;
                Show(garnish, mix.Garnishes[i], new Vector3(x, .092f + i / RowWidth * .026f, -.008f),
                    count <= 3 ? .045f : .033f, x * 155f);
            }
            for (int i = count; i < garnishSlots.Length; i++)
                if (garnishSlots[i]) garnishSlots[i].enabled = false;
        }

        SpriteRenderer AddMarker(string label, int layer)
        {
            var marker = new GameObject(label);
            marker.transform.SetParent(transform, false);
            var renderer = marker.AddComponent<SpriteRenderer>();
            renderer.sharedMaterial = spriteMaterial;
            renderer.sortingOrder = layer;
            return renderer;
        }

        void Show(SpriteRenderer renderer, string id, Vector3 position, float size, float angle)
        {
            if (string.IsNullOrEmpty(id)) { renderer.enabled = false; return; }
            if (!sprites.TryGetValue(id, out var sprite))
            {
                var texture = Resources.Load<Texture2D>(ArtPath + id);
                if (texture)
                {
                    Rect crop = PixelPresentation.VisibleRect(texture);
                    sprite = Sprite.Create(texture, crop, Vector2.one * .5f, Mathf.Max(crop.width, crop.height));
                }
                sprites.Add(id, sprite);
            }

            renderer.enabled = sprite;
            if (!sprite) return;
            if (renderer.sprite != sprite) renderer.sprite = sprite;
            var rotation = Quaternion.Euler(0f, 0f, angle);
            if (renderer.transform.localPosition != position || renderer.transform.localRotation != rotation)
                renderer.transform.SetLocalPositionAndRotation(position, rotation);
            var scale = Vector3.one * size;
            if (renderer.transform.localScale != scale) renderer.transform.localScale = scale;
        }

        void OnDestroy()
        {
            foreach (var sprite in sprites.Values)
                if (sprite) Destroy(sprite);
            if (spriteMaterial) Destroy(spriteMaterial);
        }
    }
}
