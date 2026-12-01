using UnityEngine;

public enum NavalSound { Gun, HeavyGun, Splash, TorpedoLaunch, TorpedoImpact, Bomb, Powder, Steam, Flak, HullImpact, ArmorImpact }

public sealed class NavalAudio : MonoBehaviour
{
    private const int SampleRate = 24000;
    private static NavalAudio active;
    private readonly AudioClip[] clips = new AudioClip[(int)NavalSound.ArmorImpact + 1];
    private readonly AudioSource[] voices = new AudioSource[16];
    private readonly float[] voiceScores = new float[16];
    private int sequence;

    public void Initialize()
    {
        active = this;
        for (int i = 0; i < clips.Length; i++) clips[i] = Build((NavalSound)i);
    }

    public static void Play(NavalSound sound, Vector3 point)
    {
        if (active != null) active.Emit(sound, point);
    }

    public static AudioSource CreateSteamLoop(Transform parent)
    {
        if (active == null) return null;
        AudioSource source = Source(parent, "Steam machinery");
        source.clip = active.clips[(int)NavalSound.Steam];
        source.loop = true;
        source.minDistance = 6f;
        source.maxDistance = 115f;
        source.volume = 0f;
        return source;
    }

    private static AudioSource Source(Transform parent, string label)
    {
        GameObject obj = new GameObject(label);
        obj.transform.SetParent(parent, false);
        AudioSource source = obj.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        return source;
    }

    private void Emit(NavalSound sound, Vector3 point)
    {
        bool soft = sound == NavalSound.Splash || sound == NavalSound.TorpedoLaunch || sound == NavalSound.Flak ||
                    sound == NavalSound.HullImpact || sound == NavalSound.ArmorImpact;
        float range = soft ? (sound == NavalSound.Flak ? 180f : sound == NavalSound.TorpedoLaunch ? 95f : 130f)
                           : sound == NavalSound.Gun ? 500f : 900f;
        var camera = Camera.main;
        float distance = camera != null ? Vector3.Distance(camera.transform.position, point) : 0f;
        if (distance >= range) return;
        float score = (1f - distance / range) * (soft ? .35f : sound == NavalSound.Gun ? .65f : 1f);
        int slot = -1;
        for (int i = 0; i < voices.Length; i++)
        {
            if (voices[i] == null || !voices[i].isPlaying) { slot = i; break; }
            if (voiceScores[i] < score && (slot < 0 || voiceScores[i] < voiceScores[slot])) slot = i;
        }
        if (slot < 0) return;
        var source = voices[slot];
        if (source == null) source = voices[slot] = Source(transform, "Naval sound voice");
        source.Stop();
        source.transform.position = point;
        source.clip = clips[(int)sound];
        source.pitch = .94f + .02f * (sequence++ % 7);
        source.minDistance = soft ? 4f : 16f;
        source.maxDistance = range;
        source.volume = soft ? .55f : sound == NavalSound.Gun ? .62f : .82f;
        source.priority = soft ? 160 : 100;
        voiceScores[slot] = score;
        source.Play();
    }

