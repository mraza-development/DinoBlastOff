using UnityEngine;

// Fruit, coins, boost rings and power-ups. Fruit and coins drift to Rexy when he is close (magnet).
public class Pickup : MonoBehaviour
{
    public enum Kind { Fruit, Coin, Ring, Shield, Turbo }

    public Kind kind;
    public int fruitIndex;                 // which fruit this is, for combos
    public Color colour = Color.white;     // particle and combo-dot colour
    public float spinSpeed = 90f;
    public Transform visual;

    RexyController rexy;

    public void Init(RexyController target) => rexy = target;

    void Update()
    {
        visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);
        if (kind > Kind.Coin || rexy.Current != RexyController.State.Flying) return;

        Vector3 target = rexy.transform.position;
        if (Vector3.Distance(transform.position, target) < rexy.MagnetRadius)
            transform.position = Vector3.MoveTowards(transform.position, target, rexy.Config.magnetSpeed * Time.deltaTime);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.gameObject != rexy.gameObject || rexy.Current != RexyController.State.Flying) return;
        switch (kind)
        {
            case Kind.Fruit: rexy.EatFruit(fruitIndex, colour); break;
            case Kind.Coin: rexy.TakeCoin(); break;
            case Kind.Ring: rexy.UseRing(); break;
            case Kind.Shield: rexy.TakeShield(); break;
            case Kind.Turbo: rexy.StartTurbo(); break;
        }
        gameObject.SetActive(false);       // back to the spawner's pool
    }
}
