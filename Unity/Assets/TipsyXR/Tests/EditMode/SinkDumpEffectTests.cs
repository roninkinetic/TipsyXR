using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TipsyXR.Tests
{
    public sealed class SinkDumpEffectTests
    {
        const float HalfOpeningWidth = .164f;
        const float HalfOpeningDepth = .115f;
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly Vector3 GlassOpening = Vector3.up * .1f;
        readonly List<GameObject> objects = new();

        [TearDown]
        public void TearDown()
        {
            for (int i = objects.Count - 1; i >= 0; i--)
                if (objects[i]) Object.DestroyImmediate(objects[i]);
            objects.Clear();
        }

        [Test]
        public void InvertedMouthKeepsFollowingTheTrackedHandAcrossTheBasin()
        {
            Transform sink = Create("Sink").transform;
            sink.SetPositionAndRotation(new Vector3(2f, .9f, -3f), Quaternion.Euler(0f, 65f, 0f));
            Quaternion inverted = sink.rotation * Quaternion.Euler(180f, 0f, 0f);
            Vector3 start = new(-.13f, .14f, -.03f);
            Vector3 next = new(.13f, .17f, .03f);
            var glass = Create("Glass").AddComponent<Grabbable>();
            var hand = Create("Prep hand").AddComponent<XRHand>();
            SetPose(glass, hand, sink, start, sink.rotation);
            Assert.That(hand.TryGrab(glass, alignToGrip: false), Is.True);

            SetPose(glass, hand, sink, start, inverted);
            Assert.That(ResolveMouth(glass, sink, out Vector3 origin), Is.True);
            Assert.That(Vector3.Distance(origin, start), Is.LessThan(.00001f));

            SetPose(glass, hand, sink, next, inverted);
            Vector3 rendered = next - Vector3.right * .02f;
            glass.transform.position = HandPosition(sink, rendered, inverted);

            Assert.That(ResolveMouth(glass, sink, out Vector3 moved), Is.True);
            Assert.That(Vector3.Distance(origin, moved), Is.GreaterThan(.125f), "The stream must not freeze close to its starting point.");
            Assert.That(Vector3.Distance(moved, rendered), Is.LessThan(.00001f), "The stream should start at the rendered rim even when its tracked pose is ahead of it.");
        }

        [Test]
        public void StreamStopsWhenOutsideTheBasinUprightOrReleased()
        {
            Transform sink = Create("Sink").transform;
            Vector3 inside = new(0f, .13f, 0f);
            Quaternion inverted = Quaternion.Euler(180f, 0f, 0f);
            var glass = Create("Glass").AddComponent<Grabbable>();
            var hand = Create("Prep hand").AddComponent<XRHand>();
            SetPose(glass, hand, sink, inside, Quaternion.identity);
            Assert.That(hand.TryGrab(glass, alignToGrip: false), Is.True);

            SetPose(glass, hand, sink, inside, inverted);
            Assert.That(ResolveMouth(glass, sink, out _), Is.True);

            Vector3 outside = inside + Vector3.forward * (HalfOpeningDepth + .02f);
            hand.SetSimulationPose(HandPosition(sink, outside, inverted), inverted, true, false);
            Assert.That(ResolveMouth(glass, sink, out _), Is.False, "The hand has already moved the mouth clear of the rim.");

            SetPose(glass, hand, sink, inside, inverted);
            glass.transform.position = HandPosition(sink, outside, inverted);
            Assert.That(ResolveMouth(glass, sink, out _), Is.False, "The displayed mouth has not yet caught up with the hand inside the sink.");

            SetPose(glass, hand, sink, inside, Quaternion.identity);
            Assert.That(ResolveMouth(glass, sink, out _), Is.False);

            SetPose(glass, hand, sink, inside, inverted);
            Assert.That(ResolveMouth(glass, sink, out _), Is.True);
            hand.ReleaseHeld(false);
            Assert.That(ResolveMouth(glass, sink, out _), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AFullGlassSplashStaysWithinTheBasinThroughoutTheAnimation(bool heldPour)
        {
            var effect = Create("Sink effect").AddComponent<SinkDumpEffect>();
            var effectType = typeof(SinkDumpEffect);
            var dumpType = effectType.GetNestedType("Dump", BindingFlags.NonPublic);
            object dump = Activator.CreateInstance(dumpType);
            dumpType.GetField("Drain").SetValue(dump, new Vector3(0f, -.022f, .025f));
            dumpType.GetField("Amount").SetValue(dump, 1f);
            dumpType.GetField("Splash").SetValue(dump, Color.white);
            if (heldPour) dumpType.GetField("Glass").SetValue(dump, Create("Glass").AddComponent<Grabbable>());
            dumpType.GetField("SplashOnly").SetValue(dump, !heldPour);
            var vertices = (List<Vector3>)effectType.GetField("vertices", PrivateInstance).GetValue(effect);
            var drawSplash = effectType.GetMethod("DrawSplash", PrivateInstance);
            bool sawSplash = false;

            for (int frame = 0; frame <= 40; frame++)
            {
                vertices.Clear();
                drawSplash.Invoke(effect, new[] { dump, (object)(frame / 40f), new Vector3(.55f, .8f, .2f) });
                sawSplash |= vertices.Count > 0;
                foreach (Vector3 point in vertices)
                {
                    Assert.That(Mathf.Abs(point.x), Is.LessThan(HalfOpeningWidth));
                    Assert.That(Mathf.Abs(point.z), Is.LessThan(HalfOpeningDepth));
                }
            }

            Assert.That(sawSplash, Is.True);
        }

        GameObject Create(string name)
        {
            var instance = new GameObject(name);
            objects.Add(instance);
            return instance;
        }

        static Vector3 HandPosition(Transform sink, Vector3 localMouth, Quaternion orientation) =>
            sink.TransformPoint(localMouth) - orientation * GlassOpening;

        static void SetPose(Grabbable glass, XRHand hand, Transform sink, Vector3 localMouth, Quaternion orientation)
        {
            Vector3 position = HandPosition(sink, localMouth, orientation);
            glass.transform.SetPositionAndRotation(position, orientation);
            hand.SetSimulationPose(position, orientation, true, false);
        }

        static bool ResolveMouth(Grabbable glass, Transform sink, out Vector3 mouth)
        {
            var resolveMouth = typeof(SinkDumpEffect).GetMethod("TryResolveStreamMouth", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(resolveMouth, Is.Not.Null);
            object[] arguments = { glass, GlassOpening, sink, Vector3.zero };
            bool isPouring = (bool)resolveMouth.Invoke(null, arguments);
            mouth = (Vector3)arguments[3];
            return isPouring;
        }
    }
}