    private static AudioClip Build(NavalSound sound)
    {
        bool steam = sound == NavalSound.Steam;
        bool heavy = sound == NavalSound.HeavyGun || sound == NavalSound.TorpedoImpact ||
                     sound == NavalSound.Bomb || sound == NavalSound.Powder;
        bool contact = sound == NavalSound.HullImpact || sound == NavalSound.ArmorImpact;
        float length = sound == NavalSound.Flak ? .085f : contact ? .27f : steam ? 2f : heavy ? 2.2f : sound == NavalSound.Gun ? 1.1f : .85f;
        float[] pcm = new float[Mathf.RoundToInt(length * SampleRate)];
        var random = new System.Random(7937 + (int)sound * 83);
        float slow = 0f, rumble = 0f, phase = 0f;
        for (int i = 0; i < pcm.Length; i++)
        {
            float t = i / (float)SampleRate;
            float noise = (float)random.NextDouble() * 2f - 1f;
            slow += .065f * (noise - slow);
            rumble += .012f * (noise - rumble);
            float value;
            if (steam)
            {
                float cycle = t * Mathf.PI * 8f;
                float stroke = (.5f + .5f * Mathf.Cos(cycle));
                stroke *= stroke * stroke;
                value = .18f * Mathf.Sin(2f * Mathf.PI * 42f * t) +
                    .12f * Mathf.Sin(2f * Mathf.PI * 66f * t) +
                    stroke * (.36f * slow + .13f * Mathf.Cos(2f * Mathf.PI * 106f * t));
                value += .22f * slow * Mathf.Clamp01(Mathf.Min(t, length - t) * 35f);
            }
            else if (sound == NavalSound.Splash || sound == NavalSound.TorpedoLaunch)
            {
                bool splash = sound == NavalSound.Splash;
                phase += 2f * Mathf.PI * Mathf.Lerp(splash ? 180f : 410f, splash ? 65f : 125f, t / length) / SampleRate;
                float bubbles = .6f + .4f * Mathf.Sin(2f * Mathf.PI * (17f * t + 11f * t * t));
                value = .42f * (noise - slow) * Mathf.Exp(-t * (splash ? 17f : 9f)) +
                    .75f * slow * bubbles * Mathf.Exp(-t * 5f) +
                    .32f * Mathf.Sin(phase) * Mathf.Exp(-t * 11f);
            }
            else if (sound == NavalSound.Flak)
            {
                float crack = .95f * (noise - slow) * Mathf.Exp(-t * 105f);
                float punch = .72f * (slow - rumble) * Mathf.Exp(-t * 57f);
                float boltAge = t - .023f;
                float bolt = boltAge >= 0f ? .22f * (noise - slow) * Mathf.Exp(-boltAge * 230f) : 0f;
                value = crack + punch + bolt;
            }
            else if (contact)
            {
                float pitch = sound == NavalSound.ArmorImpact ? 480f : 105f;
                float decay = sound == NavalSound.ArmorImpact ? 15f : 32f;
                value = .62f * noise * Mathf.Exp(-t * 65f) +
                    (.40f * Mathf.Sin(2f * Mathf.PI * pitch * t) +
                     .11f * Mathf.Sin(2f * Mathf.PI * pitch * 2.37f * t)) * Mathf.Exp(-t * decay);
            }
            else
            {
                float initial = sound == NavalSound.TorpedoImpact ? 54f : sound == NavalSound.HeavyGun ? 75f : heavy ? 88f : 125f;
                phase += 2f * Mathf.PI * (initial * (.55f + .45f * Mathf.Exp(-t * 8f))) / SampleRate;
                float snap = (sound == NavalSound.TorpedoImpact ? .28f : .70f) * (noise - slow) * Mathf.Exp(-t * 46f);
                float body = .60f * Mathf.Sin(phase) * Mathf.Exp(-t * (heavy ? 5f : 11f));
                float tail = (1.4f * slow + 2f * rumble) * Mathf.Exp(-t * (heavy ? 2.4f : 5f));
                float echo = t > .13f ? .33f * slow * Mathf.Exp(-(t - .13f) * 5f) : 0f;
                float spray = sound == NavalSound.TorpedoImpact ? .45f * slow * Mathf.Exp(-t * 3f) : 0f;
                value = snap + body + tail + echo + spray;
            }
            if (!steam) value *= Mathf.Clamp01(t * 1800f) * Mathf.Clamp01((length - t) * 14f);
            pcm[i] = value / (1f + Mathf.Abs(value));
        }
        var clip = AudioClip.Create("Sea of Bots " + sound, pcm.Length, 1, SampleRate, false);
        clip.SetData(pcm, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (active == this) active = null;
        foreach (var voice in voices) if (voice != null) voice.Stop();
        foreach (var clip in clips) if (clip != null) Destroy(clip);
    }
}
