using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Presentation
{
    public sealed class StationToolArt : MonoBehaviour
    {
        public static readonly Vector3 KnifeTip = new(.141f, -.012f, 0);
        public static readonly Vector3 KnifeHeel = new(0, -.030f, 0);
        public static readonly Vector3 KnifeGrip = new(-.083f, .004f, 0);
        public static readonly Vector3 ShaverTip = new(.109f, -.032f, 0);
        public static readonly Vector3 ShaverGrip = new(-.065f, .010f, 0);
        public static readonly Vector3 ShakerGrip = new(0, -.025f, 0);

        const int Wood = 0;
        const int WoodEnd = 1;
        const int Collar = 2;
        const int Steel = 3;
        const int SteelEdge = 4;
        const int SteelSpine = 5;

        const int ShakerBody = 0;
        const int ShakerPolish = 1;
        const int ShakerLid = 2;
        const int ShakerGasket = 3;
        const int ShakerRim = 4;
        const int ShakerSides = 12;

        static readonly Vector2[] HandleCorners =
        {
            new(-.58f, -1), new(.58f, -1), new(1, -.56f), new(1, .56f),
            new(.58f, 1), new(-.58f, 1), new(-1, .56f), new(-1, -.56f)
        };

        Mesh mesh;
        Material[] materials;

        public static void CreateKnife(Transform parent)
        {
            // The original knife's brown handle and stepped steel silhouette carry
            // over to a beveled grip and a narrow blade that reads from either eye.
            var model = new MeshBuilder(new Color32(151, 82, 51, 255), new Color32(92, 45, 38, 255),
                new Color32(67, 56, 49, 255), new Color32(174, 173, 171, 255),
                new Color32(223, 221, 217, 255), new Color32(110, 112, 112, 255));

            AddHandle(model, KnifeGrip.y, new[]
            {
                new HandleRing(-.142f, .010f, .010f), new HandleRing(-.135f, .014f, .014f),
                new HandleRing(-.029f, .015f, .015f), new HandleRing(-.019f, .012f, .013f),
                new HandleRing(-.008f, .016f, .015f), new HandleRing(.001f, .013f, .010f)
            });

            var blade = new[]
            {
                new BladeSection(KnifeHeel.x, .025f, KnifeHeel.y, .0045f),
                new BladeSection(.074f, .026f, -.028f, .0043f),
                new BladeSection(.110f, .022f, -.024f, .0035f),
                new BladeSection(.130f, .008f, -.020f, .0020f),
                new BladeSection(KnifeTip.x, KnifeTip.y, KnifeTip.y, 0)
            };
            var heel = blade[0];
            model.Face(SteelSpine, Vector3.left,
                heel.Upper(-1), heel.KnifeBevel(-1), heel.Lower(0), heel.KnifeBevel(1), heel.Upper(1));
            for (int i = 1; i < blade.Length; i++)
                AddKnifeBladeBand(model, blade[i - 1], blade[i]);

            Show(parent, "Faceted fruit knife", model);
        }

        public static void CreateIceShaver(Transform parent)
        {
            var model = new MeshBuilder(new Color32(125, 62, 47, 255), new Color32(82, 41, 36, 255),
                new Color32(193, 147, 81, 255), new Color32(144, 162, 169, 255),
                new Color32(220, 231, 229, 255), new Color32(87, 105, 121, 255));

            AddHandle(model, ShaverGrip.y, new[]
            {
                new HandleRing(-.119f, .011f, .012f), new HandleRing(-.111f, .017f, .016f),
                new HandleRing(-.026f, .018f, .019f), new HandleRing(-.013f, .016f, .016f),
                new HandleRing(-.006f, .019f, .018f), new HandleRing(.012f, .014f, .014f)
            });

            var chisel = new[]
            {
                new BladeSection(.010f, .022f, -.012f, .013f),
                new BladeSection(.038f, .015f, -.017f, .023f),
                new BladeSection(.081f, -.009f, -.029f, .029f),
                new BladeSection(ShaverTip.x, ShaverTip.y, ShaverTip.y, .025f)
            };
            var baseSection = chisel[0];
            model.Face(SteelSpine, Vector3.left,
                baseSection.Upper(-1), baseSection.Lower(-1), baseSection.Lower(1), baseSection.Upper(1));
            for (int i = 1; i < chisel.Length; i++)
            {
                var start = chisel[i - 1];
                var end = chisel[i];
                int top = i == chisel.Length - 1 ? SteelEdge : Steel;
                model.Face(top, Vector3.up,
                    start.Upper(-1), start.Upper(1), end.Upper(1), end.Upper(-1));
                model.Face(SteelSpine, Vector3.down,
                    start.Lower(-1), end.Lower(-1), end.Lower(1), start.Lower(1));
                model.Face(Steel, Vector3.forward,
                    start.Upper(1), start.Lower(1), end.Lower(1), end.Upper(1));
                model.Face(Steel, Vector3.back,
                    start.Upper(-1), end.Upper(-1), end.Lower(-1), start.Lower(-1));
            }

            Show(parent, "Faceted ice shaver", model);
        }

        public static void CreateShaker(Transform parent)
        {
            var model = new MeshBuilder(new Color32(153, 153, 153, 255), new Color32(207, 207, 207, 255),
                new Color32(164, 164, 164, 255), new Color32(52, 48, 46, 255),
                new Color32(106, 108, 109, 255));

            var bottom = new Vector2(.036f, -.123f);
            var baseRim = new Vector2(.042f, -.114f);
            var upperBody = new Vector2(.063f, .047f);
            var lip = new Vector2(.063f, .057f);
            var lidGasket = new Vector2(.059f, .064f);
            var lidRim = new Vector2(.062f, .073f);
            var lidShoulder = new Vector2(.054f, .093f);
            var top = new Vector2(.033f, .124f);

            model.Face(ShakerRim, Vector3.down, ShakerRing(bottom));
            AddShakerBand(model, ShakerRim, bottom, baseRim);
            for (int i = 0; i < ShakerSides; i++)
            {
                var lowerLeft = ShakerPoint(baseRim, i);
                var lowerRight = ShakerPoint(baseRim, i + 1);
                var upperLeft = ShakerPoint(upperBody, i);
                var upperRight = ShakerPoint(upperBody, i + 1);
                var normal = lowerLeft + lowerRight;
                normal.y = 0;

                // The silver band slopes across the original icon. Split the
                // faceted body into adjoining faces so it stays visible in stereo.
                float leftHeight = .42f + upperLeft.x * 2.6f;
                float rightHeight = .42f + upperRight.x * 2.6f;
                var highlightLowerLeft = Vector3.Lerp(lowerLeft, upperLeft, leftHeight);
                var highlightLowerRight = Vector3.Lerp(lowerRight, upperRight, rightHeight);
                var highlightUpperLeft = Vector3.Lerp(lowerLeft, upperLeft, leftHeight + .16f);
                var highlightUpperRight = Vector3.Lerp(lowerRight, upperRight, rightHeight + .16f);
                model.Face(ShakerBody, normal, lowerLeft, lowerRight, highlightLowerRight, highlightLowerLeft);
                model.Face(ShakerPolish, normal, highlightLowerLeft, highlightLowerRight, highlightUpperRight, highlightUpperLeft);
                model.Face(ShakerBody, normal, highlightUpperLeft, highlightUpperRight, upperRight, upperLeft);
            }

            AddShakerBand(model, ShakerRim, upperBody, lip);
            AddShakerBand(model, ShakerGasket, lip, lidGasket);
            AddShakerBand(model, ShakerGasket, lidGasket, lidRim);
            AddShakerBand(model, ShakerLid, lidRim, lidShoulder);
            AddShakerBand(model, ShakerLid, lidShoulder, top);
            model.Face(ShakerLid, Vector3.up, ShakerRing(top));

            Show(parent, "Faceted cocktail shaker", model);
        }

        static void AddHandle(MeshBuilder model, float height, HandleRing[] rings)
        {
            var firstRing = new Vector3[HandleCorners.Length];
            for (int side = 0; side < HandleCorners.Length; side++)
                firstRing[side] = HandlePoint(rings[0], height, side);
            model.Face(WoodEnd, Vector3.left, firstRing);

            for (int i = 1; i < rings.Length; i++)
            {
                int surface = i == 1 ? WoodEnd : (i >= rings.Length - 2 ? Collar : Wood);
                for (int side = 0; side < HandleCorners.Length; side++)
                {
                    int nextSide = (side + 1) % HandleCorners.Length;
                    var normal = HandleCorners[side] + HandleCorners[nextSide];
                    model.Face(surface, new Vector3(0, normal.x, normal.y),
                        HandlePoint(rings[i - 1], height, side), HandlePoint(rings[i - 1], height, nextSide),
                        HandlePoint(rings[i], height, nextSide), HandlePoint(rings[i], height, side));
                }
            }

            var lastRing = new Vector3[HandleCorners.Length];
            for (int side = 0; side < HandleCorners.Length; side++)
                lastRing[side] = HandlePoint(rings[^1], height, side);
            model.Face(Collar, Vector3.right, lastRing);
        }

        static Vector3 HandlePoint(HandleRing ring, float centerY, int corner)
        {
            var offset = HandleCorners[corner];
            return new Vector3(ring.X, centerY + offset.x * ring.HalfHeight, offset.y * ring.HalfWidth);
        }

        static void AddKnifeBladeBand(MeshBuilder model, BladeSection start, BladeSection end)
        {
            model.Face(SteelSpine, Vector3.up,
                start.Upper(-1), end.Upper(-1), end.Upper(1), start.Upper(1));
            model.Face(Steel, Vector3.forward,
                start.Upper(1), start.KnifeBevel(1), end.KnifeBevel(1), end.Upper(1));
            model.Face(Steel, Vector3.back,
                start.Upper(-1), end.Upper(-1), end.KnifeBevel(-1), start.KnifeBevel(-1));
            model.Face(SteelEdge, Vector3.down + Vector3.forward,
                start.KnifeBevel(1), start.Lower(0), end.Lower(0), end.KnifeBevel(1));
            model.Face(SteelEdge, Vector3.down + Vector3.back,
                start.KnifeBevel(-1), end.KnifeBevel(-1), end.Lower(0), start.Lower(0));
        }

        static void AddShakerBand(MeshBuilder model, int surface, Vector2 lowerRing, Vector2 upperRing)
        {
            for (int i = 0; i < ShakerSides; i++)
            {
                var first = ShakerPoint(lowerRing, i);
                var second = ShakerPoint(lowerRing, i + 1);
                var normal = first + second;
                normal.y = 0;
                model.Face(surface, normal, first, second, ShakerPoint(upperRing, i + 1), ShakerPoint(upperRing, i));
            }
        }

        static Vector3[] ShakerRing(Vector2 size)
        {
            var ring = new Vector3[ShakerSides];
            for (int i = 0; i < ring.Length; i++)
                ring[i] = ShakerPoint(size, i);
            return ring;
        }

        static Vector3 ShakerPoint(Vector2 size, int side)
        {
            float angle = (side + .5f) * (2 * Mathf.PI / ShakerSides);
            return new Vector3(Mathf.Cos(angle) * size.x, size.y, Mathf.Sin(angle) * size.x);
        }

        static void Show(Transform parent, string name, MeshBuilder model)
        {
            var node = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(StationToolArt));
            node.transform.SetParent(parent, false);
            var art = node.GetComponent<StationToolArt>();
            art.mesh = model.MakeMesh(name);
            art.materials = model.MakeMaterials(name);
            node.GetComponent<MeshFilter>().sharedMesh = art.mesh;
            var renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = art.materials;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnDestroy()
        {
            DestroyGenerated(mesh);
            if (materials == null) return;
            foreach (var material in materials) DestroyGenerated(material);
        }

        static void DestroyGenerated(Object generated)
        {
            if (!generated) return;
            if (Application.isPlaying) Destroy(generated);
            else DestroyImmediate(generated);
        }

        readonly struct HandleRing
        {
            public readonly float X;
            public readonly float HalfHeight;
            public readonly float HalfWidth;

            public HandleRing(float x, float halfHeight, float halfWidth)
            {
                X = x;
                HalfHeight = halfHeight;
                HalfWidth = halfWidth;
            }
        }

        readonly struct BladeSection
        {
            readonly float x, top, bottom, halfWidth;

            public BladeSection(float x, float top, float bottom, float halfWidth)
            {
                this.x = x;
                this.top = top;
                this.bottom = bottom;
                this.halfWidth = halfWidth;
            }

            public Vector3 Upper(float side) => new(x, top, halfWidth * side);
            public Vector3 Lower(float side) => new(x, bottom, halfWidth * side);
            public Vector3 KnifeBevel(float side) => new(x, Mathf.Lerp(bottom, top, .22f), halfWidth * side);
        }

        sealed class MeshBuilder
        {
            readonly Color32[] palette;
            readonly List<Vector3> vertices = new();
            readonly List<int>[] faces;

            public MeshBuilder(params Color32[] palette)
            {
                this.palette = palette;
                faces = new List<int>[palette.Length];
                for (int i = 0; i < faces.Length; i++)
                    faces[i] = new List<int>();
            }

            public void Face(int surface, Vector3 outside, params Vector3[] corners)
            {
                int start = vertices.Count;
                vertices.AddRange(corners);
                for (int i = 1; i < corners.Length - 1; i++)
                {
                    var cross = Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
                    if (cross.sqrMagnitude < 1e-14f) continue;
                    bool outward = Vector3.Dot(cross, outside) > 0f;
                    faces[surface].Add(start);
                    faces[surface].Add(start + (outward ? i : i + 1));
                    faces[surface].Add(start + (outward ? i + 1 : i));
                }
            }

            public Mesh MakeMesh(string name)
            {
                var result = new Mesh { name = name, subMeshCount = faces.Length };
                result.SetVertices(vertices);
                for (int i = 0; i < faces.Length; i++)
                    result.SetTriangles(faces[i], i);
                result.RecalculateBounds();
                result.RecalculateNormals();
                return result;
            }

            public Material[] MakeMaterials(string name)
            {
                var shader = Shader.Find("TipsyXR/StationColor");
                var result = new Material[palette.Length];
                for (int i = 0; i < result.Length; i++)
                    result[i] = new Material(shader) { name = name + " surface " + i, color = palette[i] };
                return result;
            }
        }
    }
}
