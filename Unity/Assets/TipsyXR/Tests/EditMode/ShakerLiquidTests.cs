using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using TipsyXR.Gameplay;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TipsyXR.Tests
{
    public sealed class ShakerLiquidTests
    {
        const BindingFlags InternalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void AimedBottleIngredientsFillTheShakerAndRawTopUpRequiresAnotherShake()
        {
            var shaker = Vessel(isShaker: true);
            var bottle = Item("Bottle").AddComponent<PourBottle>();
            var dispense = typeof(PourBottle).GetMethod("Dispense", InternalInstance);
            Vector3 entry = shaker.Mouth.position;

            bottle.IngredientId = "gin";
            dispense.Invoke(bottle, new object[] { shaker, 80f, entry + Vector3.up * .2f, entry, null });
            bottle.IngredientId = "rum";
            dispense.Invoke(bottle, new object[] { shaker, 60f, entry + Vector3.up * .2f, entry, null });
            Assert.That(bottle.PourTarget, Is.SameAs(shaker));
            Assert.That(shaker.Mix.Ingredients["gin"], Is.EqualTo(80f));
            Assert.That(shaker.Mix.Ingredients["rum"], Is.EqualTo(60f));
            Assert.That(bottle.RemainingMl, Is.EqualTo(860f));

            shaker.Mix.AddProcessing("shaken");
            bottle.IngredientId = "vodka";
            dispense.Invoke(bottle, new object[] { shaker, 15f, entry + Vector3.up * .2f, entry, null });
            Assert.That(shaker.Mix.TotalMl, Is.EqualTo(155f));
            Assert.That(shaker.Mix.ProcessingTags, Does.Not.Contain("shaken"));
        }

        [Test]
        public void TippingAGlassIntoTheShakerAndBackKeepsTheBatchAndFinishes()
        {
            var source = Vessel();
            var shaker = Vessel(isShaker: true);
            var servingGlass = Vessel();
            source.Mix.AddLiquid("gin", 160f);
            source.Mix.AddLiquid("rum", 100f);
            source.Mix.HasIce = true;
            source.Mix.Garnishes.Add("cherry");
            source.Mix.AddProcessing("spectral");

            Assert.That(Tip(source, shaker, 125f), Is.EqualTo(125f).Within(.001f));
            Assert.That(shaker.Mix.Ingredients["gin"], Is.EqualTo(80f).Within(.001f));
            Assert.That(shaker.Mix.Ingredients["rum"], Is.EqualTo(45f).Within(.001f));
            Assert.That(source.Mix.TotalMl, Is.EqualTo(125f).Within(.001f));
            Assert.That(source.Mix.HasIce, Is.True);
            Assert.That(shaker.Mix.HasIce, Is.False);

            Assert.That(Tip(source, shaker, 250f), Is.EqualTo(125f).Within(.001f));
            Assert.That(source.Mix.TotalMl, Is.Zero);
            Assert.That(source.Mix.Garnishes, Is.Empty);
            Assert.That(source.Mix.HasIce, Is.False);
            shaker.Mix.AddProcessing("shaken");

            Assert.That(Tip(shaker, servingGlass, 250f), Is.EqualTo(250f).Within(.001f));
            Assert.That(shaker.Mix.TotalMl, Is.Zero);
            Assert.That(servingGlass.Mix.Ingredients["gin"], Is.EqualTo(160f).Within(.001f));
            Assert.That(servingGlass.Mix.Ingredients["rum"], Is.EqualTo(90f).Within(.001f));
            Assert.That(servingGlass.Mix.ProcessingTags, Is.EquivalentTo(new[] { "shaken", "spectral" }));
            Assert.That(servingGlass.Mix.Garnishes, Is.EquivalentTo(new[] { "cherry" }));
            Assert.That(servingGlass.Mix.HasIce, Is.True);
            Assert.That(servingGlass.Mix.OverflowMl, Is.EqualTo(10f).Within(.001f));
            Assert.That(servingGlass.Mix.GlassType, Is.EqualTo("shot"));
        }

        [Test]
        public void AFullReceivingGlassLeavesRemainderInShakerAndRawMixIsNotAlreadyShaken()
        {
            var target = Vessel();
            var shaker = Vessel(isShaker: true);
            target.Mix.AddLiquid("vodka", 240f);
            shaker.Mix.AddLiquid("gin", 40f);
            shaker.Mix.AddLiquid("rum", 40f);
            shaker.Mix.AddProcessing("shaken");

            Assert.That(Tip(shaker, target, 80f), Is.EqualTo(10f).Within(.001f));
            Assert.That(target.Mix.TotalMl, Is.EqualTo(250f).Within(.001f));
            Assert.That(target.Mix.OverflowMl, Is.Zero);
            Assert.That(target.Mix.ProcessingTags, Does.Not.Contain("shaken"));
            Assert.That(shaker.Mix.TotalMl, Is.EqualTo(70f).Within(.001f));
            Assert.That(shaker.Mix.ProcessingTags, Does.Contain("shaken"));
        }

        [Test]
        public void AnOffCenterPourOrClosedShakerLeavesTheContentsUntouched()
        {
            var glass = Vessel();
            var shaker = Vessel(isShaker: true);
            glass.Mix.AddLiquid("gin", 82f);
            Vector3 miss = shaker.Mouth.position + Vector3.right * .13f;
            Assert.That(TipAt(glass, shaker, miss, 82f), Is.Zero);
            Assert.That(Tip(glass, Vessel(), 82f), Is.Zero);
            typeof(DrinkVessel).GetField("CanReceiveLiquid", InternalInstance).SetValue(shaker, (Func<bool>)(() => false));
            Assert.That(Tip(glass, shaker, 82f), Is.Zero);
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(82f));
            Assert.That(shaker.Mix.TotalMl, Is.Zero);
        }

        [Test]
        public void AFinishedLemonSliceStaysWithItsServingGlass()
        {
            var glass = Vessel();
            var shaker = Vessel(isShaker: true);
            glass.Mix.AddLiquid("gin", 112.5f);
            glass.Mix.AddLiquid("rum", 112.5f);
            glass.Mix.AddProcessing("shaken");
            glass.Mix.Garnishes.Add("lemon_sliced");

            Assert.That(Tip(glass, shaker, 225f), Is.Zero);
            Assert.That(glass.Mix.TotalMl, Is.EqualTo(225f));
            Assert.That(glass.Mix.Garnishes, Is.EqualTo(new[] { "lemon_sliced" }));
            Assert.That(shaker.Mix.TotalMl, Is.Zero);
            Assert.That(shaker.Mix.Garnishes, Is.Empty);
        }

        DrinkVessel Vessel(bool isShaker = false)
        {
            var holder = Item(isShaker ? "Shaker" : "Glass");
            var mouth = new GameObject("Mouth");
            mouth.transform.SetParent(holder.transform, false);
            mouth.transform.localPosition = Vector3.up * .125f;
            var vessel = holder.AddComponent<DrinkVessel>();
            vessel.Initialize(250f, isShaker ? "shaker" : "shot", mouth: mouth.transform, isShaker: isShaker);
            if (isShaker) vessel.MouthRadius = .052f;
            return vessel;
        }

        GameObject Item(string name)
        {
            var item = new GameObject(name);
            created.Add(item);
            return item;
        }

        static float Tip(DrinkVessel source, DrinkVessel target, float amount) =>
            TipAt(source, target, target.Mouth.position, amount);

        static float TipAt(DrinkVessel source, DrinkVessel target, Vector3 impact, float amount)
        {
            var transfer = typeof(DrinkVessel).GetMethod("TransferInto", InternalInstance);
            return (float)transfer.Invoke(source, new object[] { target, amount, impact + Vector3.up * .20f, impact, Vector3.zero });
        }
    }
}
