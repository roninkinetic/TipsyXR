using System;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using TipsyXR.Presentation;
using TipsyXR.UI;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const int PatronSeatCount = 4;
        const float FirstPatronHandoff = 3f;
        const float ServedDepartureDelay = 1.75f;

        sealed class SeatedOrder
        {
            public readonly PatronProfile Patron;
            public OrderManager.Ticket Ticket;
            public readonly PatronPatience Patience;
            public readonly float PrepTarget;
            public float DepartureIn = ServedDepartureDelay;

            public SeatedOrder(PatronProfile patron, OrderManager.Ticket ticket, float prepTarget, PatronPatience patience)
            {
                Patron = patron;
                Ticket = ticket;
                PrepTarget = prepTarget;
                Patience = patience;
            }
        }

        readonly SeatedOrder[] seatedOrders = new SeatedOrder[PatronSeatCount];
        readonly PatronArt[] seatArt = new PatronArt[PatronSeatCount];
        readonly (TextMesh Name, TextMesh Recipe, TextMesh Hint, TextMesh Time, PatronPatienceMeter Meter,
            Renderer Edge, WorldButton Button)[] seatCards = new (TextMesh, TextMesh, TextMesh, TextMesh,
                PatronPatienceMeter, Renderer, WorldButton)[PatronSeatCount];
        PatronArt patronArt;
        int focusedPatronSeat = -1;
        float waitingPatronIn = -1f, firstPatronHandoffIn = -1f;
        TextMesh prepPatronName;

        static float PatronSeatX(int seat) => (seat - 1.5f) * .61f;
        static string SeatCaption(int seat, string name) => $"{seat + 1}  {name}";
        SeatedOrder FocusedOrder => focusedPatronSeat >= 0 ? seatedOrders[focusedPatronSeat] : null;
        bool HasOpenTicket(int seat) => seatedOrders[seat] is { } order && !order.Ticket.Complete && !order.Patience.Expired;
        internal RecipeDefinition RecipeAtSeat(int seat) => HasOpenTicket(seat) ? seatedOrders[seat].Ticket.Recipe : null;
        internal PatronPatience PatienceAtSeat(int seat) => seatedOrders[seat]?.Patience;

        void BuildPatron(Transform root, Transform counter)
        {
            // The far edge covers the torso cut on the original sprite sheets.
            Vector3 farRim = root.InverseTransformPoint(counter.TransformPoint(new Vector3(0f, .5f, .5f)));
            Vector3 baseline = farRim + new Vector3(0f, -.054f, .018f);
            patronArt = BuildPortrait(root, "Bar patron", baseline + PatronSeatX(SharkSeat) * Vector3.right);
            var fill = Unlit("Patience fill", Color.white);
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var seat = Child($"Patron seat {i + 1}", root);
                seat.localPosition = baseline + PatronSeatX(i) * Vector3.right;
                seatArt[i] = BuildPortrait(seat, "Portrait", Vector3.zero);
                seatArt[i].transform.localScale = Vector3.one * .75f;
                BuildPatronCard(seat, i, fill);
                seat.gameObject.SetActive(false);
            }
        }

        void BuildPatronCard(Transform seat, int index, Material fill)
        {
            var card = Child("Patron order", seat);
            card.localPosition = new Vector3(0f, .843f, -.067f);
            Card(card, "Patron order paper", new Vector2(.43f, .254f), cream, .005f);
            var edge = card.Find("Patron order paper edge").GetComponent<Renderer>();
            var name = Text("Patron name", card, new Vector3(0f, .091f, -.014f), "", .037f, Ink);
            var recipe = Text("Requested drink", card, new Vector3(0f, .046f, -.014f), "", .033f, Ink);
            var hint = Text("Ticket selection", card, new Vector3(0f, .008f, -.014f), "", .025f, Ink);
            var meter = PatronPatienceMeter.Create(card, new Vector3(0f, -.046f, -.022f), cream, dark, fill);
            var time = Text("Patience time", card, new Vector3(0f, -.095f, -.014f), "", .025f, Ink);
            var collider = card.gameObject.AddComponent<BoxCollider>();
            collider.size = new Vector3(.43f, .254f, .035f);
            collider.isTrigger = true;
            var button = card.gameObject.AddComponent<WorldButton>();
            button.label = hint;
            button.onSelected = () => SelectPatronTicket(index);
            seatCards[index] = (name, recipe, hint, time, meter, edge, button);
        }

        PatronArt BuildPortrait(Transform parent, string name, Vector3 position)
        {
            var actor = Child(name, parent);
            actor.localPosition = position;
            var picture = actor.gameObject.AddComponent<SpriteRenderer>();
            if (!spriteMaterial) spriteMaterial = new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
            picture.sharedMaterial = spriteMaterial;
            var art = actor.gameObject.AddComponent<PatronArt>();
            art.Bind(picture, null);
            return art;
        }

        void SeatPatron(int seat, PatronProfile patron, OrderManager.Ticket ticket)
        {
            float target = TargetSeconds(ticket.Recipe);
            servingPads[seat].Zone.ClearPendingDrops();
            seatedOrders[seat] = new SeatedOrder(patron, ticket, target,
                new PatronPatience(Mathf.Max(90f, target + 30f)));
            SetPreparationFocus(focusedPatronSeat);
            ShowPatronLine(seat);
            DrawPacing();
        }

        int FindOpenPatronSeat() => Array.FindIndex(seatedOrders, seat => seat == null);

        int FindNextTicket(int after)
        {
            for (int i = 1; i <= PatronSeatCount; i++)
            {
                int seat = (after + i) % PatronSeatCount;
                if (HasOpenTicket(seat)) return seat;
            }
            return -1;
        }

        bool IsSeated(PatronProfile patron) => Array.Exists(seatedOrders, seat => seat?.Patron == patron);

        PatronProfile TakeRegularPatron()
        {
            var regulars = PatronCatalog.Regular;
            PatronProfile patron;
            do
            {
                patron = regulars[regularPatronIndex];
                regularPatronIndex = (regularPatronIndex + 1) % regulars.Count;
            } while (IsSeated(patron));
            return patron;
        }

        void TickPatronLine(float dt)
        {
            string expiredPatron = null;
            bool lineupChanged = false;
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var order = seatedOrders[i];
                if (order == null) continue;
                if (order.Ticket.Complete)
                {
                    order.DepartureIn -= dt;
                    if (order.DepartureIn > 0f) continue;
                }
                else
                {
                    if (!order.Patience.Tick(dt)) continue;
                    expiredPatron = order.Patron.DisplayName;
                }
                VacateSeat(i);
                lineupChanged = true;
            }
            if (expiredPatron != null) FinishMessage($"{expiredPatron} left after their patience ran out.");
            if (lineupChanged)
            {
                SetPreparationFocus(focusedPatronSeat);
                ShowPatronLine();
                DrawPacing();
                SaveCheckpoint();
            }

            int openSeat = FindOpenPatronSeat();
            if (openSeat < 0) { waitingPatronIn = -1f; return; }
            if (waitingPatronIn < 0f) waitingPatronIn = pacing.NextPatronDelay;
            waitingPatronIn -= dt;
            if (waitingPatronIn > 0f) return;
            var patron = TakeWaitingFish() ?? TakeRegularPatron();
            waitingPatronIn = pacing.NextPatronDelay;
            if (!Orders.TryCreatePatronTicket(patron.Species, out var ticket, patron.Role == PatronRole.Fishing)) return;
            SeatPatron(openSeat, patron, ticket);
            if (FindOpenPatronSeat() < 0) waitingPatronIn = -1f;
            SaveCheckpoint();
        }

        PatronProfile TakeWaitingFish()
        {
            if (!fishOrderWaiting) return null;
            var fish = PatronCatalog.Fish;
            for (int i = 0; i < fish.Count; i++)
            {
                var candidate = fish[fishPatronIndex];
                fishPatronIndex = (fishPatronIndex + 1) % fish.Count;
                if (IsSeated(candidate)) continue;
                fishOrderWaiting = false;
                return candidate;
            }
            return null;
        }

        void VacateSeat(int seat)
        {
            servingPads[seat].Zone.ClearPendingDrops();
            seatedOrders[seat] = null;
        }

        void SetPreparationFocus(int seat)
        {
            focusedPatronSeat = seat >= 0 && HasOpenTicket(seat) ? seat : FindNextTicket(seat);
            var order = FocusedOrder;
            Orders.DisplayPatronTicket(order?.Ticket);
            string name = order == null ? "" : SeatCaption(focusedPatronSeat, order.Patron.DisplayName);
            Orders.NamePatron(name);
            if (prepPatronName) prepPatronName.text = name;
            if (recipeCard && recipeCard.activeSelf) OpenOrderRecipe();
        }

        internal void SelectPatronTicket(int seat)
        {
            if (Orders.IsGinTutorial || seat is < 0 or >= PatronSeatCount || !HasOpenTicket(seat)) return;
            SetPreparationFocus(seat);
            RefreshSeatCards();
            audio?.Play(BarAudio.Cue.Click, seatArt[seat].transform);
            DrawPacing();
            SaveCheckpoint();
        }

        void ShowPatronLine(int speakingSeat = -1)
        {
            bool tutorial = Orders.IsGinTutorial;
            patronArt.gameObject.SetActive(tutorial);
            patronArt.ListenForOrders(tutorial ? Orders : null);
            if (tutorial)
            {
                var shark = PatronCatalog.Get(PatronCatalog.SharkId);
                patronArt.Show(shark.Id);
                patronArt.Speak();
                Orders.NamePatron(SeatCaption(SharkSeat, shark.DisplayName));
                prepPatronName.text = SeatCaption(SharkSeat, shark.DisplayName);
                audio?.Play(BarAudio.Cue.Entrance, patronArt.transform);
            }
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var order = seatedOrders[i];
                var art = seatArt[i];
                art.transform.parent.gameObject.SetActive(!tutorial && order != null);
                if (tutorial || order == null) continue;
                art.Show(order.Patron.Id);
                if (i == speakingSeat) audio?.Play(BarAudio.Cue.Entrance, art.transform);
            }
            RefreshSeatCards();
            RefreshServingPads();
            PositionServiceBoards(tutorial);
        }

        void RefreshSeatCards()
        {
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var order = seatedOrders[i];
                if (order == null) continue;
                var card = seatCards[i];
                bool selected = i == focusedPatronSeat;
                card.Edge.sharedMaterial = selected ? brass : paperEdge;
                card.Name.text = SeatCaption(i, order.Patron.DisplayName);
                card.Recipe.text = order.Ticket.Recipe.DisplayName;
                string preparation = order.Ticket.Recipe.ProcessingTags.Contains("shaken") ? "SHAKEN" : "MIXED";
                card.Hint.text = order.Ticket.Complete ? "SERVED"
                    : (order.Ticket.Result != null ? "CHECK DRINK" : preparation) + (selected ? " / ON PREP TICKET" : " / VIEW TICKET");
                card.Button.interactable = !order.Ticket.Complete;
                card.Meter.gameObject.SetActive(!order.Ticket.Complete);
            }
            RefreshPrepTicketList();
            RefreshPatienceMeters();
        }

        void RefreshPatienceMeters()
        {
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var order = seatedOrders[i];
                if (order == null) continue;
                var card = seatCards[i];
                card.Meter.SetFraction(order.Patience.RemainingFraction);
                int seconds = Mathf.CeilToInt(order.Patience.RemainingSeconds);
                string text = order.Ticket.Complete ? "" : $"PATIENCE  {seconds / 60}:{seconds % 60:00}";
                if (card.Time.text != text) card.Time.text = text;
            }
        }
    }
}
