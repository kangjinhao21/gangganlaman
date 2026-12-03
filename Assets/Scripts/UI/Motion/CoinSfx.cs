using UnityEngine;

namespace GH.Game.UI
{
    /// <summary>
    /// 金币音效：不依赖任何音频资源，运行时合成一段经典「叮-叮」钱币声。
    /// 只在 Play 模式生效，编辑器里编辑场景不会产生对象。
    /// </summary>
    public static class CoinSfx
    {
        private static AudioClip clip;
        private static AudioSource source;

        public static void Play(float volume = 0.5f)
        {
            if (!Application.isPlaying) return;
            EnsureSource();
            if (source == null || clip == null) return;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private static void EnsureSource()
        {
            if (source != null) return;
            if (clip == null) clip = BuildClip();

            var go = new GameObject("~CoinSfxHost");
            go.hideFlags = HideFlags.HideAndDontSave;
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            if (Application.isPlaying) Object.DontDestroyOnLoad(go);
        }

        private static AudioClip BuildClip()
        {
            const int sr = 44100;
            const float dur = 0.28f;
            int n = Mathf.CeilToInt(sr * dur);
            var data = new float[n];

            // 两个音高：B5 -> E6，就是街机里最典型的捡钱音
            const float f1 = 987.77f;
            const float f2 = 1318.51f;
            const float split = 0.055f;

            for (int i = 0; i < n; i++)
            {
                float t = (float)i / sr;
                float f = t < split ? f1 : f2;
                float local = t < split ? t : t - split;

                // 快速起音、指数衰减，避免爆音
                float attack = Mathf.Clamp01(local / 0.004f);
                float env = attack * Mathf.Exp(-local * (t < split ? 26f : 11f));

                float tone = Mathf.Sin(2f * Mathf.PI * f * t)
                           + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)
                           + 0.12f * Mathf.Sin(2f * Mathf.PI * f * 3f * t);

                data[i] = tone * env * 0.3f;
            }

            var clip = AudioClip.Create("CoinChime", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
