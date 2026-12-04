using TipsyXR.Domain;
using TipsyXR.Gameplay;
using UnityEngine;

namespace TipsyXR.Presentation
{
    sealed class ScottArt : MonoBehaviour
    {
        SpriteRenderer picture;
        OrderManager orders;
        Sprite[] frames;
        float reactUntil;
        int expression;

        public void Bind(SpriteRenderer renderer, OrderManager orderManager)
        {
            var sheet = Resources.Load<Texture2D>("Upstream/Pixel/NPC/Scott-Sheet");
            if (!sheet) return;
            picture = renderer;
            orders = orderManager;
            int frameWidth = sheet.width / 10;
            frames = new Sprite[6];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(sheet, new Rect(frameWidth * i, 0, frameWidth, sheet.height),
                    new Vector2(.5f, .5f), sheet.height / .92f);
            picture.sprite = frames[0];
            orders.OrderServed += React;
        }

        void React(ScoreResult result)
        {
            expression = result.IsSatisfactory ? 2 : 4;
            reactUntil = Time.unscaledTime + 2.7f;
        }

        void Update()
        {
            if (frames == null) return;
            int baseFrame = Time.unscaledTime < reactUntil ? expression : 0;
            int frame = (int)(Time.unscaledTime / .54f) % 2;
            picture.sprite = frames[baseFrame + frame];
        }

        void OnDestroy()
        {
            if (orders) orders.OrderServed -= React;
            if (frames == null) return;
            foreach (var frame in frames) Destroy(frame);
        }
    }
}
