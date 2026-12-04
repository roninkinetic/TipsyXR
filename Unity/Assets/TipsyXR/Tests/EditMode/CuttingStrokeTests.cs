using System.Collections.Generic;
using NUnit.Framework;
using TipsyXR.Gameplay.Minigames;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class CuttingStrokeTests
    {
        [TestCase(.04f, .011f, true)]
        [TestCase(.15f, .011f, false)]
        [TestCase(.04f, .14f, false)]
        public void CutsCannotBridgeATrackingJumpOrStalledFrame(float distance, float seconds, bool continuous)
        {
            Assert.That(CuttingStroke.IsContinuousMotion(Vector3.zero, Vector3.right * distance, seconds),
                Is.EqualTo(continuous));
        }

        [TestCase(.075f)]
        [TestCase(-.045f)]
        public void AStrokeOutsideTheContactDepthCannotCut(float height)
        {
            Assert.That(CuttingStroke.TryProjectBoardContact(new Vector3(0, height, -.16f),
                new Vector3(0, height, .16f), -.025f, .04f, out _, out _), Is.False);
        }

        [Test]
        public void OnlyThePartOfAStrokeAfterTheBladeTouchesTheWorkpieceCounts()
        {
            const float top = .04f;
            Vector3 above = new Vector3(.0f, .08f, -.16f);
            Vector3 inFruit = new Vector3(.0f, .0f, .16f);
            Assert.That(CuttingStroke.TryProjectBoardContact(above, inFruit, -.025f, top,
                out Vector2 start, out Vector2 end), Is.True);
            Assert.That(start.y, Is.Zero.Within(.001f));
            Assert.That(end.y, Is.EqualTo(.16f).Within(.001f));
            Assert.That(CuttingStroke.MatchesFruitGuide(start, end, Vector2.up, .09f, .03f), Is.False);
        }

        [Test]
        public void LemonStrokeMustPassBothEndsOfTheSameGuide()
        {
            var near = new Vector2(.01f, -.16f);
            var far = new Vector2(.02f, .16f);
            Assert.That(CuttingStroke.MatchesFruitGuide(near, far, Vector2.up, .09f, .03f), Is.True);
            Assert.That(CuttingStroke.MatchesFruitGuide(far, near, Vector2.up, .09f, .03f), Is.True);
            Assert.That(CuttingStroke.MatchesFruitGuide(near, Vector2.zero, Vector2.up, .09f, .03f), Is.False);
            Assert.That(CuttingStroke.MatchesFruitGuide(near, new Vector2(.12f, .16f), Vector2.up, .09f, .03f), Is.False);
        }

        [Test]
        public void LemonGuideDistinguishesIncompleteStrokesFromMissedAlignment()
        {
            const float radius = .09f, tolerance = .031f;
            var start = new Vector2(0f, -.16f);
            Assert.That(CuttingStroke.EvaluateFruitGuide(start, new Vector2(0f, .06f), Vector2.up, radius, tolerance),
                Is.EqualTo(CuttingStroke.FruitGuideResult.Incomplete));
            Assert.That(CuttingStroke.EvaluateFruitGuide(start, new Vector2(.12f, .16f), Vector2.up, radius, tolerance),
                Is.EqualTo(CuttingStroke.FruitGuideResult.OffGuide));
            Assert.That(CuttingStroke.EvaluateFruitGuide(start, new Vector2(.01f, .16f), Vector2.up, radius, tolerance),
                Is.EqualTo(CuttingStroke.FruitGuideResult.Cut));
        }

        [Test]
        public void ShavingTheRimRemovesIceWhilePreservingTheCore()
        {
            List<Vector2> block = IceBlock();
            var a = new Vector2(-.18f, .095f);
            var b = new Vector2(.18f, .095f);
            Assert.That(CuttingStroke.CrossesIce(block, a, b, out float length), Is.True);
            Assert.That(length, Is.EqualTo(.28f).Within(.001f));
            Assert.That(CuttingStroke.DistanceToSegment(Vector2.zero, a, b), Is.GreaterThan(.074f));
            List<Vector2> shaved = CuttingStroke.KeepCenterSide(block, a, b);
            Assert.That(CuttingStroke.Area(shaved), Is.EqualTo(.28f * .235f).Within(.0002f));
            foreach (Vector2 vertex in shaved) Assert.That(vertex.y, Is.LessThanOrEqualTo(.0951f));
            Assert.That(CuttingStroke.CrossesIce(shaved, new Vector2(-.18f, .118f), new Vector2(.18f, .118f), out _), Is.False);
        }

        [Test]
        public void EightTangentPassesProduceAnIceBallInsideTheFinishRadius()
        {
            List<Vector2> ice = IceBlock();
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var tangent = new Vector2(-radial.y, radial.x);
                Vector2 midpoint = radial * .095f;
                Vector2 a = midpoint - tangent * .18f;
                Vector2 b = midpoint + tangent * .18f;
                if (CuttingStroke.CrossesIce(ice, a, b, out _)) ice = CuttingStroke.KeepCenterSide(ice, a, b);
            }

            Assert.That(ice.Count, Is.EqualTo(8));
            foreach (Vector2 vertex in ice) Assert.That(vertex.magnitude, Is.LessThan(.116f));
        }

        [Test]
        public void RemainingIceAllowsShortCornerShavesInsideTheOriginalBlock()
        {
            var original = IceBlock();
            var ice = CuttingStroke.KeepCenterSide(original, new Vector2(-.18f, .095f), new Vector2(.18f, .095f));
            ice = CuttingStroke.KeepCenterSide(ice, new Vector2(.095f, -.18f), new Vector2(.095f, .18f));
            var near = new Vector2(.03f, .104f);
            var far = new Vector2(.104f, .03f);

            Assert.That(CuttingStroke.IsInsideIce(original, near), Is.True);
            Assert.That(CuttingStroke.IsInsideIce(original, far), Is.True);
            Assert.That(CuttingStroke.IsInsideIce(ice, near), Is.False);
            Assert.That(CuttingStroke.IsInsideIce(ice, far), Is.False);
            Assert.That(CuttingStroke.CrossesIce(ice, near, far, out _), Is.True);
            var shaved = CuttingStroke.KeepCenterSide(ice, near, far);
            Assert.That(CuttingStroke.Area(shaved), Is.LessThan(CuttingStroke.Area(ice)));
        }

        static List<Vector2> IceBlock() => new List<Vector2>
        {
            new Vector2(-.14f, -.14f), new Vector2(.14f, -.14f),
            new Vector2(.14f, .14f), new Vector2(-.14f, .14f)
        };
    }
}
