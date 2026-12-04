using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const int SharkSeat = 1;
        readonly (ServeZone Zone, Renderer Border, Renderer Paper, TextMesh Label, SpriteRenderer Arrow)[] servingPads =
            new (ServeZone, Renderer, Renderer, TextMesh, SpriteRenderer)[PatronSeatCount];
        Transform servingAudioPoint;
        ServeZone activeServingZone;
        bool showingReleaseCue;

        void BuildServingPads(Transform root)
        {
            servingAudioPoint = Child("Serving payout audio", root);
            audio.WatchOrders(Orders, servingAudioPoint);
            var pads = Child("Serving pads", root);
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var pad = Child($"Serving pad {i + 1}", pads);
                pad.localPosition = new Vector3(PatronSeatX(i), .90f, .65f);
                var border = Shape("Pad border", PrimitiveType.Cube, pad, new Vector3(0f, .006f, 0f),
                    new Vector3(.29f, .012f, .26f), paperEdge);
                AddRestingSurface(border);
                var paper = Shape("Pad paper", PrimitiveType.Cube, pad, new Vector3(0f, .012f, 0f),
                    new Vector3(.272f, .002f, .242f), wheat, false);

                var markings = Child("Pad markings", pad);
                markings.SetLocalPositionAndRotation(new Vector3(0f, .014f, 0f), Quaternion.Euler(90f, 0f, 0f));
                var label = Text("Patron and serving status", markings, new Vector3(0f, -.065f, -.002f), "OPEN SEAT", .035f, Ink);
                var arrow = PixelArt(markings, "Serve arrow", Art + "UI/Green_Arrow",
                    new Vector3(0f, .027f, -.002f), .046f, .055f);
                if (arrow) arrow.gameObject.SetActive(false);

                var trigger = Shape("Serve zone", PrimitiveType.Cube, pad, new Vector3(0f, .045f, 0f),
                    new Vector3(.27f, .075f, .24f), wheat);
                trigger.GetComponent<Renderer>().enabled = false;
                var zone = trigger.AddComponent<ServeZone>();
                zone.Orders = Orders;
                trigger.SetActive(false);
                servingPads[i] = (zone, border.GetComponent<Renderer>(), paper.GetComponent<Renderer>(), label, arrow);
            }

            Orders.OrderChanged += () => { if (activeServingZone) activeServingZone.ClearPendingDrops(); };
            Orders.OrderServed += _ => RefreshServingPads();
        }

        void RefreshServingPads(bool releaseReady = false)
        {
            showingReleaseCue = releaseReady;
            bool tutorial = Orders.IsGinTutorial;
            int activeSeat = tutorial ? SharkSeat : activePatronSeat;
            bool served = Orders.CurrentOrderComplete;
            activeServingZone = null;
            for (int i = 0; i < servingPads.Length; i++)
            {
                var pad = servingPads[i];
                var patron = tutorial ? (i == SharkSeat ? PatronCatalog.Get(PatronCatalog.SharkId) : null) : seatedPatrons[i];
                bool current = i == activeSeat && patron != null;
                bool accepting = current && !served && Orders.CurrentRecipe != null;
                if (pad.Zone.gameObject.activeSelf != accepting) pad.Zone.gameObject.SetActive(accepting);
                if (pad.Arrow && pad.Arrow.gameObject.activeSelf != accepting) pad.Arrow.gameObject.SetActive(accepting);
                if (accepting) activeServingZone = pad.Zone;
                if (current) servingAudioPoint.position = pad.Zone.transform.position;

                var border = accepting ? brass : paperEdge;
                if (pad.Border.sharedMaterial != border) pad.Border.sharedMaterial = border;
                var paper = accepting ? cream : wheat;
                if (pad.Paper.sharedMaterial != paper) pad.Paper.sharedMaterial = paper;
                string status = current ? (served ? "SERVED" : releaseReady ? "RELEASE" : "SERVE") : "WAITING";
                string caption = patron == null ? "OPEN SEAT" : patron.DisplayName + "\n" + status;
                if (pad.Label.text != caption) pad.Label.text = caption;
                var ink = accepting ? ReadyInk : Ink;
                if (pad.Label.color != ink) pad.Label.color = ink;
            }
        }

        bool HandCanServe(XRHand hand) => activeServingZone && hand.HeldObject &&
            hand.HeldObject.TryGetComponent<DrinkVessel>(out var vessel) && activeServingZone.CanServeAtPlacement(vessel);
    }
}
