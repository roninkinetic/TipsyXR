using TipsyXR.Gameplay;
using TipsyXR.Interaction;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const float BottleShelfTop = 1.20f;
        const float BottleShelfDepth = .94f;
        // The Spirit spout sits right of the sprite's center; leave extra room to its left.
        static readonly float[] RightBottleShelfSlots = { .232f, .458f, .568f };
        readonly RestingSurfacePlacement restingSurfaces = new();
        Transform prepStation;
        readonly WorldButton[] prepTicketRows = new WorldButton[PatronSeatCount];

        void BuildPrepFurniture(Transform root)
        {
            // Both counters use +Z in their own space. The player starts between them.
            prepStation = Child("Rear prep station", root);
            prepStation.localRotation = Quaternion.Euler(0, 180f, 0);

            AddRestingSurface(Shape("Prep worktop", PrimitiveType.Cube, prepStation, new Vector3(0, .84f, .79f),
                new Vector3(2.2f, .12f, .76f), wood));
            Shape("Prep counter edge", PrimitiveType.Cube, prepStation, new Vector3(0, .895f, .415f),
                new Vector3(2.2f, .022f, .022f), brass, false);
            Shape("Prep cabinet left", PrimitiveType.Cube, prepStation, new Vector3(-.78f, .41f, .886f),
                new Vector3(.61f, .82f, .55f), wood, false);
            Shape("Prep cabinet right", PrimitiveType.Cube, prepStation, new Vector3(.78f, .41f, .886f),
                new Vector3(.61f, .82f, .55f), wood, false);
            BuildBottleShelf("Left bottle shelf", -.47f);
            BuildBottleShelf("Right bottle shelf", .47f);
            BuildDrinkSink();
        }

        void BuildBottleShelf(string name, float center)
        {
            const float thickness = .041f;
            var shelf = Child(name, prepStation);
            shelf.localPosition = new Vector3(center, BottleShelfTop, BottleShelfDepth);
            AddRestingSurface(Shape("Bottle shelf board", PrimitiveType.Cube, shelf, new Vector3(0, -thickness * .5f, 0),
                new Vector3(.66f, thickness, .27f), wood));
            Shape("Shelf lip", PrimitiveType.Cube, shelf, new Vector3(0, -.019f, -.133f),
                new Vector3(.66f, .021f, .015f), brass, false);
            Shape("Shelf support", PrimitiveType.Cube, shelf, new Vector3(0, -.163f, .110f),
                new Vector3(.64f, .285f, .042f), wood, false);
        }

        static Vector3 ShelfBottlePosition(int index)
        {
            float x = index < 4 ? -.47f + (index - 1.5f) * .151f : RightBottleShelfSlots[index - 4];
            // Bottle colliders extend 14 cm below their origin.
            return new Vector3(x, BottleShelfTop + .144f, BottleShelfDepth);
        }

        void AddRestingSurface(GameObject surface) => restingSurfaces.AddSurface(surface.GetComponent<BoxCollider>());

        void BuildDraftBeerTap()
        {
            var station = Child("Draft beer station", prepStation);
            station.localPosition = new Vector3(-.73f, .90f, .71f);

            Shape("Draft tower foot", PrimitiveType.Cylinder, station, new Vector3(-.02f, .012f, .046f),
                new Vector3(.137f, .012f, .137f), dark, false);
            Shape("Draft tower", PrimitiveType.Cylinder, station, new Vector3(-.02f, .133f, .046f),
                new Vector3(.092f, .124f, .092f), brass, false);
            Shape("Draft tower crown", PrimitiveType.Cylinder, station, new Vector3(-.02f, .255f, .046f),
                new Vector3(.106f, .014f, .106f), dark, false);
            Shape("Draft manifold", PrimitiveType.Cube, station, new Vector3(.010f, .259f, .044f),
                new Vector3(.144f, .047f, .070f), brass, false);

            var nozzle = Child("Draft nozzle", station);
            nozzle.localPosition = new Vector3(.055f, .242f, -.153f);
            var spout = Shape("Draft spout arm", PrimitiveType.Cylinder, station, new Vector3(nozzle.localPosition.x, .268f, -.054f),
                new Vector3(.026f, .103f, .026f), brass, false);
            spout.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Shape("Draft spout outlet", PrimitiveType.Cylinder, nozzle, new Vector3(0f, .013f, 0f),
                new Vector3(.029f, .013f, .029f), brass, false);
            Shape("Draft spout opening", PrimitiveType.Cylinder, nozzle, new Vector3(0f, .001f, 0f),
                new Vector3(.016f, .001f, .016f), dark, false);

            var drain = Child("Draft tray drain", station);
            drain.localPosition = new Vector3(nozzle.localPosition.x, .022f, nozzle.localPosition.z);
            Shape("Draft drip tray rim", PrimitiveType.Cube, drain, new Vector3(0f, -.012f, 0f),
                new Vector3(.232f, .020f, .220f), brass, false);
            AddRestingSurface(Shape("Draft drip tray liner", PrimitiveType.Cube, drain, new Vector3(0f, -.004f, 0f),
                new Vector3(.210f, .007f, .198f), dark, false));
            for (int slot = -3; slot <= 3; slot++)
                Shape("Draft tray grate", PrimitiveType.Cube, drain, new Vector3(0f, 0f, slot * .024f),
                    new Vector3(.194f, .002f, .005f), brass, false);

            var leverSupport = Shape("Draft lever support", PrimitiveType.Cylinder, station, new Vector3(-.062f, .270f, -.056f),
                new Vector3(.034f, .101f, .034f), dark, false);
            leverSupport.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var lever = Child("Draft pull handle", station);
            lever.localPosition = new Vector3(-.062f, .273f, -.144f);
            Shape("Draft lever hinge", PrimitiveType.Cube, lever, Vector3.zero,
                new Vector3(.045f, .031f, .029f), brass, false);
            Shape("Draft lever stem", PrimitiveType.Cylinder, lever, new Vector3(0f, .033f, 0f),
                new Vector3(.019f, .035f, .019f), brass, false);
            Shape("Draft lever grip", PrimitiveType.Cube, lever, new Vector3(0f, .084f, 0f),
                new Vector3(.042f, .071f, .034f), cream, false);
            Shape("Draft lever cap", PrimitiveType.Cube, lever, new Vector3(0f, .119f, 0f),
                new Vector3(.048f, .010f, .039f), brass, false);
            var collider = lever.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, .081f, 0f);
            collider.size = new Vector3(.058f, .086f, .048f);
            var handle = lever.gameObject.AddComponent<Grabbable>();
            handle.Body.interpolation = RigidbodyInterpolation.Interpolate;
            stationProps.Add(handle);

            var badge = Child("Draft beer badge", station);
            badge.localPosition = new Vector3(-.110f, .166f, -.016f);
            Card(badge, "Draft badge paper", new Vector2(.126f, .128f), cream, .005f);
            PixelArt(badge, "Original beer art", Art + "Bottles/beer", new Vector3(0f, .013f, -.011f), .065f, .074f);
            Text("Draft badge title", badge, new Vector3(0f, -.040f, -.015f), "DRAFT BEER", .018f, Ink);

            var cue = Child("Draft tap instructions", station);
            cue.localPosition = drain.localPosition + new Vector3(0f, .023f, -.117f);
            cue.localRotation = Quaternion.Euler(35f, 0f, 0f);
            Card(cue, "Draft instruction paper", new Vector2(.235f, .054f), wheat, .005f);
            Text("Draft tap instruction", cue, new Vector3(0f, 0f, -.015f), "HOLD GLASS / PULL TAP", .019f, Ink);

            var tap = lever.gameObject.AddComponent<DraftBeerTap>();
            tap.Configure(handle, nozzle, drain);
            var pour = lever.GetComponent<PourBottle>();
            pour.PouredInto += SelectGlass;
            shelfBottles.Add(pour);
            audio.WatchBottle(pour);
        }

        void BuildDrinkSink()
        {
            var sink = Child("Drink disposal sink", prepStation);
            sink.localPosition = new Vector3(.65f, .945f, .675f);
            drinkSink = sink.gameObject.AddComponent<DrinkSink>();
            drinkSink.Drained += OnGlassDrained;

            AddRestingSurface(Shape("Basin floor", PrimitiveType.Cube, sink, new Vector3(0, -.039f, 0),
                new Vector3(.328f, .012f, .230f), dark, false));
            for (int side = -1; side <= 1; side += 2)
            {
                Shape("Sink side rim", PrimitiveType.Cube, sink, new Vector3(side * .178f, -.018f, 0),
                    new Vector3(.028f, .045f, .284f), cream, false);
                Shape("Sink edge rim", PrimitiveType.Cube, sink, new Vector3(0, -.018f, side * .128f),
                    new Vector3(.328f, .045f, .026f), cream, false);
            }
            Shape("Drain ring", PrimitiveType.Cylinder, sink, new Vector3(0, -.031f, .025f),
                new Vector3(.066f, .005f, .066f), brass, false);
            Shape("Drain opening", PrimitiveType.Cylinder, sink, new Vector3(0, -.025f, .025f),
                new Vector3(.040f, .002f, .040f), dark, false);
            Shape("Faucet stem", PrimitiveType.Cylinder, sink, new Vector3(.121f, .062f, .123f),
                new Vector3(.026f, .066f, .026f), brass, false);
            var spout = Shape("Faucet arm", PrimitiveType.Cylinder, sink, new Vector3(.121f, .124f, .072f),
                new Vector3(.023f, .054f, .023f), brass, false);
            spout.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Shape("Faucet outlet", PrimitiveType.Cylinder, sink, new Vector3(.121f, .111f, .02f),
                new Vector3(.023f, .018f, .023f), brass, false);

            var cue = Child("Sink instructions", prepStation);
            cue.localPosition = new Vector3(.635f, 1.116f, .780f);
            cue.localRotation = Quaternion.Euler(15f, -8f, 0f);
            Card(cue, "Sink instruction paper", new Vector2(.270f, .064f), wheat, .005f);
            Text("Empty glass instruction", cue, new Vector3(0, 0, -.015f), "SINK  /  TIP OR DROP", .026f, Ink);
        }

        void BuildPrepTicket()
        {
            var ticket = Child("Prep copy of order ticket", prepStation);
            ticket.localPosition = new Vector3(-.52f, 1.73f, .795f);
            ticket.localRotation = Quaternion.Euler(0, 12f, 0);
            Card(ticket, "Prep ticket paper", new Vector2(.75f, .48f), cream);
            Text("Prep ticket title", ticket, new Vector3(0f, .184f, -.017f), "PREP TICKETS", .047f, Ink);
            Shape("Prep ticket rule", PrimitiveType.Cube, ticket, new Vector3(0, .147f, -.013f),
                new Vector3(.66f, .002f, .001f), paperEdge, false);
            Shape("Prep ticket columns", PrimitiveType.Cube, ticket, new Vector3(-.014f, -.026f, -.013f),
                new Vector3(.002f, .303f, .001f), paperEdge, false);
            Text("Open orders label", ticket, new Vector3(-.187f, .109f, -.017f), "OPEN ORDERS", .031f, Ink);
            prepPatronName = Text("Prep ticket patron", ticket, new Vector3(.167f, .109f, -.019f), "", .031f, Ink);
            Orders.PreparationDisplay = Text("Prep order", ticket, new Vector3(.016f, .082f, -.019f),
                "", .025f, Ink, TextAnchor.UpperLeft);

            for (int i = 0; i < prepTicketRows.Length; i++)
            {
                int seat = i;
                var row = Button(ticket, $"Prep seat {i + 1}", new Vector3(-.190f, .058f - .064f * i, -.02f),
                    () => SelectPatronTicket(seat), .301f, .056f);
                row.label.characterSize *= .56f;
                prepTicketRows[i] = row;
            }
            AddMenuInputHint(ticket, -.210f, .026f);
        }

        void RefreshPrepTicketList()
        {
            bool tutorial = Orders.IsGinTutorial;
            for (int i = 0; i < prepTicketRows.Length; i++)
            {
                var row = prepTicketRows[i];
                var order = seatedOrders[i];
                bool shark = tutorial && i == SharkSeat;
                bool open = !tutorial && HasOpenTicket(i);
                string patron = shark ? PatronCatalog.Get(PatronCatalog.SharkId).DisplayName : open ? order.Patron.DisplayName : null;
                string request = shark ? Orders.CurrentRecipe.DisplayName : open ? order.Ticket.Recipe.DisplayName : null;
                string label = patron == null ? $"{i + 1}  OPEN SEAT" : $"{SeatCaption(i, patron)}\n{request}";
                if (row.label.text != label) row.SetLabel(label);
                row.interactable = open;
                var face = row.transform.Find("Button paper edge").GetComponent<Renderer>();
                var material = shark || (open && i == focusedPatronSeat) ? brass : paperEdge;
                if (face && face.sharedMaterial != material) face.sharedMaterial = material;
            }
        }

        void BuildPrepControls()
        {
            var tools = Child("Prep controls", prepStation);
            tools.localPosition = new Vector3(.54f, 1.69f, .89f);
            tools.localRotation = Quaternion.Euler(0, -16f, 0);
            Card(tools, "Prep controls paper", new Vector2(.31f, .37f), cream);
            Text("Prep tools title", tools, new Vector3(0, .116f, -.016f), "PREP TOOLS", .036f, Ink);
            Button(tools, "FINISHES", new Vector3(0, .054f, -.02f), ToggleFinishes, .244f, .052f);
            Button(tools, "MINIGAMES", new Vector3(0, -.010f, -.02f), ToggleActivityMenu, .244f, .052f);
            Button(tools, "RESET DRINK", new Vector3(0, -.074f, -.02f), ResetDrink, .244f, .052f);
            Text("Return to service", tools, new Vector3(0, -.124f, -.016f), "TURN BACK TO SERVE", .024f, Ink);
            AddMenuInputHint(tools, -.161f, .027f);
            finishDrawer = BuildGarnishCard(prepStation);
        }
    }
}
