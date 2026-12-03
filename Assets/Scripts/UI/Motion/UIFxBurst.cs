using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GH.Game.UI
{
    /// <summary>
    /// 金粒子迸发：不用 ParticleSystem，直接在 Canvas 上生成一圈金色小圆点动画。
    /// 这样一定能盖在 UI 之上，也不受相机、材质、渲染管线设置影响。
    /// </summary>
    public static class UIFxBurst
    {
        private static Sprite dotSprite;

        public static void Spawn(RectTransform anchor, int count = 14, float spread = 110f,
                                 Color? tint = null, float lifetime = 0.75f, float gravity = 620f)
        {
            if (!Application.isPlaying || anchor == null) return;

            var canvas = anchor.GetComponentInParent<Canvas>();
            if (canvas == null) return;

            var go = new GameObject("~CoinBurst", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas.rootCanvas.transform, false);
            rt.sizeDelta = Vector2.zero;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.position = anchor.position;
            rt.SetAsLastSibling();

            var runner = go.AddComponent<CoinBurstRunner>();
            runner.Init(count, spread, tint ?? new Color(1f, 0.83f, 0.42f, 1f), lifetime, gravity);
        }

        internal static Sprite DotSprite()
        {
            if (dotSprite != null) return dotSprite;

            const int size = 48;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.hideFlags = HideFlags.HideAndDontSave;
            tex.wrapMode = TextureWrapMode.Clamp;

            float c = (size - 1) * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - c) / c;
                    float dy = (y - c) / c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a;                                  // 边缘更柔
                    float core = Mathf.Clamp01(1f - d * 2.2f);  // 中间更亮的核
                    byte alpha = (byte)(a * 255f);
                    byte lum = (byte)(180 + 75 * core);
                    px[y * size + x] = new Color32(255, lum, (byte)(lum * 0.75f), alpha);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);

            dotSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            dotSprite.hideFlags = HideFlags.HideAndDontSave;
            return dotSprite;
        }
    }

    /// <summary>单次迸发实例，播完自毁。</summary>
    internal class CoinBurstRunner : MonoBehaviour
    {
        private struct Dot
        {
            public RectTransform rt;
            public Image img;
            public Vector2 velocity;
            public float spin;
            public float size;
        }

        private readonly List<Dot> dots = new List<Dot>();
        private float elapsed;
        private float lifetime = 0.75f;
        private float gravity = 620f;

        public void Init(int count, float spread, Color tint, float life, float gravityValue)
        {
            lifetime = Mathf.Max(0.1f, life);
            gravity = gravityValue;
            var sprite = UIFxBurst.DotSprite();

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("d" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                var rt = (RectTransform)go.transform;
                rt.SetParent(transform, false);

                float size = Random.Range(9f, 22f);
                rt.sizeDelta = new Vector2(size, size);
                go.transform.localScale = Vector3.one;
                rt.anchoredPosition = Random.insideUnitCircle * 10f;

                var img = go.GetComponent<Image>();
                img.sprite = sprite;
                img.raycastTarget = false;
                img.color = tint;
                img.preserveAspect = true;

                float ang = Random.Range(0.25f, 2.89f); // 主要向上，略带左右
                float speed = Random.Range(0.35f, 1f) * spread;
                var vel = new Vector2(Mathf.Cos(ang) * speed * 0.75f, Mathf.Sin(ang) * speed);

                dots.Add(new Dot
                {
                    rt = rt,
                    img = img,
                    velocity = vel,
                    spin = Random.Range(-220f, 220f),
                    size = size
                });
            }
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(elapsed / lifetime);

            for (int i = 0; i < dots.Count; i++)
            {
                var d = dots[i];
                if (d.rt == null) continue;

                d.velocity += new Vector2(0f, -gravity * Time.unscaledDeltaTime); // 重力
                d.velocity *= 1f - 4.2f * Time.unscaledDeltaTime;              // 阻尼
                d.rt.anchoredPosition += d.velocity * Time.unscaledDeltaTime;
                d.rt.localRotation = Quaternion.Euler(0f, 0f, d.spin * elapsed);

                float sc = Mathf.Lerp(1f, 0.45f, k);
                d.rt.localScale = new Vector3(sc, sc, 1f);

                var c = d.img.color;
                c.a = k < 0.55f ? 1f : Mathf.Clamp01(1f - (k - 0.55f) / 0.45f);
                d.img.color = c;

                dots[i] = d;
            }

            if (elapsed >= lifetime) Destroy(gameObject);
        }
    }
}
