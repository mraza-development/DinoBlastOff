using System.Collections;
using UnityEngine;

// Turns the wheel so that a chosen slice stops under the pointer. The prize is already saved
// before the wheel moves (see Daily.Spin), so this is only the show.
public class SpinWheel : MonoBehaviour
{
    public RectTransform wheel, pointer;
    public int slices = 8;
    public int fullTurns = 6;
    public float seconds = 4.2f;
    public float pointerKick = 24f;        // degrees the pointer is pushed by every peg

    public bool Spinning { get; private set; }

    void OnDisable() => Spinning = false;

    // Slice 0 is at the top and the others follow clockwise, so slice n needs n steps of turning back.
    public IEnumerator Turn(int slice)
    {
        Spinning = true;
        float step = 360f / slices;
        float from = Mathf.Repeat(wheel.localEulerAngles.z, 360f);
        float to = slice * step + Random.Range(-0.36f, 0.36f) * step - 360f * fullTurns;
        int peg = Peg(from, step);
        float kick = 0f;

        for (float t = 0f; t < seconds; t += UiTime.Delta)
        {
            float left = 1f - t / seconds;
            float angle = Mathf.Lerp(to, from, left * left * left);   // fast first, then slower and slower
            wheel.localEulerAngles = new Vector3(0f, 0f, angle);

            if (Peg(angle, step) != peg)
            {
                peg = Peg(angle, step);
                kick = pointerKick;
                AudioManager.Instance.Play(Sfx.Click, 0.7f);
            }
            kick = Mathf.MoveTowards(kick, 0f, 220f * UiTime.Delta);
            pointer.localEulerAngles = new Vector3(0f, 0f, kick);
            yield return null;
        }
        wheel.localEulerAngles = new Vector3(0f, 0f, to);
        pointer.localEulerAngles = Vector3.zero;
        Spinning = false;
    }

    // Pegs sit between the slices. The number changes each time one passes the pointer.
    static int Peg(float angle, float step) => Mathf.FloorToInt(angle / step + 0.5f);
}