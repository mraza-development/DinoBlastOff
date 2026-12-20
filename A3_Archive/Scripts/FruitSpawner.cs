using System.Collections.Generic;
using UnityEngine;

// Places fruit and rain clouds just off-screen ahead of Rexy, and re-uses them (object pool).
public class FruitSpawner : MonoBehaviour
{
    const float PathGuess = 0.6f;          // Rexy rarely keeps his speed, so predict 60% of it

    public RexyController rexy;
    public LevelConfig level;
    public Fruit fruitPrefab;
    public Cloud cloudPrefab;

    readonly List<Fruit> fruits = new List<Fruit>();
    readonly List<Cloud> clouds = new List<Cloud>();
    float nextSpawnX;                      // starts at 0, so the first fruit appears as soon as Rexy jumps

    void Update()
    {
        if (rexy.Current != RexyController.State.Flying) return;
        float x = rexy.transform.position.x;

        if (x >= nextSpawnX)
        {
            nextSpawnX = x + level.fruitSpacing;
            SpawnGroup(x + level.spawnAhead);
        }
        HideBehind(fruits, x);
        HideBehind(clouds, x);
    }

    void SpawnGroup(float x)
    {
        // Aim at the height Rexy will probably have when he gets there.
        float seconds = level.spawnAhead / rexy.cfg.runSpeed;
        float y = rexy.transform.position.y + rexy.Velocity.y * seconds * PathGuess;
        y = Mathf.Max(level.minSpawnHeight, y + Random.Range(-level.heightSpread, level.heightSpread));

        int colour = Random.Range(0, level.fruitColours.Length);
        SpawnFruit(new Vector3(x, y, 0f), colour);

        if (Random.value < level.twinChance)
            SpawnFruit(new Vector3(x, y + level.twinGap, 0f), (colour + 1) % level.fruitColours.Length);

        // Halfway to the next group, so a cloud never covers a fruit.
        if (y > level.cloudStartHeight && Random.value < level.cloudChance)
        {
            var cloud = GetFree(clouds, cloudPrefab);
            cloud.transform.position = new Vector3(x + level.fruitSpacing / 2f, y + Random.Range(-level.heightSpread, level.heightSpread), 0f);
            cloud.gameObject.SetActive(true);
        }
    }

    void SpawnFruit(Vector3 pos, int colour)
    {
        var fruit = GetFree(fruits, fruitPrefab);
        fruit.transform.position = pos;
        fruit.Init(rexy, colour, level.fruitColours[colour]);
        fruit.gameObject.SetActive(true);
    }

    // Re-use a hidden object, or make a new one if all are in use.
    T GetFree<T>(List<T> pool, T prefab) where T : Component
    {
        foreach (var item in pool)
            if (!item.gameObject.activeSelf) return item;
        var created = Instantiate(prefab, transform);
        pool.Add(created);
        return created;
    }

    void HideBehind<T>(List<T> pool, float rexyX) where T : Component
    {
        foreach (var item in pool)
            if (item.gameObject.activeSelf && item.transform.position.x < rexyX - level.despawnBehind)
                item.gameObject.SetActive(false);
    }
}
