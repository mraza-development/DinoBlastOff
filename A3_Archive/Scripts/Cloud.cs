using UnityEngine;

// A rain cloud. Soaks the rocket pack: Rexy loses fuel and is knocked down.
public class Cloud : MonoBehaviour
{
    // The cloud is a stretched sphere, but a SphereCollider stays round and uses the widest side.
    // This smaller radius (x 5 scale = 1.5 m) keeps the hit area close to what the player sees.
    public float hitRadius = 0.3f;

    void Awake() => GetComponent<SphereCollider>().radius = hitRadius;

    void OnTriggerEnter(Collider other)
    {
        if (!other.TryGetComponent(out RexyController rexy)) return;
        rexy.HitCloud();
        gameObject.SetActive(false);       // back to the spawner's pool
    }
}
