using System.Collections.Generic;
using TipsyXR.Presentation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TipsyXR.Gameplay.Minigames
{
    // Artwork stays on the shared board plane so the same guide lines read in either eye.
    sealed class CuttingBoardArt
    {
        const string GarnishArt = "Upstream/Pixel/Garnishes/";
        static readonly Color GuideGreen = new Color32(99, 242, 124, 255);
        static readonly Color CoreRed = new Color32(237, 82, 80, 255);

        readonly GameObject root;
        readonly Mesh pieceMesh;
        readonly Mesh greenMesh;
        readonly Mesh redMesh;
        readonly MeshRenderer workpiece;
        readonly Material workpieceMaterial;
        readonly Material greenMaterial;
        readonly Material redMaterial;
        readonly Material contactMaterial;
        readonly Transform contactMarker;
        readonly List<Vector3> guideVertices = new List<Vector3>(384);
        readonly List<int> guideIndices = new List<int>(576);

        public CuttingBoardArt(Transform board, Material guideMaterial)
        {
            root = new GameObject("Original cutting artwork");
            root.transform.SetParent(board, false);

            Shader artShader = Resources.Load<Shader>("Shaders/PixelProp");
            workpieceMaterial = new Material(artShader)
            {
                name = "Original fruit and ice"
            };
            greenMaterial = CreateGuideMaterial(guideMaterial, GuideGreen);
            redMaterial = CreateGuideMaterial(guideMaterial, CoreRed);
            contactMaterial = CreateGuideMaterial(guideMaterial, new Color32(255, 218, 123, 255));
            workpiece = AddMesh("Fruit or ice", workpieceMaterial, out pieceMesh);
            AddMesh("Cut guides", greenMaterial, out greenMesh);
            AddMesh("Ice core", redMaterial, out redMesh);
            var contact = MinigameDialArt.MakeLine(root.transform, "Blade contact", contactMaterial, .0026f, 0f, 16);
            contact.loop = true;
            MinigameDialArt.Arc(contact, 0f, 360f - 360f / contact.positionCount, .0105f);
            contactMarker = contact.transform;
            contactMarker.localRotation = Quaternion.Euler(90f, 0f, 0f);
            contactMarker.gameObject.SetActive(false);
            root.SetActive(false);
        }

        public void ShowFruit(string sprite, float halfSize, Vector2 direction)
        {
            Rect crop = SetArtwork(sprite);
            float aspect = crop.width / Mathf.Max(crop.height, 1f);
            Vector2 half = aspect >= 1f ? new Vector2(halfSize, halfSize / aspect) : new Vector2(halfSize * aspect, halfSize);
            SetPiece(new[]
            {
                new Vector2(-half.x, -half.y), new Vector2(half.x, -half.y),
                new Vector2(half.x, half.y), new Vector2(-half.x, half.y)
            }, half);
            redMesh.Clear();
            ShowFruitGuide(direction, halfSize);
            root.SetActive(true);
        }

        public void ShowFruitGuide(Vector2 direction, float halfSize)
        {
            StartGuides();
            Vector2 extent = direction.normalized * (halfSize + .013f);
            AddDashedLine(-extent, extent, 11, .0055f);
            StoreGuides(greenMesh);
        }

        public void ShowIce(IReadOnlyList<Vector2> shape, float halfSize, float core, float rim)
        {
            SetArtwork("ice");
            UpdateIce(shape, halfSize);

            StartGuides();
            AddRing(core, 36, .0028f);
            StoreGuides(redMesh);

            StartGuides();
            AddRing(rim, 44, .003f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var tangent = new Vector2(-radial.y, radial.x);
                Vector2 contact = radial * (rim - .008f);
                AddDashedLine(contact - tangent * .039f, contact + tangent * .039f, 3, .0028f);
            }
            StoreGuides(greenMesh);
            root.SetActive(true);
        }

        public void UpdateIce(IReadOnlyList<Vector2> shape, float halfSize)
        {
            SetPiece(shape, new Vector2(halfSize, halfSize));
        }

        public void ShowContact(Vector2 point, bool touching)
        {
            if (contactMarker.gameObject.activeSelf != touching) contactMarker.gameObject.SetActive(touching);
            if (touching) contactMarker.localPosition = new Vector3(point.x, .025f, point.y);
        }

        Rect SetArtwork(string id)
        {
            Texture2D texture = Resources.Load<Texture2D>(GarnishArt + id);
            workpiece.enabled = texture;
            if (!texture) return new Rect(0f, 0f, 1f, 1f);
            Rect crop = PixelPresentation.VisibleRect(texture);
            workpieceMaterial.mainTexture = texture;
            workpieceMaterial.SetVector("_ArtRect", new Vector4(crop.x / texture.width, crop.y / texture.height,
                crop.width / texture.width, crop.height / texture.height));
            return crop;
        }

        void SetPiece(IReadOnlyList<Vector2> shape, Vector2 half)
        {
            pieceMesh.Clear();
            var points = new Vector3[shape.Count];
            var uv = new Vector2[shape.Count];
            var indices = new int[(shape.Count - 2) * 3];
            for (int i = 0; i < shape.Count; i++)
            {
                Vector2 point = shape[i];
                points[i] = new Vector3(point.x, .013f, point.y);
                uv[i] = new Vector2(point.x / (2f * half.x) + .5f, point.y / (2f * half.y) + .5f);
            }

            for (int i = 0; i < shape.Count - 2; i++)
            {
                indices[i * 3] = 0;
                indices[i * 3 + 1] = i + 2;
                indices[i * 3 + 2] = i + 1;
            }
            pieceMesh.vertices = points;
            pieceMesh.uv = uv;
            pieceMesh.triangles = indices;
            pieceMesh.RecalculateBounds();
        }

        void AddRing(float radius, int edges, float width)
        {
            for (int i = 0; i < edges; i++)
            {
                float angle = i * 2f * Mathf.PI / edges;
                float next = (i + 1) * 2f * Mathf.PI / edges;
                var a = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                var b = new Vector2(Mathf.Cos(next), Mathf.Sin(next)) * radius;
                AddGuideSegment(a, b, width);
            }
        }

        void AddDashedLine(Vector2 from, Vector2 to, int count, float width)
        {
            for (int i = 0; i < count; i++)
                AddGuideSegment(Vector2.Lerp(from, to, (float)i / count),
                    Vector2.Lerp(from, to, (i + .62f) / count), width);
        }

        void AddGuideSegment(Vector2 a, Vector2 b, float width)
        {
            Vector2 direction = (b - a).normalized;
            Vector2 edge = new Vector2(-direction.y, direction.x) * (width * .5f);
            int first = guideVertices.Count;
            AddGuidePoint(a - edge);
            AddGuidePoint(a + edge);
            AddGuidePoint(b + edge);
            AddGuidePoint(b - edge);
            guideIndices.Add(first);
            guideIndices.Add(first + 1);
            guideIndices.Add(first + 2);
            guideIndices.Add(first);
            guideIndices.Add(first + 2);
            guideIndices.Add(first + 3);
        }

        void AddGuidePoint(Vector2 point) => guideVertices.Add(new Vector3(point.x, .018f, point.y));

        void StartGuides()
        {
            guideVertices.Clear();
            guideIndices.Clear();
        }

        void StoreGuides(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(guideVertices);
            mesh.SetTriangles(guideIndices, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        MeshRenderer AddMesh(string label, Material material, out Mesh mesh)
        {
            var node = new GameObject(label);
            node.transform.SetParent(root.transform, false);
            mesh = new Mesh { name = label };
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static Material CreateGuideMaterial(Material source, Color color)
        {
            var material = source ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.color = color;
            return material;
        }

        public void Hide() { root.SetActive(false); }

        public void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(pieceMesh);
            Object.Destroy(greenMesh);
            Object.Destroy(redMesh);
            Object.Destroy(workpieceMaterial);
            Object.Destroy(greenMaterial);
            Object.Destroy(redMaterial);
            Object.Destroy(contactMaterial);
        }
    }
}
