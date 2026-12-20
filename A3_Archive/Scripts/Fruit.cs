using UnityEngine;

// A coloured fruit. Gives fuel, and drifts towards Rexy when he is close (magnet).
public class Fruit : MonoBehaviour
{
    RexyController rexy;
    int colourIndex;
    Color colour;

    public void Init(RexyController target, int index, Color c)
    {
        rexy = target;
        colourIndex = index;
        colour = c;
        GetComponent<Renderer>().material.color = c;
    }

    void Update()
    {
        if (rexy == null || rexy.Current != RexyController.State.Flying) return;
        Vector3 target = rexy.transform.position;
        if (Vector3.Distance(transform.position, target) < rexy.cfg.magnetRadius)
            transform.position = Vector3.MoveTowards(transform.position, target, rexy.cfg.magnetSpeed * Time.deltaTime);
    }

    void OnTriggerEnter(Collider other)
    {
        if (rexy == null || other.gameObject != rexy.gameObject) return;
        rexy.EatFruit(colourIndex, colour);
        gameObject.SetActive(false);       // back to the spawner's pool
    }
}
