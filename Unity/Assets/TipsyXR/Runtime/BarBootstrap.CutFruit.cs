using System.Collections.Generic;
using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        readonly CutGarnishPickup[] cutFruit = new CutGarnishPickup[3];
        Transform cutFruitTray;

        void BuildCutFruitTray(Transform prep)
        {
            cutFruitTray = Child("Cut fruit tray", prep);
            cutFruitTray.localPosition = new Vector3(-.175f, .932f, .503f);
            Shape("Fruit tray base", PrimitiveType.Cube, cutFruitTray, Vector3.zero,
                new Vector3(.214f, .014f, .074f), dark, false);
            var label = Child("Cut fruit label", cutFruitTray);
            label.localPosition = new Vector3(0f, .001f, -.047f);
            label.localRotation = Quaternion.Euler(47f, 0, 0);
            Card(label, "Cut fruit paper", new Vector2(.130f, .028f), wheat, .003f);
            Text("Cut fruit title", label, new Vector3(0, 0, -.010f), "CUT FRUIT", .018f, Ink);
        }

        int FreeFruitSlot()
        {
            for (int slot = 0; slot < cutFruit.Length; slot++)
                if (!cutFruit[slot]) return slot;
            return -1;
        }

        bool PutCutFruitOnTray(string garnish)
        {
            if (garnish != "lemon_half" && garnish != "lemon_sliced") return false;
            int slot = FreeFruitSlot();
            if (slot < 0) return false;
            var position = new Vector3((slot - 1) * .068f, .031f, 0f);
            cutFruit[slot] = CutGarnishPickup.Spawn(cutFruitTray, position, HeadCamera, garnish, glasses,
                FinishMessage, vessel =>
                {
                    cutFruit[slot] = null;
                    SelectGlass(vessel);
                    SaveCheckpoint();
                }, canPlace: vessel => garnish != OrderManager.TutorialSlice || !Orders.IsGinTutorial || CanGarnishTutorialGlass(vessel),
                blockedMessage: "Place the slice on a glass filled with the shaken drink.");
            return cutFruit[slot];
        }

        bool CanGarnishTutorialGlass(DrinkVessel vessel) => vessel && !vessel.IsShaker && vessel.IsLiquidAvailable &&
            PatronTutorial.HasReturnedShake(vessel.Mix) && PatronTutorial.AtTutorialFill(vessel.Mix, Orders.CurrentRecipe);

        string[] CaptureCutFruit()
        {
            var garnishes = new List<string>();
            foreach (var piece in cutFruit)
                if (piece) garnishes.Add(piece.GarnishId);
            return garnishes.Count > 0 ? garnishes.ToArray() : null;
        }

        void RestoreCutFruit() => RestoreCutFruit(resumedShift?.CutFruit);

        void RestoreCutFruit(string[] garnishes)
        {
            if (garnishes == null) return;
            for (int i = 0; i < garnishes.Length && i < cutFruit.Length; i++) PutCutFruitOnTray(garnishes[i]);
        }

        void ClearCutFruit()
        {
            for (int i = 0; i < cutFruit.Length; i++)
            {
                if (cutFruit[i]) Destroy(cutFruit[i].gameObject);
                cutFruit[i] = null;
            }
        }

        void ReturnCutFruitToTray()
        {
            foreach (var piece in cutFruit)
                if (piece) piece.GetComponent<Grabbable>().ResetHome();
        }
    }
}
