using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class PatronPatienceTests
    {
        [Test]
        public void EachPatronStartsWaitingOnTheirOwnArrival()
        {
            var first = new PatronPatience();
            Assert.That(first.Tick(15f), Is.False);
            var second = new PatronPatience();

            Assert.That(first.Tick(15f), Is.False);
            Assert.That(second.Tick(15f), Is.False);

            Assert.That(first.RemainingSeconds, Is.EqualTo(60f));
            Assert.That(second.RemainingSeconds, Is.EqualTo(75f));
        }

        [Test]
        public void SavedPatienceExpiresOnceAndDoesNotRewind()
        {
            var restored = new PatronPatience(120f, 24f);
            Assert.That(restored.RemainingFraction, Is.EqualTo(.2f).Within(.001f));
            Assert.That(restored.Tick(0f), Is.False);
            Assert.That(restored.Tick(-10f), Is.False);
            Assert.That(restored.Tick(float.PositiveInfinity), Is.False);
            Assert.That(restored.RemainingSeconds, Is.EqualTo(24f));

            Assert.That(restored.Tick(40f), Is.True);
            Assert.That(restored.Expired, Is.True);
            Assert.That(restored.RemainingSeconds, Is.Zero);
            Assert.That(restored.Tick(10f), Is.False);
        }

        [Test]
        public void MeterDrainsFromTheRightAndUsesTheOriginalUrgencyColors()
        {
            var host = new GameObject("Seat");
            var material = new Material(Shader.Find("TipsyXR/StationColor"));
            try
            {
                var meter = PatronPatienceMeter.Create(host.transform, Vector3.zero, material, material, material);
                var fill = meter.transform.Find("Patience remaining").GetComponent<Renderer>();
                float fullWidth = fill.transform.localScale.x;
                var properties = new MaterialPropertyBlock();
                fill.GetPropertyBlock(properties);
                Assert.That((Color32)properties.GetColor("_BaseColor"), Is.EqualTo(new Color32(60, 168, 71, 255)));

                meter.SetFraction(.15f);
                Assert.That(fill.transform.localScale.x, Is.EqualTo(fullWidth * .15f).Within(.001f));
                Assert.That(fill.transform.localPosition.x - fill.transform.localScale.x * .5f,
                    Is.EqualTo(-fullWidth * .5f).Within(.001f));
                fill.GetPropertyBlock(properties);
                Assert.That((Color32)properties.GetColor("_BaseColor"), Is.EqualTo(new Color32(184, 41, 35, 255)));

                meter.SetFraction(0f);
                Assert.That(fill.enabled, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(material);
            }
        }
    }
}
