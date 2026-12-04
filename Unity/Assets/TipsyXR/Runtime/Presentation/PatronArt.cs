using System.Collections.Generic;
using TipsyXR.Domain;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR.Presentation
{
    public sealed class PatronArt : MonoBehaviour
    {
        const string SheetDirectory = "Upstream/Pixel/NPC/";
        const float StandardCellHeight = .92f;
        const float MouthFrameTime = .18f;

        readonly Dictionary<string, Sprite[]> atlas = new Dictionary<string, Sprite[]>();
        SpriteRenderer picture;
        OrderManager orders;
        Sprite[] frames;
        float speakingSince, speakingUntil, reactingUntil;
        int expression;

        public PatronProfile Current { get; private set; }

        public void Bind(SpriteRenderer renderer, OrderManager orderManager)
        {
            picture = renderer;
            ListenForOrders(orderManager);
        }

        internal void ListenForOrders(OrderManager orderManager)
        {
            if (orders == orderManager) return;
            if (orders) orders.OrderServed -= ReactToOrder;
            orders = orderManager;
            if (orders) orders.OrderServed += ReactToOrder;
        }

        public void Show(string patronId)
        {
            var profile = PatronCatalog.Get(patronId);
            if (profile == null || !picture) return;
            if (Current == profile) return;

            if (!atlas.TryGetValue(profile.Sheet, out Sprite[] sheet))
            {
                var texture = Resources.Load<Texture2D>(SheetDirectory + profile.Sheet);
                if (!texture) return;

                int width = texture.width / profile.Columns;
                float pixelsPerUnit = texture.height / StandardCellHeight;
                sheet = new Sprite[profile.Columns];
                // Keep a common baseline for the full atlas cells. Their authored
                // transparent margins and expressions stay aligned during animation.
                for (int i = 0; i < sheet.Length; i++)
                    sheet[i] = Sprite.Create(texture, new Rect(i * width, 0, width, texture.height),
                        new Vector2(.5f, 0f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
                atlas.Add(profile.Sheet, sheet);
            }

            Current = profile;
            frames = sheet;
            reactingUntil = 0f;
            picture.sprite = frames[0];
            Speak();
        }

        public void Speak()
        {
            speakingSince = Time.unscaledTime;
            speakingUntil = speakingSince + .9f;
        }

        internal void ReactToOrder(ScoreResult result)
        {
            expression = result.IsSatisfactory ? 2 : 4;
            reactingUntil = Time.unscaledTime + 2.7f;
            Speak();
        }

        void Update()
        {
            if (frames == null) return;

            float now = Time.unscaledTime;
            int closed = Mathf.Min(now < reactingUntil ? expression : 0, frames.Length - 1);
            bool open = now < speakingUntil && (int)((now - speakingSince) / MouthFrameTime) % 2 == 1;
            int frame = open && closed + 1 < frames.Length ? closed + 1 : closed;
            picture.sprite = frames[frame];
        }

        void OnDestroy()
        {
            if (orders) orders.OrderServed -= ReactToOrder;
            foreach (Sprite[] sheet in atlas.Values)
                foreach (Sprite frame in sheet) Destroy(frame);
        }
    }
}
