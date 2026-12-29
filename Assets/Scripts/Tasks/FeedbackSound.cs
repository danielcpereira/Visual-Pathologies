using UnityEngine;

namespace VisualPathologies.Tasks
{
    // Short sounds for a right and a wrong answer in the tasks. Made in code (no audio files):
    //   right = two rising soft notes, wrong = a short low buzz.
    public static class FeedbackSound
    {
        private const int SampleRate = 44100;

        private static AudioSource source;
        private static AudioClip good, bad;

        public static float Volume = 0.6f;

        public static void PlayGood()
        {
            if (good == null) good = MakeGood(); // == null also catches a clip Unity destroyed
            Play(good);
        }

        public static void PlayBad()
        {
            if (bad == null) bad = MakeBad();
            Play(bad);
        }

        private static void Play(AudioClip clip)
        {
            if (source == null)
            {
                GameObject go = new GameObject("FeedbackSound");
                Object.DontDestroyOnLoad(go);
                source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f; // plain stereo, always at the same volume
            }
            source.PlayOneShot(clip, Volume);
            Debug.Log("[FeedbackSound] " + clip.name);
        }

        // E6 then A6, each with a soft attack and a ring-out
        private static AudioClip MakeGood()
        {
            float[] data = new float[(int)(SampleRate * 0.34f)];
            AddTone(data, 0f, 0.18f, 1318.5f, 0.45f);
            AddTone(data, 0.10f, 0.24f, 1760f, 0.45f);
            return MakeClip("FeedbackGood", data);
        }

        // low, slightly rough buzz that drops in pitch
        private static AudioClip MakeBad()
        {
            float[] data = new float[(int)(SampleRate * 0.32f)];
            float phase = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(190f, 120f, t / 0.32f);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float wave = Mathf.Sign(Mathf.Sin(phase)) * 0.5f + Mathf.Sin(phase) * 0.5f; // square + sine
                float env = Mathf.Min(1f, t / 0.01f) * Mathf.Exp(-t * 6f);
                data[i] = wave * env * 0.5f;
            }
            return MakeClip("FeedbackBad", data);
        }

        private static void AddTone(float[] data, float start, float length, float freq, float gain)
        {
            int first = (int)(start * SampleRate);
            int count = (int)(length * SampleRate);
            for (int i = 0; i < count && first + i < data.Length; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 14f);
                data[first + i] += Mathf.Sin(2f * Mathf.PI * freq * t) * env * gain;
            }
        }

        private static AudioClip MakeClip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
