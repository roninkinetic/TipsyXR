using System;
using System.Collections.Generic;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        void BuildOliveGlass(Transform prep)
        {
            var holder = Child("Olive glass", prep);
            holder.localPosition = new Vector3(.52f, .90f, .472f);
            // Keep parked bar tools clear of the holder and the open top available to hands.
            var baseCollider = holder.gameObject.AddComponent<BoxCollider>();
            baseCollider.center = new Vector3(0f, .030f, 0f);
            baseCollider.size = new Vector3(.116f, .060f, .116f);
            Shape("Olive glass foot", PrimitiveType.Cylinder, holder, Vector3.up * .008f,
                new Vector3(.110f, .008f, .110f), Material("Olive glass foot", new Color(.50f, .70f, .61f)), false);

            var wall = Child("Open glass wall", holder).gameObject;
            wall.AddComponent<MeshFilter>().sharedMesh = OliveGlassMesh();
            var glassMaterial = new Material(Resources.Load<Shader>("Shaders/IngredientGlass"))
            {
                name = "Olive glass walls",
                color = new Color(.65f, .89f, .78f, .40f)
            };
            wall.AddComponent<MeshRenderer>().sharedMaterial = glassMaterial;

            var label = Child("Olive glass label", holder);
            label.SetLocalPositionAndRotation(new Vector3(0f, .044f, -.065f), Quaternion.Euler(20f, 0f, 0f));
            Card(label, "Olive label paper", new Vector2(.134f, .043f), wheat, .003f);
            Text("Olive label", label, new Vector3(0f, 0f, -.011f), "OLIVES", .027f, Ink);

            StockOlive(holder, new Vector3(-.030f, .092f, -.014f), HeadCamera, glasses, FinishMessage, OnOlivePlaced);
            StockOlive(holder, new Vector3(.030f, .087f, .015f), HeadCamera, glasses, FinishMessage, OnOlivePlaced);
        }

        void OnOlivePlaced(DrinkVessel glass)
        {
            SelectGlass(glass);
            SaveCheckpoint();
        }

        internal static CutGarnishPickup StockOlive(Transform holder, Vector3 slot, Camera viewer,
            IReadOnlyList<DrinkVessel> glasses, Action<string> feedback, Action<DrinkVessel> onPlaced)
        {
            var pickup = CutGarnishPickup.Spawn(holder, slot, viewer, "olive", glasses, feedback, glass =>
            {
                StockOlive(holder, slot, viewer, glasses, feedback, onPlaced);
                onPlaced?.Invoke(glass);
            });
            if (pickup) pickup.ReturnLocation = "the olive glass";
            return pickup;
        }

        static Mesh OliveGlassMesh()
        {
            const int segments = 16;
            // Outer wall, thick lip, and inner wall leave the top open for the pickup.
            Vector2[] profile = { new(.052f, .012f), new(.067f, .106f), new(.058f, .106f), new(.045f, .016f) };
            var vertices = new Vector3[profile.Length * segments];
            var triangles = new int[(profile.Length - 1) * segments * 6];
            int face = 0;
            for (int ring = 0; ring < profile.Length; ring++)
            {
                Vector2 point = profile[ring];
                for (int side = 0; side < segments; side++)
                {
                    float angle = side * 2f * Mathf.PI / segments;
                    int from = ring * segments + side;
                    vertices[from] = new Vector3(Mathf.Cos(angle) * point.x, point.y, Mathf.Sin(angle) * point.x);
                    if (ring == 0) continue;
                    int next = ring * segments + (side + 1) % segments;
                    triangles[face++] = from - segments;
                    triangles[face++] = from;
                    triangles[face++] = next - segments;
                    triangles[face++] = next - segments;
                    triangles[face++] = from;
                    triangles[face++] = next;
                }
            }
            var mesh = new Mesh { name = "Open olive glass", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
