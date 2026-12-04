using System.Collections.Generic;
using NUnit.Framework;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class InteractionAndOrderTests
    {
        readonly List<GameObject> created = new List<GameObject>();

        GameObject Create(string name)
        {
            var item = new GameObject(name);
            created.Add(item);
            return item;
        }

        DrinkVessel CreateVessel(string name = "Cup")
        {
            var item = Create(name);
            var vessel = item.AddComponent<DrinkVessel>();
            // Explicit initialization supports EditMode without invoking scene lifecycle messages.
            vessel.Initialize(250f, "shot");
            vessel.Grab.CaptureHome();
            return vessel;
        }

        OrderManager CreateOrders()
        {
            var orders = Create("Orders").AddComponent<OrderManager>();
            orders.StartGinTutorial();
            return orders;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = created.Count - 1; i >= 0; i--)
                if (created[i]) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void HandsHaveIndependentOwnershipAndCannotStealHeldObjects()
        {
            var left = Create("Left hand").AddComponent<XRHand>();
            var right = Create("Right hand").AddComponent<XRHand>();
            var cup = CreateVessel("Cup");
            var bottle = CreateVessel("Bottle proxy");

            Assert.That(left.TryGrab(cup.Grab), Is.True);
            Assert.That(right.TryGrab(cup.Grab), Is.False);
            Assert.That(cup.Grab.Owner, Is.SameAs(left));
            Assert.That(right.HeldObject, Is.Null);
            Assert.That(right.TryGrab(bottle.Grab), Is.True);
            Assert.That(left.HeldObject, Is.SameAs(cup.Grab));
            Assert.That(right.HeldObject, Is.SameAs(bottle.Grab));

            left.ReleaseHeld(false);
            right.ReleaseHeld(false);
            Assert.That(cup.Grab.IsHeld, Is.False);
            Assert.That(left.HeldObject, Is.Null);
            Assert.That(right.TryGrab(cup.Grab), Is.True);
            Assert.That(cup.Grab.Owner, Is.SameAs(right));
        }

        [Test]
        public void SuccessfulSubmissionPaysOnceClearsAndReturnsCupHome()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            cup.Mix.AddLiquid("gin", 225f);
            cup.transform.position = new Vector3(2f, 1f, 0f);
            int notifications = 0;
            orders.OrderServed += _ => notifications++;

            Assert.That(orders.Submit(cup), Is.True);
            Assert.That(orders.LastResult.Score, Is.EqualTo(1f).Within(.0001f));
            Assert.That(orders.ServedCount, Is.EqualTo(1));
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(cup.Mix.TotalMl, Is.Zero);
            Assert.That(cup.Grab.Body.position, Is.EqualTo(Vector3.zero));
            Assert.That(notifications, Is.EqualTo(1));
            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.Cash, Is.EqualTo(15));
            Assert.That(orders.ServedCount, Is.EqualTo(1));
            Assert.That(notifications, Is.EqualTo(1));
        }

        [Test]
        public void UnsuccessfulSubmissionKeepsDrinkForCorrectionAndDoesNotPay()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            cup.Mix.AddLiquid("rum", 225f);

            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.LastResult.IsSatisfactory, Is.False);
            Assert.That(orders.Cash, Is.Zero);
            Assert.That(orders.ServedCount, Is.Zero);
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(225f));
            Assert.That(cup.Mix.Ingredients.ContainsKey("rum"), Is.True);
        }

        [Test]
        public void HeldCupCannotBeSubmittedUntilReleased()
        {
            var orders = CreateOrders();
            var cup = CreateVessel();
            var hand = Create("Hand").AddComponent<XRHand>();
            cup.Mix.AddLiquid("gin", 225f);
            hand.TryGrab(cup.Grab);

            Assert.That(orders.Submit(cup), Is.False);
            Assert.That(orders.LastResult, Is.Null);
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(225f));
            Assert.That(orders.Cash, Is.Zero);
            hand.ReleaseHeld(false);
            Assert.That(orders.Submit(cup), Is.True);
        }

        [Test]
        public void ResetHomeFollowsMovedRotatedBarAndPreservesCupContents()
        {
            var bar = Create("Movable bar").transform;
            bar.SetPositionAndRotation(new Vector3(1f, .5f, 3f), Quaternion.Euler(0f, 25f, 0f));
            var cup = CreateVessel();
            cup.transform.SetParent(bar, false);
            var localHome = new Vector3(.3f, .8f, -.4f);
            var localRotation = Quaternion.Euler(5f, 20f, 10f);
            cup.transform.localPosition = localHome;
            cup.transform.localRotation = localRotation;
            cup.Grab.CaptureHome();
            cup.Mix.AddLiquid("gin", 20f);

            bar.SetPositionAndRotation(new Vector3(-2f, .2f, 4f), Quaternion.Euler(0f, 117f, 0f));
            cup.Grab.Body.position = new Vector3(4f, 1.5f, -2f);
            cup.Grab.Body.rotation = Quaternion.Euler(30f, 0f, 90f);
            cup.Grab.ResetHome();

            Assert.That(Vector3.Distance(cup.Grab.Body.position, bar.TransformPoint(localHome)), Is.LessThan(.0001f));
            Assert.That(Quaternion.Angle(cup.Grab.Body.rotation, bar.rotation * localRotation), Is.LessThan(.01f));
            Assert.That(cup.transform.parent, Is.SameAs(bar));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(20f));
            Assert.That(cup.Mix.Ingredients["gin"], Is.EqualTo(20f));
        }

        [Test]
        public void PourReceiverRequiresUprightCupAndSpoutAboveMouthWithinRim()
        {
            var cup = CreateVessel();
            var mouth = Create("Cup mouth").transform;
            mouth.SetParent(cup.transform, false);
            mouth.localPosition = Vector3.up * .15f;
            cup.Mouth = mouth;
            Vector3 rim = mouth.position;

            Assert.That(cup.ReceivePour("gin", 10f, rim + Vector3.up * .3f, rim), Is.EqualTo(10f));
            Assert.That(cup.ReceivePour("gin", 10f, rim - Vector3.up * .1f, rim), Is.Zero,
                "A spout below the mouth cannot pour into the cup.");
            Assert.That(cup.ReceivePour("gin", 10f, rim + Vector3.up * .3f,
                rim + Vector3.right * (cup.MouthRadius + .02f)), Is.Zero, "A stream outside the rim misses.");
            cup.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            Assert.That(cup.ReceivePour("gin", 10f, mouth.position + Vector3.up * .3f, mouth.position), Is.Zero,
                "A sideways cup cannot retain incoming liquid.");
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(10f));
        }

        [Test]
        public void PourReceiverRetainsOnlyCapacityAndRejectsNonFiniteAmounts()
        {
            var cup = CreateVessel();
            Vector3 rim = cup.transform.position + Vector3.up * .15f;
            Vector3 spout = rim + Vector3.up * .3f;
            Assert.That(cup.ReceivePour("gin", 240f, spout, rim), Is.EqualTo(240f));
            Assert.That(cup.ReceivePour("gin", 30f, spout, rim), Is.EqualTo(10f));
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(250f));
            Assert.That(cup.Mix.OverflowMl, Is.EqualTo(20f));
            Assert.That(cup.ReceivePour("gin", float.NaN, spout, rim), Is.Zero);
            Assert.That(cup.ReceivePour("gin", float.PositiveInfinity, spout, rim), Is.Zero);
            Assert.That(cup.Mix.TotalMl, Is.EqualTo(250f));
            Assert.That(cup.Mix.OverflowMl, Is.EqualTo(20f));
        }
    }
}
