using UnityEngine;

// Things to dodge. Rain clouds hang still, pterodactyls fly up and down, meteors fall.
// Whirlwinds do not hit: while Rexy is inside one, its wind keeps pulling him down.
public class Hazard : MonoBehaviour
{
    public enum Kind { RainCloud, Pterodactyl, Meteor, Whirlwind }

    public Kind kind;
    public Vector2 speed;                  // steady movement in m/s
    public float waveHeight, waveSpeed;    // up-and-down flying
    public float spinSpeed;
    public Transform[] wings = new Transform[0];
    public float spawnHeightOffset;        // meteors start above the screen

    [Header("Whirlwind")]
    public float windPull;                 // downward acceleration inside, in m/s²; 0 = a normal hazard that hits
    public Transform twirl;                // the part that spins around the upright axis
    public float twirlSpeed;

    RexyController rexy;
    float baseY, age;

    bool IsWind => windPull > 0f;

    public void Init(RexyController target)
    {
        rexy = target;
        baseY = transform.position.y;
        age = 0f;
    }

    void Update()
    {
        age += Time.deltaTime;
        baseY += speed.y * Time.deltaTime;
        transform.position = new Vector3(transform.position.x + speed.x * Time.deltaTime,
                                         baseY + Mathf.Sin(age * waveSpeed) * waveHeight, 0f);
        if (spinSpeed != 0f) transform.Rotate(0f, 0f, spinSpeed * Time.deltaTime);
        if (twirl != null) twirl.Rotate(0f, twirlSpeed * Time.deltaTime, 0f, Space.Self);

        // The two wings flap in opposite directions.
        for (int i = 0; i < wings.Length; i++)
            wings[i].localRotation = Quaternion.Euler(Mathf.Sin(age * 9f) * 35f * (i == 0 ? 1f : -1f), 0f, 0f);
    }

    bool IsFlyingRexy(Collider other) => other.gameObject == rexy.gameObject && rexy.Current == RexyController.State.Flying;

    void OnTriggerEnter(Collider other)
    {
        if (!IsFlyingRexy(other)) return;
        if (IsWind)
        {
            rexy.EnterWind();
            return;                        // a whirlwind stays where it is
        }
        if (rexy.IsSafe) return;
        rexy.Hit(kind);
        gameObject.SetActive(false);       // back to the spawner's pool
    }

    // Runs every physics step while Rexy is inside the trigger.
    void OnTriggerStay(Collider other)
    {
        if (IsWind && IsFlyingRexy(other)) rexy.PushedByWind(windPull);
    }
}
