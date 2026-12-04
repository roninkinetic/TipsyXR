using System.Collections.Generic;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Presentation
{
    public sealed class SinkDumpEffect : MonoBehaviour
    {
        const int StreamSegments = 6;
        const int RippleSegments = 12;
        const int MaximumEffects = 3;

        struct Dump
        {
            public Vector3 Opening, Drain;
            public Grabbable Glass;
            public Color Liquid, Splash;
            public float Start, Duration, Amount;
            public bool SplashOnly;
        }

        readonly Dump[] dumps = new Dump[MaximumEffects];
        readonly List<Vector3> vertices = new(256);
        readonly List<Color32> colors = new(256);
        readonly List<int> triangles = new(648);
        int nextDump;
        Mesh mesh;
        MeshRenderer picture;
        Material material;
        Camera viewer;

        public bool IsAnimating => picture && picture.enabled;

        public void Play(Vector3 drain, Color drinkColor, float volumeMl,
            Grabbable heldGlass = null, Vector3 opening = default)
        {
            if (!Application.isPlaying || !(volumeMl > 0f) || !isActiveAndEnabled || !PrepareMesh()) return;

            float amount = Mathf.Clamp01(volumeMl / 250f);
            Color liquid = Color.Lerp(drinkColor, Color.white, .19f);
            Color splash = Color.Lerp(drinkColor, Color.white, .52f);
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                liquid = liquid.linear;
                splash = splash.linear;
            }
            dumps[nextDump] = new Dump
            {
                Opening = opening,
                Drain = transform.InverseTransformPoint(drain),
                Glass = heldGlass,
                Liquid = liquid,
                Splash = splash,
                Start = Time.time,
                Duration = Mathf.Lerp(.48f, .73f, amount),
                Amount = amount,
                SplashOnly = !heldGlass
            };
            nextDump = (nextDump + 1) % MaximumEffects;
        }

        bool PrepareMesh()
        {
            if (mesh) return true;
            // Its white texture and vertex tint give us alpha and stereo support without new assets.
            var shader = Shader.Find("TipsyXR/WorldText");
            if (!shader) return false;
            material = new Material(shader) { name = "Drink dump", mainTexture = Texture2D.whiteTexture };
            mesh = new Mesh { name = "Stream, droplets, and drain ripple" };
            mesh.MarkDynamic();

            var art = new GameObject("Drink dump animation", typeof(MeshFilter), typeof(MeshRenderer));
            art.transform.SetParent(transform, false);
            art.GetComponent<MeshFilter>().sharedMesh = mesh;
            picture = art.GetComponent<MeshRenderer>();
            picture.sharedMaterial = material;
            picture.shadowCastingMode = ShadowCastingMode.Off;
            picture.receiveShadows = false;
            picture.enabled = false;
            return true;
        }

        void LateUpdate()
        {
            if (!mesh) return;
            if (!viewer) viewer = Camera.main;
            var view = viewer ? transform.InverseTransformPoint(viewer.transform.position) : Vector3.back;
            vertices.Clear();
            colors.Clear();
            triangles.Clear();

            for (int i = 0; i < dumps.Length; i++)
            {
                ref Dump dump = ref dumps[i];
                if (dump.Duration <= 0f) continue;
                float phase = (Time.time - dump.Start) / dump.Duration;
                if (phase >= 1f) { dump = default; continue; }
                if (!dump.SplashOnly) DrawStream(dump, phase, view);
                DrawSplash(dump, phase, view);
            }

            picture.enabled = vertices.Count > 0;
            if (!picture.enabled) return;
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
        }

        internal static bool TryResolveStreamMouth(Grabbable glass, Vector3 opening, Transform sink, out Vector3 localMouth)
        {
            localMouth = default;
            if (!DrinkSink.IsTipped(glass, sink) ||
                !DrinkSink.IsOverBasin(sink.InverseTransformPoint(glass.GetTrackedPoint(opening)))) return false;

            // Match the rendered, interpolated glass instead of the hand pose ahead of physics.
            localMouth = sink.InverseTransformPoint(glass.transform.TransformPoint(opening));
            return DrinkSink.IsOverBasin(localMouth);
        }

        void DrawStream(Dump dump, float phase, Vector3 view)
        {
            if (phase >= .80f || !TryResolveStreamMouth(dump.Glass, dump.Opening, transform, out var mouth) ||
                mouth.y <= dump.Drain.y + .003f) return;
            var drop = dump.Drain - mouth;
            if (drop.sqrMagnitude < .00015f) return;
            Vector3 side = Vector3.Cross(drop, view - mouth).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.Cross(drop, Vector3.right).normalized;
            if (side.sqrMagnitude < .01f) side = Vector3.forward;

            float head = Mathf.Clamp01(phase / .20f);
            float tail = Mathf.InverseLerp(.49f, .80f, phase);
            float fade = 1f - Mathf.InverseLerp(.52f, .80f, phase);
            float width = Mathf.Lerp(.006f, .016f, dump.Amount) * Mathf.Lerp(.45f, 1f, fade);
            Color ink = dump.Liquid;
            ink.a = .88f * fade;
            Color streak = dump.Splash;
            streak.a = .94f * fade;

            int start = vertices.Count;
            for (int i = 0; i <= StreamSegments; i++)
            {
                float t = Mathf.Lerp(tail, head, (float)i / StreamSegments);
                var point = mouth + drop * t;
                point.y = mouth.y + drop.y * (.32f * t + .68f * t * t);
                var span = side * (width * Mathf.Lerp(1f, .55f, t));
                AddVertex(point - span, ink);
                AddVertex(point - span * .19f, streak);
                AddVertex(point + span * .16f, streak);
                AddVertex(point + span, ink);
                if (i == 0) continue;
                int a = start + (i - 1) * 4;
                AddQuad(a, a + 4, a + 5, a + 1);
                AddQuad(a + 1, a + 5, a + 6, a + 2);
                AddQuad(a + 2, a + 6, a + 7, a + 3);
            }
        }

        void DrawSplash(Dump dump, float phase, Vector3 view)
        {
            float startPhase = dump.SplashOnly ? 0f : .18f;
            if (phase < startPhase) return;
            float t = Mathf.InverseLerp(startPhase, 1f, phase);
            Vector3 center = dump.Drain + Vector3.up * .004f;
            float reach = Mathf.Lerp(.040f, .071f, dump.Amount);
            float radius = Mathf.Lerp(.010f, reach, t);
            float edge = Mathf.Lerp(.0033f, .0012f, t);
            Color ink = dump.Splash;
            ink.a = (1f - t) * .69f;

            int start = vertices.Count;
            for (int i = 0; i < RippleSegments; i++)
            {
                var heading = Radial(i * (2f * Mathf.PI / RippleSegments));
                AddVertex(center + heading * (radius - edge), ink);
                AddVertex(center + heading * radius, ink);
                int a = start + i * 2;
                int b = start + ((i + 1) % RippleSegments) * 2;
                AddQuad(a, b, b + 1, a + 1);
            }

            Vector3 cameraRight = Vector3.Cross(Vector3.up, view - center).normalized;
            if (cameraRight.sqrMagnitude < .01f) cameraRight = Vector3.right;
            int drops = dump.Amount < .35f ? 4 : 6;
            for (int i = 0; i < drops; i++)
            {
                float hop = (t - (i % 3) * .08f) / .64f;
                if (hop <= 0f || hop >= 1f) continue;
                var heading = Radial(i * (2f * Mathf.PI / drops) + .2f);
                var point = center + heading * Mathf.Lerp(.009f, reach, hop);
                point.y += (hop - hop * hop) * (.10f + .055f * dump.Amount);
                float size = Mathf.Lerp(.0045f, .0015f, hop);
                var along = Vector3.up * (size * 1.35f);
                var across = cameraRight * size;
                ink.a = (1f - hop) * .96f;
                int a = vertices.Count;
                AddVertex(point + along, ink);
                AddVertex(point + across, ink);
                AddVertex(point - along, ink);
                AddVertex(point - across, ink);
                AddQuad(a, a + 1, a + 2, a + 3);
            }
        }

        static Vector3 Radial(float angle) => new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        void AddVertex(Vector3 point, Color ink)
        {
            vertices.Add(point);
            colors.Add(ink);
        }

        void AddQuad(int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }

        void OnDisable()
        {
            System.Array.Clear(dumps, 0, dumps.Length);
            if (picture) picture.enabled = false;
        }

        void OnDestroy()
        {
            DestroyGenerated(mesh);
            DestroyGenerated(material);
            if (picture) DestroyGenerated(picture.gameObject);
        }

        static void DestroyGenerated(Object generated)
        {
            if (!generated) return;
            if (Application.isPlaying) Destroy(generated);
            else DestroyImmediate(generated);
        }
    }
}
