using System.Reflection;
using NUnit.Framework;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR.Tests
{
    public sealed class HandMenuButtonTests
    {
        static readonly MethodInfo Sample = typeof(HandMenuButton).GetMethod(
            "SampleTap", BindingFlags.Static | BindingFlags.NonPublic);

        [Test]
        public void ContactNeedsClearanceBeforeFirstTapAndBetweenTaps()
        {
            bool armed = false;
            var touch = new Vector3(0f, 0f, -.007f);
            var lifted = new Vector3(0f, 0f, -.042f);

            Assert.That(Tap(touch, ref armed), Is.False, "A reacquired finger already on the badge must not toggle.");
            Assert.That(Tap(lifted, ref armed), Is.False);
            Assert.That(Tap(touch, ref armed), Is.True);
            Assert.That(Tap(touch, ref armed), Is.False);
            Assert.That(Tap(new Vector3(0f, 0f, -.021f), ref armed), Is.False);
            Assert.That(Tap(touch, ref armed), Is.False);
            Assert.That(Tap(lifted, ref armed), Is.False);
            Assert.That(Tap(touch, ref armed), Is.True);
        }

        [Test]
        public void OutsideOrBehindTheBadgeDoesNotToggle()
        {
            bool armed = false;
            Assert.That(Tap(new Vector3(0f, 0f, -.041f), ref armed), Is.False);
            Assert.That(Tap(new Vector3(.042f, 0f, -.005f), ref armed), Is.False);
            Assert.That(Tap(new Vector3(0f, .025f, -.005f), ref armed), Is.False);
            Assert.That(Tap(new Vector3(0f, 0f, .019f), ref armed), Is.False);
            Assert.That(Tap(new Vector3(0f, 0f, 0f), ref armed), Is.False);
        }

        static bool Tap(Vector3 tip, ref bool armed)
        {
            object[] arguments = { tip, armed };
            bool tapped = (bool)Sample.Invoke(null, arguments);
            armed = (bool)arguments[1];
            return tapped;
        }
    }
}
