using UnityEngine;

namespace TipsyXR.Presentation
{
    static class PixelPresentation
    {
        public static Rect VisibleRect(Texture2D texture)
        {
            if (!texture.isReadable) return new Rect(0, 0, texture.width, texture.height);
            var pixels = texture.GetPixels32();
            int left = texture.width, bottom = texture.height, right = -1, top = -1;
            for (int y = 0; y < texture.height; y++)
            {
                for (int x = 0; x < texture.width; x++)
                {
                    if (pixels[y * texture.width + x].a == 0) continue;
                    left = Mathf.Min(left, x);
                    right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y);
                    top = Mathf.Max(top, y);
                }
            }
            return right < left
                ? new Rect(0, 0, texture.width, texture.height)
                : new Rect(left, bottom, right - left + 1, top - bottom + 1);
        }
    }
}
