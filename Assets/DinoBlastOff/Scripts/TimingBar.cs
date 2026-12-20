using UnityEngine;

// The run-up bar. The needle sweeps left and right; where it stops sets the jump power.
public class TimingBar : MonoBehaviour
{
    public enum Result { Weak, Good, Perfect }

    public float barWidth = 640f;
    public RectTransform goodZone, perfectZone, needle;

    RexyConfig cfg;
    float startTime;
    float needlePos;                       // -1 = left end, 0 = centre, 1 = right end

    public void Begin(RexyConfig config)
    {
        cfg = config;
        startTime = Time.time;
        SetWidth(goodZone, cfg.goodZone);
        SetWidth(perfectZone, cfg.perfectZone);
        MoveNeedle();
        gameObject.SetActive(true);
    }

    void Update() => MoveNeedle();

    void MoveNeedle()
    {
        // PingPong goes 0 -> 1 -> 0, so one full sweep is 2 units.
        needlePos = Mathf.PingPong((Time.time - startTime) * cfg.needleSpeed * 2f, 1f) * 2f - 1f;
        needle.anchoredPosition = new Vector2(needlePos * barWidth / 2f, 0f);
    }

    // Judges the needle where the player last saw it, then hides the bar.
    public Result Stop()
    {
        gameObject.SetActive(false);
        float fromCentre = Mathf.Abs(needlePos);
        if (fromCentre <= cfg.perfectZone) return Result.Perfect;
        return fromCentre <= cfg.goodZone ? Result.Good : Result.Weak;
    }

    void SetWidth(RectTransform zone, float fraction) =>
        zone.sizeDelta = new Vector2(barWidth * fraction, zone.sizeDelta.y);
}
