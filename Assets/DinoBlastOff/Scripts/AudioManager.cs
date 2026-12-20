using UnityEngine;
using UnityEngine.Audio;

public enum Sfx { Click, Buy, Deny, Coin, Fruit, Combo, Jump, Perfect, Splash, Hit, Boom, Land, Updraft, Win, Lose, Star }

// Plays music and sounds through the AudioMixer, so the Settings sliders can control them.
public class AudioManager : MonoBehaviour
{
    const int SampleRate = 44100;

    public static AudioManager Instance { get; private set; }

    public AudioMixer mixer;
    public AudioMixerGroup musicGroup, sfxGroup;
    public AudioClip menuMusic, gameMusic, climaxMusic;
    public AudioClip[] sounds;             // same order as the Sfx enum
    [Range(0f, 1f)] public float musicLevel = 0.5f;
    [Range(0f, 1f)] public float engineLevel = 0.35f;

    AudioSource music, sfx, engine;

    void Awake()
    {
        Instance = this;
        music = MakeSource(musicGroup, true);
        sfx = MakeSource(sfxGroup, false);
        engine = MakeSource(sfxGroup, true);
        engine.clip = MakeNoise();
        engine.volume = 0f;
        engine.Play();
    }

    // The mixer ignores SetFloat during Awake, so the saved volumes are applied in Start.
    void Start() => ApplyVolumes();

    AudioSource MakeSource(AudioMixerGroup group, bool loop)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = group;
        source.loop = loop;
        source.playOnAwake = false;
        return source;
    }

    public void PlayMusic(AudioClip clip)
    {
        music.clip = clip;
        music.volume = musicLevel;
        music.Play();
    }

    public void StopMusic() => music.Stop();

    public void Play(Sfx sound, float volume = 1f) => sfx.PlayOneShot(sounds[(int)sound], volume);

    public void SetEngine(bool on) =>
        engine.volume = Mathf.MoveTowards(engine.volume, on ? engineLevel : 0f, 3f * Time.unscaledDeltaTime);

    public void ApplyVolumes()
    {
        mixer.SetFloat("MusicVol", ToDecibels(SaveSystem.Data.music));
        mixer.SetFloat("SFXVol", ToDecibels(SaveSystem.Data.sfx));
    }

    // A slider is 0..1 but a mixer uses decibels: 1 = 0 dB, 0.1 = -20 dB, 0 = silent.
    static float ToDecibels(float slider) => Mathf.Log10(Mathf.Max(slider, 0.0001f)) * 20f;

    // Soft noise for the rocket engine, made in code.
    static AudioClip MakeNoise()
    {
        var data = new float[SampleRate];
        float last = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            last = Mathf.Lerp(last, Random.Range(-1f, 1f), 0.12f);
            data[i] = last;
        }
        var clip = AudioClip.Create("Engine", data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
