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

        void BuildServingPads(Transform root)
        {
            servingAudioPoint = Child("Serving payout audio", root);
            var pads = Child("Serving pads", root);
            for (int i = 0; i < PatronSeatCount; i++)
            {
                int seat = i;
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
                zone.RouteToSeat(() => CanServeAtSeat(seat), glass => ServePatronAtPad(seat, glass), () => !Orders.IsGinTutorial);
                trigger.SetActive(false);
                servingPads[i] = (zone, border.GetComponent<Renderer>(), paper.GetComponent<Renderer>(), label, arrow);
            }

            Orders.OrderChanged += () =>
            {
                foreach (var pad in servingPads) pad.Zone.ClearPendingDrops();
            };
        }

        void RefreshServingPads(bool showReleaseCue = false)
        {
            bool tutorial = Orders.IsGinTutorial;
            for (int i = 0; i < servingPads.Length; i++)
            {
                var pad = servingPads[i];
                var order = seatedOrders[i];
                var patron = tutorial ? (i == SharkSeat ? PatronCatalog.Get(PatronCatalog.SharkId) : null) : order?.Patron;
                bool accepting = CanServeAtSeat(i);
                if (pad.Zone.gameObject.activeSelf != accepting) pad.Zone.gameObject.SetActive(accepting);
                if (pad.Arrow && pad.Arrow.gameObject.activeSelf != accepting) pad.Arrow.gameObject.SetActive(accepting);
                bool ready = accepting && showReleaseCue &&
                    (HandCanServe(LeftHand, pad.Zone) || HandCanServe(RightHand, pad.Zone));

                var border = accepting ? brass : paperEdge;
                if (pad.Border.sharedMaterial != border) pad.Border.sharedMaterial = border;
                var paper = accepting ? cream : wheat;
                if (pad.Paper.sharedMaterial != paper) pad.Paper.sharedMaterial = paper;
                string status = accepting ? (ready ? "RELEASE" : "SERVE") : "SERVED";
                string caption = SeatCaption(i, patron == null ? "OPEN SEAT" : patron.DisplayName + "\n" + status);
                if (pad.Label.text != caption) pad.Label.text = caption;
                var ink = accepting ? ReadyInk : Ink;
                if (pad.Label.color != ink) pad.Label.color = ink;
            }
        }

        static bool HandCanServe(XRHand hand, ServeZone zone) => hand.HeldObject &&
            hand.HeldObject.TryGetComponent<DrinkVessel>(out var vessel) && vessel.Mix.TotalMl > .1f && zone.CanServeAtPlacement(vessel);
    }
}
