using System.Collections.Generic;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const int GlassesBeforeRecycling = 9;
        const float ShelfClearance = .15f;
        static readonly Vector3 GlassShelfSpot = new Vector3(0f, BottleShelfTop + .110f, BottleShelfDepth);
        static readonly Vector2[] WorktopGlassSpots =
        {
            // Center lanes between the cutting board and sink sit closest to the player.
            new Vector2(.025f, .53f), new Vector2(.230f, .53f),
            new Vector2(.025f, .73f), new Vector2(.230f, .73f),
            // Behind the basin and along the end of the worktop.
            new Vector2(.025f, .94f), new Vector2(.230f, .94f),
            new Vector2(.435f, .94f), new Vector2(.640f, .94f),
            new Vector2(.960f, .51f), new Vector2(.960f, .71f),
            new Vector2(.960f, .91f), new Vector2(.960f, 1.11f),
        };

        readonly List<DrinkVessel> glasses = new List<DrinkVessel>();
        readonly Dictionary<DrinkVessel, int> glassHomes = new Dictionary<DrinkVessel, int>();
        DrinkVessel spareGlass;

        void BuildGlassRack()
        {
            AddRestingSurface(Shape("Glass shelf board", PrimitiveType.Cube, prepStation,
                new Vector3(0f, BottleShelfTop - .021f, BottleShelfDepth), new Vector3(.26f, .042f, .27f), wood));
            Shape("Glass shelf lip", PrimitiveType.Cube, prepStation,
                new Vector3(0f, BottleShelfTop - .019f, BottleShelfDepth - .133f), new Vector3(.26f, .020f, .012f), brass, false);
            Text("Clean glasses sign", prepStation,
                new Vector3(0f, GlassShelfSpot.y + .196f, BottleShelfDepth - .115f), "GLASSES", .033f, Paper);
            spareGlass = CreateGlass(GlassShelfSpot);
            Glass = spareGlass;
        }

        DrinkVessel CreateGlass(Vector3 position)
        {
            var item = Child("Glass", prepStation);
            item.localPosition = position;
            var collider = item.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(.116f, .20f, .116f);
            var grab = item.gameObject.AddComponent<Grabbable>();
            grab.AllowRemoteGrab = true;
            grab.UseDrinkGrip = true;
            grab.Body.mass = .25f;
            grab.Body.interpolation = RigidbodyInterpolation.Interpolate;
            grab.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var mouth = Child("Mouth", item);
            mouth.localPosition = new Vector3(0f, .10f, 0f);
            var vessel = item.gameObject.AddComponent<DrinkVessel>();
            vessel.Initialize(250f, "shot", mouth: mouth);
            vessel.LiquidIsAvailable = () => !Orders || !Orders.IsPractice || vessel == Glass;
            vessel.MouthRadius = .056f;
            if (!PixelProp.AddShotGlass(item, HeadCamera, vessel, .182f, .20f, Vector3.zero))
                Debug.LogWarning("TipsyXR shot glass art is missing.");

            glasses.Add(vessel);
            stationProps.Add(grab);
            grab.CaptureHome();
            grab.ConfigureRestingSurfaces(restingSurfaces, collider);
            grab.Acquired += itemGrab => SelectGlass(vessel);
            grab.Acquired += UpdateStationContacts;
            grab.Released += UpdateStationContacts;
            grab.Dropped += OnGlassDropped;
            UpdateStationContacts(grab);
            audio.WatchGlass(grab);
            return vessel;
        }

        void SelectGlass(DrinkVessel vessel)
        {
            if (!vessel || vessel.IsShaker || vessel == Glass || (Orders && Orders.IsPractice)) return;
            Glass = vessel;
            if (patronTutorial) patronTutorial.UseGlass(vessel);
        }

        void RefillGlassShelf()
        {
            var shelf = prepStation.TransformPoint(GlassShelfSpot);
            foreach (var vessel in glasses)
            {
                var position = vessel.Grab.IsHeld ? vessel.Grab.GetTrackedPoint(Vector3.zero) : vessel.Grab.Body.position;
                if ((position - shelf).sqrMagnitude < ShelfClearance * ShelfClearance) return;
            }

            if (spareGlass && !glassHomes.ContainsKey(spareGlass)) AssignGlassHome(spareGlass);
            if (glasses.Count >= GlassesBeforeRecycling)
            {
                foreach (var vessel in glasses)
                {
                    if (vessel == Glass || vessel == activityGlass || vessel.Grab.IsHeld || HasContents(vessel)) continue;
                    glassHomes.Remove(vessel);
                    spareGlass = vessel;
                    spareGlass.Grab.SetHome(prepStation, GlassShelfSpot, Quaternion.identity);
                    spareGlass.Grab.ResetHome();
                    return;
                }
            }
            spareGlass = CreateGlass(GlassShelfSpot);
        }

        void AssignGlassHome(DrinkVessel vessel)
        {
            int slot = 0;
            while (glassHomes.ContainsValue(slot)) slot++;
            glassHomes.Add(vessel, slot);
            var spot = WorktopGlassSpots[slot % WorktopGlassSpots.Length];
            var home = new Vector3(spot.x, 1.015f + (slot / WorktopGlassSpots.Length) * .205f, spot.y);
            vessel.Grab.SetHome(prepStation, home, Quaternion.identity);
        }

        void OnGlassDrained(DrinkVessel vessel)
        {
            if (vessel == activityGlass) CancelActivity();
            FinishMessage(vessel.IsShaker ? "Shaker emptied in the sink." : "Drink emptied in the sink.");
            SaveCheckpoint();
        }

        static bool HasContents(DrinkVessel vessel) => vessel.Mix.TotalMl > .001f || vessel.Mix.HasIce ||
            vessel.Mix.Garnishes.Count > 0 || vessel.Mix.ProcessingTags.Count > 0;

        ShiftCheckpoint.DrinkState[] CaptureOtherGlasses()
        {
            var drinks = new List<ShiftCheckpoint.DrinkState>();
            foreach (var vessel in glasses)
                if (vessel != Glass && HasContents(vessel)) drinks.Add(ShiftCheckpoint.DrinkState.Capture(vessel.Mix));
            return drinks.Count > 0 ? drinks.ToArray() : null;
        }

        void RestoreGlasses(ShiftCheckpoint checkpoint)
        {
            // Keep a clean glass available even when upgrading a one-glass checkpoint.
            var active = RestoreGlass(checkpoint.Drink);
            if (active) SelectGlass(active);
            if (checkpoint.OtherGlasses == null) return;
            foreach (var drink in checkpoint.OtherGlasses) RestoreGlass(drink);
        }

        DrinkVessel RestoreGlass(ShiftCheckpoint.DrinkState state)
        {
            if (state == null) return null;
            var mix = new Domain.DrinkMix(250f) { GlassType = "shot" };
            state.Restore(mix);
            if (mix.TotalMl <= .001f && !mix.HasIce && mix.Garnishes.Count == 0 && mix.ProcessingTags.Count == 0) return null;
            var vessel = CreateGlass(Vector3.zero);
            state.Restore(vessel.Mix);
            AssignGlassHome(vessel);
            vessel.Grab.ResetHome();
            return vessel;
        }
    }
}
