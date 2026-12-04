using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Presentation
{
    internal sealed class PropGuidanceGlow : MonoBehaviour
    {
        Mesh mesh;
        Material material;
        MeshRenderer picture;

        internal static PropGuidanceGlow Attach(Transform art, Bounds size, Texture texture, Vector4 rect)
        {
            var shader = Resources.Load<Shader>("Shaders/PropGuidanceGlow");
            if (!shader || !texture) return null;

            var drawing = new GameObject("Pixel guidance halo", typeof(MeshFilter), typeof(MeshRenderer), typeof(PropGuidanceGlow));
            drawing.transform.SetParent(art, false);
            drawing.transform.localPosition = new Vector3(0f, 0f, .001f);
            var glow = drawing.GetComponent<PropGuidanceGlow>();
            glow.picture = drawing.GetComponent<MeshRenderer>();

            var pixel = new Vector2(1f / texture.width, 1f / texture.height);
            // Expand the card outside the cropped source so even pixels on its edge can glow.
            float padU = 2.5f * pixel.x / rect.z;
            float padV = 2.5f * pixel.y / rect.w;
            float left = size.min.x - size.size.x * padU;
            float right = size.max.x + size.size.x * padU;
            float bottom = size.min.y - size.size.y * padV;
            float top = size.max.y + size.size.y * padV;
            glow.mesh = new Mesh
            {
                name = "Expanded pixel guidance card",
                vertices = new[] { new Vector3(left, bottom), new Vector3(left, top), new Vector3(right, top), new Vector3(right, bottom) },
                uv = new[] { new Vector2(-padU, -padV), new Vector2(-padU, 1f + padV),
                    new Vector2(1f + padU, 1f + padV), new Vector2(1f + padU, -padV) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            glow.mesh.RecalculateBounds();
            drawing.GetComponent<MeshFilter>().sharedMesh = glow.mesh;
            glow.material = new Material(shader) { name = "Pixel guidance glow", mainTexture = texture };
            glow.material.SetVector("_ArtRect", rect);
            glow.material.SetVector("_SourcePixel", new Vector4(pixel.x, pixel.y, 0f, 0f));
            glow.picture.sharedMaterial = glow.material;
            glow.picture.shadowCastingMode = ShadowCastingMode.Off;
            glow.picture.receiveShadows = false;
            glow.picture.enabled = false;
            return glow;
        }

        internal void Show(Color color)
        {
            picture.enabled = color.a > 0f;
            if (picture.enabled) material.SetColor("_GlowColor", color);
        }

        void OnDestroy()
        {
            if (Application.isPlaying)
            {
                Destroy(mesh);
                Destroy(material);
            }
            else
            {
                DestroyImmediate(mesh);
                DestroyImmediate(material);
            }
        }
    }
}
