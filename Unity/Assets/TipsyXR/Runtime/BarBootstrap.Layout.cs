using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const float BottleShelfTop = 1.20f;
        const float BottleShelfDepth = .94f;
        // The Spirit spout sits right of the sprite's center; leave extra room to its left.
        static readonly float[] RightBottleShelfSlots = { .232f, .458f, .568f, .748f };
        Transform prepStation;

        void BuildPrepFurniture(Transform root)
        {
            // Both counters use +Z in their own space. The player starts between them.
            prepStation = Child("Rear prep station", root);
            prepStation.localRotation = Quaternion.Euler(0, 180f, 0);

            Shape("Prep worktop", PrimitiveType.Cube, prepStation, new Vector3(0, .84f, .79f),
                new Vector3(2.2f, .12f, .76f), wood);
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
            Shape("Bottle shelf board", PrimitiveType.Cube, shelf, new Vector3(0, -thickness * .5f, 0),
                new Vector3(.66f, thickness, .27f), wood);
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

        void BuildDrinkSink()
        {
            var sink = Child("Drink disposal sink", prepStation);
            sink.localPosition = new Vector3(.65f, .945f, .675f);
            var drain = sink.gameObject.AddComponent<DrinkSink>();
            drain.Drained += OnGlassDrained;

            Shape("Basin floor", PrimitiveType.Cube, sink, new Vector3(0, -.039f, 0),
                new Vector3(.328f, .012f, .230f), dark, false);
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
            ticket.localPosition = new Vector3(-.40f, 1.69f, 1.04f);
            ticket.localRotation = Quaternion.Euler(0, 12f, 0);
            Card(ticket, "Prep ticket paper", new Vector2(.54f, .37f), cream);
            Text("Prep ticket title", ticket, new Vector3(-.02f, .137f, -.017f), "PREP TICKET", .044f, Ink);
            Shape("Prep ticket rule", PrimitiveType.Cube, ticket, new Vector3(0, .105f, -.013f),
                new Vector3(.45f, .002f, .001f), paperEdge, false);
            Orders.PreparationDisplay = Text("Prep order", ticket, new Vector3(-.222f, .078f, -.019f),
                "", .034f, Ink, TextAnchor.UpperLeft);
        }

        void BuildPrepControls()
        {
            var tools = Child("Prep controls", prepStation);
            tools.localPosition = new Vector3(.54f, 1.69f, .89f);
            tools.localRotation = Quaternion.Euler(0, -16f, 0);
            Card(tools, "Prep controls paper", new Vector2(.31f, .31f), cream);
            Text("Prep tools title", tools, new Vector3(0, .116f, -.016f), "PREP TOOLS", .036f, Ink);
            Button(tools, "FINISHES", new Vector3(0, .054f, -.02f), ToggleFinishes, .244f, .052f);
            Button(tools, "MINIGAMES", new Vector3(0, -.010f, -.02f), ToggleActivityMenu, .244f, .052f);
            Button(tools, "RESET DRINK", new Vector3(0, -.074f, -.02f), ResetDrink, .244f, .052f);
            Text("Return to service", tools, new Vector3(0, -.124f, -.016f), "TURN BACK TO SERVE", .024f, Ink);
            finishDrawer = BuildGarnishCard(prepStation);
        }
    }
}
