using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        static readonly Vector3 ShakerHome = new(.365f, 1.024f, .730f);
        static readonly Vector3 KnifeHome = new(-.365f, .955f, .486f);
        static readonly Vector3 IceShaverHome = new(-.356f, .955f, .854f);
        static readonly Vector3 FishingRodHome = new(-.985f, 1.116f, .540f);
        GameObject shakerRouteCard;

        void BuildActivityEquipment(Transform root)
        {
            var fixtures = Child("Prep equipment holders", root);
            Shape("Shaker coaster", PrimitiveType.Cube, fixtures, new Vector3(ShakerHome.x, .900f, ShakerHome.z),
                new Vector3(.125f, .003f, .125f), dark, false);
            var shakerLabel = Child("Shaker coaster label", fixtures);
            shakerLabel.localPosition = new Vector3(ShakerHome.x, .913f, .640f);
            shakerLabel.localRotation = Quaternion.Euler(58f, 0f, 0f);
            Card(shakerLabel, "Shaker label paper", new Vector2(.124f, .038f), wheat, .003f);
            Text("Shaker label", shakerLabel, new Vector3(0f, 0f, -.011f), "SHAKER", .023f, Ink);

            var shakerGuide = Child("Shaker pour routes", fixtures);
            shakerGuide.localPosition = new Vector3(.119f, 1.777f, .920f);
            shakerRouteCard = shakerGuide.gameObject;
            Card(shakerGuide, "Shaker route paper", new Vector2(.478f, .171f), cream, .006f);
            Text("Shaker route title", shakerGuide, new Vector3(0f, .052f, -.018f), "SHAKEN DRINKS", .030f, Ink);
            Text("Shaker route steps", shakerGuide, new Vector3(0f, -.019f, -.018f),
                "Pour bottles straight into the shaker,\nor pour a mixed glass into it.\nShake in green, then pour into a glass.", .025f, Ink);

            Shape("Knife handle rest", PrimitiveType.Cube, fixtures, KnifeHome + new Vector3(-.082f, -.018f, 0f),
                new Vector3(.104f, .011f, .047f), dark, false);
            Shape("Ice shaver handle rest", PrimitiveType.Cube, fixtures, IceShaverHome + new Vector3(-.066f, -.017f, 0f),
                new Vector3(.098f, .015f, .048f), dark, false);
            var iceLabel = Child("Ice shaver label", fixtures);
            iceLabel.localPosition = new Vector3(-.377f, .951f, .895f);
            iceLabel.localRotation = Quaternion.Euler(37f, 0f, 0f);
            Card(iceLabel, "Ice shaver label paper", new Vector2(.168f, .044f), wheat, .003f);
            Text("Ice shaver label text", iceLabel, new Vector3(0f, 0f, -.012f), "ICE SHAVER", .022f, Ink);

            Shape("Fishing rod holder", PrimitiveType.Cube, fixtures, new Vector3(FishingRodHome.x, .911f, FishingRodHome.z),
                new Vector3(.128f, .023f, .100f), dark, false);
            var rodLabel = Child("Fishing rod holder label", fixtures);
            rodLabel.localPosition = new Vector3(FishingRodHome.x, .911f, .448f);
            rodLabel.localRotation = Quaternion.Euler(55f, 0f, 0f);
            Card(rodLabel, "Fishing rod label paper", new Vector2(.159f, .037f), wheat, .003f);
            Text("Fishing rod label", rodLabel, new Vector3(0f, 0f, -.012f), "FISHING ROD", .020f, Ink);

            var cuttingControls = Child("Cutting board shortcuts", fixtures);
            cuttingControls.localPosition = new Vector3(-.290f, .931f, .410f);
            cuttingControls.localRotation = Quaternion.Euler(42f, 0f, 0f);
            Card(cuttingControls, "Cutting board control paper", new Vector2(.340f, .091f), cream, .005f);
            var half = Button(cuttingControls, "CUT HALF", new Vector3(-.079f, .013f, -.015f),
                () => OpenActivityAtStation(Activity.LemonHalf), .145f, .042f);
            var slice = Button(cuttingControls, "CUT SLICE", new Vector3(.079f, .013f, -.015f),
                () => OpenActivityAtStation(Activity.LemonSlice), .145f, .042f);
            half.label.characterSize *= .88f;
            slice.label.characterSize *= .88f;
            AddMenuInputHint(cuttingControls, -.026f, .018f);

            var bloodControls = Child("Blood collection shortcut", fixtures);
            bloodControls.localPosition = new Vector3(.766f, 1.215f, .785f);
            bloodControls.localRotation = Quaternion.Euler(10f, 0f, 0f);
            Shape("Blood collection shelf bracket", PrimitiveType.Cube, bloodControls, new Vector3(0f, -.017f, .025f),
                new Vector3(.070f, .039f, .053f), dark, false);
            Card(bloodControls, "Blood collection control paper", new Vector2(.250f, .091f), cream, .005f);
            var collect = Button(bloodControls, "COLLECT BLOOD", new Vector3(0f, .013f, -.015f),
                () => OpenActivityAtStation(Activity.Blood), .225f, .045f);
            collect.label.characterSize *= .87f;
            collect.label.transform.localPosition += Vector3.right * .012f;
            PixelArt(collect.transform, "Original blood drop", Art + "Minigames/blood",
                new Vector3(-.089f, 0f, -.013f), .026f, .029f);
            AddMenuInputHint(bloodControls, -.026f, .018f);
        }
    }
}
