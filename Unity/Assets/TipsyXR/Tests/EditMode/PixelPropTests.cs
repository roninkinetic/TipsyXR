using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace TipsyXR.Tests
{
    public sealed class PixelPropTests
    {
        readonly List<GameObject> objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [TestCase("gin", 1f)]
        [TestCase("spirit", -1f)]
        public void HeldBottleFacesBothEyesEndOnAndKeepsItsPhysicalOpening(string ingredient, float end)
        {
            var viewer = CreateViewer();
            var body = Create("Bottle");
            var grab = body.AddComponent<Grabbable>();
            var spout = Create("Spout").transform;
            spout.SetParent(body.transform, false);
            Assert.That(PixelProp.AddBottle(body.transform, viewer, ingredient, .135f, .29f,
                Vector3.up * .01f, spout), Is.True);
            var picture = body.GetComponentInChildren<PixelProp>();
            Assert.That(picture.transform.localPosition, Is.EqualTo(Vector3.zero));

            var hand = Create("Hand").AddComponent<XRHand>();
            Assert.That(hand.TryGrab(grab, alignToGrip: false), Is.True);
            viewer.transform.position = Vector3.up * (.36f * end);
            viewer.transform.rotation = Quaternion.LookRotation(-viewer.transform.position, Vector3.back);
            picture.FaceViewer();

            foreach (float lateralOffset in new[] { -.033f, .033f })
            {
                Vector3 eye = viewer.transform.position + viewer.transform.right * lateralOffset;
                float frontFacing = Vector3.Dot(-picture.transform.forward, (eye - spout.position).normalized);
                Assert.That(frontFacing, Is.GreaterThan(.95f), "The art should stay face-on for either eye.");
            }
            Assert.That(Vector3.Distance(picture.transform.TransformPoint(spout.localPosition), spout.position),
                Is.LessThan(.00001f), "Reorienting the artwork must leave the pouring anchor in place.");

            hand.ReleaseHeld(false);
            viewer.transform.position = Vector3.back;
            picture.FaceViewer();
            Assert.That(picture.transform.localPosition, Is.EqualTo(Vector3.zero));
            Assert.That(Vector3.Dot(picture.transform.up, Vector3.up), Is.GreaterThan(.999f));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void HeldDrinkRollDoesNotSnapWhenTheCameraUpAngleWraps(bool glass)
        {
            var viewer = CreateViewer();
            var body = Create(glass ? "Glass" : "Bottle");
            var grab = body.AddComponent<Grabbable>();
            var opening = Create("Opening").transform;
            opening.SetParent(body.transform, false);
            if (glass)
            {
                opening.localPosition = Vector3.up * .10f;
                var vessel = body.AddComponent<DrinkVessel>();
                vessel.Initialize(250f, "shot", mouth: opening);
                Assert.That(PixelProp.AddShotGlass(body.transform, viewer, vessel, .182f, .20f, Vector3.zero), Is.True);
            }
            else
            {
                Assert.That(PixelProp.AddBottle(body.transform, viewer, "gin", .135f, .29f,
                    Vector3.up * .01f, opening), Is.True);
            }
            var picture = body.GetComponentInChildren<PixelProp>();
            var hand = Create("Hand").AddComponent<XRHand>();
            Assert.That(hand.TryGrab(grab, alignToGrip: false), Is.True);

            var direction = new Vector3(0f, .94f, -Mathf.Sqrt(1f - .94f * .94f));
            var up = Vector3.ProjectOnPlane(Vector3.up, direction).normalized;
            viewer.transform.position = .4f * direction;
            viewer.transform.rotation = Quaternion.LookRotation(-direction, Quaternion.AngleAxis(179f, direction) * up);
            picture.FaceViewer();
            Quaternion beforeWrap = picture.transform.rotation;

            viewer.transform.rotation = Quaternion.LookRotation(-direction, Quaternion.AngleAxis(-179f, direction) * up);
            var advance = typeof(PixelProp).GetMethod("FaceViewer", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(float) }, null);
            Assert.That(advance, Is.Not.Null);
            object[] frame = { 1f / 72f };
            advance.Invoke(picture, frame);

            Assert.That(Quaternion.Angle(beforeWrap, picture.transform.rotation), Is.InRange(1f, 8f));
            Assert.That(Vector3.Dot(-picture.transform.forward, direction), Is.GreaterThan(.999f));
            Assert.That(Vector3.Distance(picture.transform.TransformPoint(opening.localPosition), opening.position), Is.LessThan(.00001f));

            for (int step = 0; step < 24; step++) advance.Invoke(picture, frame);
            Quaternion settled = picture.transform.rotation;
            advance.Invoke(picture, frame);
            Assert.That(Quaternion.Angle(settled, picture.transform.rotation), Is.LessThan(.1f));
            Assert.That(Quaternion.Angle(beforeWrap, settled), Is.GreaterThan(40f));
        }

        [Test]
        public void BottleWritesDepthWhileShotGlassKeepsItsOwnTransparentSortGroup()
        {
            var viewer = CreateViewer();
            var bottle = Create("Bottle");
            Assert.That(PixelProp.AddBottle(bottle.transform, viewer, "gin", .135f, .29f, Vector3.zero), Is.True);
            var bottleMaterial = bottle.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Assert.That(bottleMaterial.renderQueue, Is.EqualTo((int)RenderQueue.AlphaTest));
            Assert.That(bottleMaterial.GetFloat("_WriteDepth"), Is.EqualTo(1f));

            var glass = Create("Glass");
            var vessel = glass.AddComponent<DrinkVessel>();
            vessel.Initialize(250f, "shot");
            Assert.That(PixelProp.AddShotGlass(glass.transform, viewer, vessel, .182f, .20f, Vector3.zero), Is.True);
            var glassArt = glass.GetComponentInChildren<MeshRenderer>();
            Assert.That(glassArt.sharedMaterial.renderQueue, Is.EqualTo((int)RenderQueue.Transparent));
            Assert.That(glassArt.sharedMaterial.GetFloat("_WriteDepth"), Is.Zero);
            Assert.That(glassArt.GetComponent<SortingGroup>(), Is.Not.Null);
        }

        GameObject Create(string name)
        {
            var instance = new GameObject(name);
            objects.Add(instance);
            return instance;
        }

        Camera CreateViewer()
        {
            var viewer = Create("Viewer").AddComponent<Camera>();
            viewer.enabled = false;
            viewer.transform.position = Vector3.back;
            return viewer;
        }
    }
}
