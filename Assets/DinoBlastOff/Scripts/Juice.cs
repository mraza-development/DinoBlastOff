using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// All game feel in one place: particles, text pops, camera shake, slow motion and sounds.
public class Juice : MonoBehaviour
{
    const int MilestoneStep = 50;

    public static Juice Instance { get; private set; }

    public RexyController rexy;
    public CameraDirector cam;
    public ParticleSystem burst, confetti, flame, smoke;
    public TextMeshPro popPrefab;

    [Header("Camera shake")]
    public float jumpShake = 0.3f;
    public float comboShake = 0.4f;
    public float hitShake = 0.8f;

    [Header("Amounts")]
    public int burstCount = 16;
    public float flameRate = 170f;
    public float smokeRate = 35f;
    public float popTime = 0.9f;
    public float popRiseSpeed = 4f;
    public float freezeTime = 0.06f;       // tiny stop when Rexy is hit

    readonly List<TextMeshPro> pops = new List<TextMeshPro>();

    int nextMilestone = MilestoneStep;
    float lastPopTime = -10f, lastPopOffset;
    float record;                          // the best height on this level so far; 0 = nothing to beat

    public void SetRecord(float height) => record = height;

    void Awake() => Instance = this;

    void Update()
    {
        var f = flame.emission;
        f.rateOverTime = rexy.IsThrusting ? flameRate : 0f;
        var s = smoke.emission;
        s.rateOverTime = rexy.IsThrusting ? smokeRate : 0f;
        Milestone();
        AudioManager.Instance.SetEngine(rexy.IsThrusting && GameManager.State == GameState.Playing);
    }

    public void Jump(Vector3 pos, TimingBar.Result result)
    {
        bool perfect = result == TimingBar.Result.Perfect;
        AudioManager.Instance.Play(Sfx.Jump);
        if (perfect) AudioManager.Instance.Play(Sfx.Perfect);
        Burst(pos, perfect ? Palette.Yellow : Palette.Cream);
        Pop(perfect ? "PERFECT!" : result == TimingBar.Result.Good ? "GOOD" : "WEAK...", pos, perfect ? Palette.Yellow : Palette.Cream);
        if (perfect) cam.Shake(jumpShake);
    }

    public void Fruit(Vector3 pos, Color colour, bool combo)
    {
        AudioManager.Instance.Play(combo ? Sfx.Combo : Sfx.Fruit);
        Burst(pos, colour);
        Pop(combo ? "COMBO BLAST!" : "+FUEL", pos, combo ? Palette.Yellow : Palette.Cream);
        if (combo) cam.Shake(comboShake);
    }

    public void Coin(Vector3 pos)
    {
        AudioManager.Instance.Play(Sfx.Coin);
        Burst(pos, Palette.Yellow);
    }

    public void Ring(Vector3 pos)
    {
        AudioManager.Instance.Play(Sfx.Updraft);
        Burst(pos, Palette.Teal);
        Pop("BOOST!", pos, Palette.Teal);
    }

    public void Power(Vector3 pos, string text, Color colour)
    {
        AudioManager.Instance.Play(Sfx.Star);
        AudioManager.Instance.Play(Sfx.Updraft);
        Burst(pos, colour);
        Pop(text, pos, colour);
        cam.Shake(jumpShake);
    }

    public void Block(Vector3 pos)
    {
        AudioManager.Instance.Play(Sfx.Hit);
        Burst(pos, Palette.Teal);
        Pop("BLOCKED!", pos, Palette.Teal);
        cam.Shake(jumpShake);
    }

    public void CloseCall(Vector3 pos, int coins)
    {
        AudioManager.Instance.Play(Sfx.Star);
        Burst(pos, Palette.Orange);
        Pop($"CLOSE CALL! +{coins}", pos, Palette.Orange);
    }

    // The old record once, and every 50 metres for the first time in a run.
    void Milestone()
    {
        if (record > 0f && rexy.MaxHeight > record)
        {
            record = 0f;
            AudioManager.Instance.Play(Sfx.Combo);
            Burst(rexy.transform.position, Palette.Teal);
            Pop("NEW RECORD!", rexy.transform.position + Vector3.up * 2f, Palette.Teal);
        }
        if (rexy.MaxHeight < nextMilestone) return;
        AudioManager.Instance.Play(Sfx.Perfect);
        Pop($"{nextMilestone} m!", rexy.transform.position + Vector3.up * 2f, Palette.Orange);
        nextMilestone += MilestoneStep;
    }

    public void Hit(Vector3 pos, Hazard.Kind kind)
    {
        AudioManager.Instance.Play(kind == Hazard.Kind.RainCloud ? Sfx.Splash : kind == Hazard.Kind.Meteor ? Sfx.Boom : Sfx.Hit);
        Burst(pos, kind == Hazard.Kind.RainCloud ? Palette.Teal : Palette.Red);
        Pop(kind == Hazard.Kind.RainCloud ? "SPLASH!" : "OUCH!", pos, Palette.Red);
        cam.Shake(hitShake);
        StartCoroutine(Freeze());
    }

    public void Wind(Vector3 pos)
    {
        AudioManager.Instance.Play(Sfx.Updraft);
        Pop("WHOOSH!", pos, Palette.Teal);
        cam.Shake(jumpShake);
    }

    public void RunEnd(Vector3 pos, bool won)
    {
        AudioManager.Instance.Play(won ? Sfx.Win : Sfx.Land);
        if (won)
        {
            confetti.transform.position = pos + new Vector3(6f, 9f, 0f);
            confetti.Play();
        }
        else Burst(pos + Vector3.down, Palette.Tan);
        cam.Shake(hitShake);
    }

    void Burst(Vector3 pos, Color colour) =>
        burst.Emit(new ParticleSystem.EmitParams { position = pos, startColor = colour, applyShapeToPosition = true }, burstCount);

    // Skipped if the game is paused, so it can never un-pause it.
    IEnumerator Freeze()
    {
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(freezeTime);
        if (GameManager.State != GameState.Paused) Time.timeScale = 1f;
    }

    // Two texts at almost the same moment would cover each other, so the second one starts above the first.
    void Pop(string text, Vector3 pos, Color colour)
    {
        const float Gap = 1.6f;
        float lastIsAt = lastPopOffset + (Time.time - lastPopTime) * popRiseSpeed;
        lastPopOffset = lastIsAt < Gap ? lastIsAt + Gap : 0f;
        lastPopTime = Time.time;
        StartCoroutine(PopRoutine(text, pos + Vector3.up * (2f + lastPopOffset), colour));
    }

    // Text that jumps out, floats up and fades. The text objects are pooled.
    IEnumerator PopRoutine(string text, Vector3 pos, Color colour)
    {
        var tm = pops.Find(p => !p.gameObject.activeSelf);
        if (tm == null) pops.Add(tm = Instantiate(popPrefab, transform));
        tm.gameObject.SetActive(true);
        tm.text = text;

        for (float t = 0f; t < popTime; t += Time.deltaTime)
        {
            // Moves forward with Rexy while he flies, so the player has time to read it.
            float forward = rexy.Current == RexyController.State.Flying ? rexy.Config.runSpeed : 0f;
            pos += new Vector3(forward, popRiseSpeed, 0f) * Time.deltaTime;
            tm.transform.position = pos;
            tm.transform.localScale = Vector3.one * Mathf.Min(1f, t * 9f);
            colour.a = Mathf.Clamp01((popTime - t) * 4f);
            tm.color = colour;
            yield return null;
        }
        tm.gameObject.SetActive(false);
    }
}
