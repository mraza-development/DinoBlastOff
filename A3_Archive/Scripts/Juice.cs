using System.Collections;
using UnityEngine;

// All feedback in one place: sounds, particles, text pops and camera shake.
// Sounds are generated in code, so the greybox needs no audio files.
public class Juice : MonoBehaviour
{
    const int SampleRate = 44100;

    public static Juice Instance { get; private set; }

    [Header("Volume")]
    [Range(0f, 1f)] public float sfxVolume = 0.5f;
    [Range(0f, 1f)] public float engineVolume = 0.25f;

    [Header("Camera shake")]
    public float jumpShake = 0.3f;
    public float comboShake = 0.5f;
    public float hitShake = 0.8f;

    [Header("Particles and pops")]
    public int burstCount = 20;
    public float flameRate = 60f;
    public float popTime = 0.8f;
    public float popRiseSpeed = 4f;
    public Vector3 flameOffset = new Vector3(-0.55f, -0.4f, 0f);

    RexyController rexy;
    CameraFollow cam;
    AudioSource sfx, engine;
    ParticleSystem burst, flame;
    Material particleMaterial;
    AudioClip jumpClip, fruitClip, comboClip, hitClip, winClip, loseClip;
    Font font;

    void Awake()
    {
        Instance = this;
        rexy = FindAnyObjectByType<RexyController>();
        cam = FindAnyObjectByType<CameraFollow>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        jumpClip = Tone(300f, 700f, 0.25f);
        fruitClip = Tone(700f, 1000f, 0.1f);
        comboClip = Tone(500f, 1500f, 0.4f);
        hitClip = Tone(220f, 70f, 0.35f);
        winClip = Tone(400f, 1600f, 0.8f);
        loseClip = Tone(400f, 100f, 0.6f);

        sfx = gameObject.AddComponent<AudioSource>();
        engine = gameObject.AddComponent<AudioSource>();
        engine.clip = Noise(1f);
        engine.loop = true;
        engine.volume = 0f;
        engine.Play();

        particleMaterial = new Material(Shader.Find("Sprites/Default"));
        burst = MakeParticles("Burst", transform, 0.5f, 7f, 0.35f);
        flame = MakeParticles("Flame", rexy.transform, 0.35f, 1.5f, 0.4f);
        flame.transform.localPosition = flameOffset;
        var main = flame.main;
        main.startColor = new Color(1f, 0.6f, 0.1f);
        flame.Play();
    }

    void OnDestroy() => Destroy(particleMaterial);

    void Update()
    {
        var emission = flame.emission;
        emission.rateOverTime = rexy.IsThrusting ? flameRate : 0f;
        engine.volume = Mathf.MoveTowards(engine.volume, rexy.IsThrusting ? engineVolume : 0f, 3f * Time.deltaTime);
    }

    // ---------- called by the gameplay scripts ----------
    public void Jump(Vector3 pos, TimingBar.Result result)
    {
        bool perfect = result == TimingBar.Result.Perfect;
        string text = perfect ? "PERFECT!" : result == TimingBar.Result.Good ? "GOOD" : "WEAK...";
        Play(jumpClip, pos, perfect ? Color.green : Color.white, text, perfect ? jumpShake : 0f);
    }

    public void Fruit(Vector3 pos, Color colour, bool combo) =>
        Play(combo ? comboClip : fruitClip, pos, colour, combo ? "COMBO BLAST!" : "+FUEL", combo ? comboShake : 0f);

    public void CloudHit(Vector3 pos) => Play(hitClip, pos, new Color(0.3f, 0.4f, 0.6f), "SPLASH!", hitShake);

    public void RunEnd(Vector3 pos, bool won) =>
        Play(won ? winClip : loseClip, pos, won ? Color.yellow : new Color(0.6f, 0.36f, 0.2f), "", hitShake);

    void Play(AudioClip clip, Vector3 pos, Color colour, string text, float shake)
    {
        sfx.PlayOneShot(clip, sfxVolume);
        burst.Emit(new ParticleSystem.EmitParams { position = pos, startColor = colour, applyShapeToPosition = true }, burstCount);
        if (shake > 0f) cam.Shake(shake);
        if (text != "") StartCoroutine(Pop(text, pos + Vector3.up * 2f, colour));
    }

    // Text that floats up and fades out.
    IEnumerator Pop(string text, Vector3 pos, Color colour)
    {
        var tm = new GameObject("Pop").AddComponent<TextMesh>();
        tm.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        tm.font = font; tm.text = text; tm.fontSize = 48; tm.characterSize = 0.25f;
        tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;

        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            // Moves forward with Rexy while he flies, so the player has time to read it.
            float forward = rexy.Current == RexyController.State.Flying ? rexy.cfg.runSpeed : 0f;
            pos += new Vector3(forward, popRiseSpeed, 0f) * Time.deltaTime;
            tm.transform.position = pos;
            colour.a = 1f - t / popTime;
            tm.color = colour;
            yield return null;
        }
        Destroy(tm.gameObject);
    }

    // ---------- builders ----------
    ParticleSystem MakeParticles(string name, Transform parent, float life, float speed, float size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.startSize = size;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.2f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
        return ps;
    }

    // A beep that slides from one pitch to another and fades out.
    static AudioClip Tone(float fromHz, float toHz, float seconds)
    {
        var data = new float[(int)(SampleRate * seconds)];
        float phase = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / data.Length;
            phase += 2f * Mathf.PI * Mathf.Lerp(fromHz, toHz, t) / SampleRate;
            data[i] = Mathf.Sin(phase) * (1f - t);
        }
        return MakeClip("Tone", data);
    }

    // Soft noise for the rocket engine.
    static AudioClip Noise(float seconds)
    {
        var data = new float[(int)(SampleRate * seconds)];
        float last = 0f;
        for (int i = 0; i < data.Length; i++)
        {
            last = Mathf.Lerp(last, Random.Range(-1f, 1f), 0.15f);
            data[i] = last;
        }
        return MakeClip("Engine", data);
    }

    static AudioClip MakeClip(string name, float[] data)
    {
        var clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
