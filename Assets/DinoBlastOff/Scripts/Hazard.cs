using UnityEngine;

// Things to dodge. Rain clouds hang still, pterodactyls fly up and down, meteors fall.
public class Hazard : MonoBehaviour
{
    public enum Kind { RainCloud, Pterodactyl, Meteor }

    public Kind kind;
    public Vector2 speed;                  // steady movement in m/s
    public float waveHeight, waveSpeed;    // up-and-down flying
    public float spinSpeed;
    public Transform[] wings = new Transform[0];
    public float spawnHeightOffset;        // meteors start above the screen

    RexyController rexy;
    float baseY, age;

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

        // The two wings flap in opposite directions.
        for (int i = 0; i < wings.Length; i++)
            wings[i].localRotation = Quaternion.Euler(Mathf.Sin(age * 9f) * 35f * (i == 0 ? 1f : -1f), 0f, 0f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject != rexy.gameObject || rexy.Current != RexyController.State.Flying || rexy.IsSafe) return;
        rexy.Hit(kind);
        gameObject.SetActive(false);       // back to the spawner's pool
    }
}
