using TipsyXR.Domain;
using TipsyXR.Presentation;
using UnityEngine;

namespace TipsyXR
{
    public sealed partial class BarBootstrap
    {
        const int PatronSeatCount = 4;
        const float FirstPatronHandoff = 3f;
        readonly PatronProfile[] seatedPatrons = new PatronProfile[PatronSeatCount];
        readonly PatronArt[] seatArt = new PatronArt[PatronSeatCount];
        readonly TextMesh[] seatLabels = new TextMesh[PatronSeatCount];
        PatronArt patronArt;
        int activePatronSeat = -1, nextPatronSeat;
        float waitingPatronIn = -1f, firstPatronHandoffIn = -1f;

        void BuildPatron(Transform root, Transform counter)
        {
            // The original sprites end at the torso. Keep that cut below the far edge.
            Vector3 farRim = root.InverseTransformPoint(counter.TransformPoint(new Vector3(0f, .5f, .5f)));
            Vector3 baseline = farRim + new Vector3(0f, -.054f, .018f);
            patronArt = BuildPortrait(root, "Bar patron", baseline - .10f * Vector3.right);
            for (int i = 0; i < PatronSeatCount; i++)
            {
                var seat = Child($"Patron seat {i + 1}", root);
                seat.localPosition = baseline + (i - 1.5f) * .61f * Vector3.right;
                seatArt[i] = BuildPortrait(seat, "Portrait", Vector3.zero);
                seatArt[i].transform.localScale = Vector3.one * .75f;

                var card = Child("Seat card", seat);
                card.localPosition = new Vector3(0f, .074f, -.17f);
                card.localRotation = Quaternion.Euler(48f, 0, 0);
                Card(card, "Seat paper", new Vector2(.215f, .067f), wheat, .005f);
                seatLabels[i] = Text("Name and order status", card, new Vector3(0f, 0f, -.011f), "", .029f, Ink);
                seat.gameObject.SetActive(false);
            }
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

        void SeatServicePatron(PatronProfile patron, int seat)
        {
            if (activePatronSeat >= 0 && activePatronSeat != seat) seatedPatrons[activePatronSeat] = null;
            activePatronSeat = seat;
            seatedPatrons[seat] = patron;
            if (waitingPatronIn < 0f && FindOpenPatronSeat() >= 0) waitingPatronIn = pacing.NextPatronDelay;
        }

        int FindOpenPatronSeat()
        {
            for (int i = 1; i < PatronSeatCount; i++)
            {
                int seat = (activePatronSeat + i) % PatronSeatCount;
                if (seatedPatrons[seat] == null) return seat;
            }
            return -1;
        }

        int FindNextPatronSeat()
        {
            for (int i = 1; i < PatronSeatCount; i++)
            {
                int seat = (activePatronSeat + i) % PatronSeatCount;
                if (seatedPatrons[seat] != null) return seat;
            }
            return (activePatronSeat + 1) % PatronSeatCount;
        }

        PatronProfile TakeRegularPatron()
        {
            var regulars = PatronCatalog.Regular;
            while (true)
            {
                var patron = regulars[regularPatronIndex];
                regularPatronIndex = (regularPatronIndex + 1) % regulars.Count;
                if (System.Array.IndexOf(seatedPatrons, patron) < 0) return patron;
            }
        }

        void TickPatronLine(float dt)
        {
            if (waitingPatronIn < 0f || activePatronSeat < 0) return;
            waitingPatronIn -= dt;
            if (waitingPatronIn > 0f) return;
            int seat = FindOpenPatronSeat();
            if (seat < 0) { waitingPatronIn = -1f; return; }
            seatedPatrons[seat] = TakeRegularPatron();
            waitingPatronIn = FindOpenPatronSeat() < 0 ? -1f : pacing.NextPatronDelay;
            ShowPatronLine(seat);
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
                Orders.NamePatron(shark.DisplayName);
                audio?.Play(BarAudio.Cue.Entrance, patronArt.transform);
            }
            else if (currentServicePatron != null) Orders.NamePatron(currentServicePatron.DisplayName);

            for (int i = 0; i < PatronSeatCount; i++)
            {
                var patron = seatedPatrons[i];
                bool occupied = !tutorial && patron != null;
                bool active = occupied && i == activePatronSeat;
                var art = seatArt[i];
                art.transform.parent.gameObject.SetActive(occupied);
                art.ListenForOrders(active ? Orders : null);
                if (!occupied) continue;
                art.Show(patron.Id);
                seatLabels[i].text = patron.DisplayName + (active ? "\nCURRENT ORDER" : "\nWAITING");
                seatLabels[i].color = active ? ReadyInk : Ink;
                if (i != speakingSeat) continue;
                art.Speak();
                audio?.Play(BarAudio.Cue.Entrance, art.transform);
            }
        }

        string[] CapturePatronLine()
        {
            if (activePatronSeat < 0) return null;
            var ids = new string[PatronSeatCount];
            for (int i = 0; i < PatronSeatCount; i++) ids[i] = seatedPatrons[i]?.Id;
            return ids;
        }

        void RestorePatronLine(Gameplay.ShiftCheckpoint checkpoint)
        {
            var ids = checkpoint.SeatedPatronIds;
            activePatronSeat = ids == null ? 0 : Mathf.Clamp(checkpoint.ActivePatronSeat, 0, PatronSeatCount - 1);
            seatedPatrons[activePatronSeat] = currentServicePatron;
            if (ids != null)
                for (int i = 0; i < PatronSeatCount && i < ids.Length; i++)
                {
                    if (i == activePatronSeat) continue;
                    var patron = PatronCatalog.Get(ids[i]);
                    if (patron?.Role == PatronRole.Regular && System.Array.IndexOf(seatedPatrons, patron) < 0)
                        seatedPatrons[i] = patron;
                }

            waitingPatronIn = FindOpenPatronSeat() < 0 ? -1f :
                ids != null && DomainMath.IsFinite(checkpoint.WaitingPatronIn) && checkpoint.WaitingPatronIn >= 0f
                    ? Mathf.Min(pacing.NextPatronDelay, checkpoint.WaitingPatronIn) : pacing.NextPatronDelay;
        }
    }
}
