using System.Collections.Generic;
using UnityEngine;

// Places pickups and hazards just off-screen ahead of Rexy, and re-uses them (object pool).
public class Spawner : MonoBehaviour
{
    const float PathGuess = 0.6f;          // Rexy rarely keeps his speed, so predict 60% of it
    const float CoinGap = 1.6f;
    const int CoinsInArc = 5;

    public RexyController rexy;
    public Pickup[] fruitPrefabs;
    public Pickup coinPrefab, ringPrefab;
    public Pickup[] powerPrefabs;

    readonly Dictionary<Component, List<Component>> pools = new Dictionary<Component, List<Component>>();
    LevelConfig level;
    float gap;                             // metres to the next group, grows during the run
    float nextSpawnX;                      // starts at 0, so the first fruit appears as soon as Rexy jumps

    public void BeginRun(LevelConfig runLevel)
    {
        level = runLevel;
        gap = level.spacing;
    }

    void Update()
    {
        if (level == null || rexy.Current != RexyController.State.Flying) return;
        float x = rexy.transform.position.x;

        if (x >= nextSpawnX)
        {
            SpawnGroup(x + level.spawnAhead);
            nextSpawnX = x + gap;
            gap *= level.spacingGrowth;
        }
        foreach (var pool in pools.Values)
            foreach (var item in pool)
                if (item.gameObject.activeSelf && item.transform.position.x < x - level.despawnBehind)
                    item.gameObject.SetActive(false);
    }

    void SpawnGroup(float x)
    {
        // Aim at the height Rexy will probably have when he gets there.
        float seconds = level.spawnAhead / rexy.Config.runSpeed;
        float y = rexy.transform.position.y + rexy.Velocity.y * seconds * PathGuess;
        y = Mathf.Max(level.minSpawnHeight, y + Random.Range(-level.heightSpread, level.heightSpread));

        int fruit = Random.Range(0, fruitPrefabs.Length);
        SpawnPickup(fruitPrefabs[fruit], x, y);
        if (Random.value < level.twinChance)
            SpawnPickup(fruitPrefabs[(fruit + 1) % fruitPrefabs.Length], x, y + level.twinGap);

        // Everything else goes halfway to the next fruit, so nothing overlaps.
        float middle = x + gap / 2f;
        if (Random.value < level.powerChance) SpawnPickup(powerPrefabs[Random.Range(0, powerPrefabs.Length)], middle, y);
        else if (Random.value < level.ringChance) SpawnPickup(ringPrefab, middle, y + Random.Range(-2f, 2f));
        else if (TrySpawnHazard(middle, y)) return;
        else if (Random.value < level.coinChance) SpawnCoinArc(middle, y);
    }

    bool TrySpawnHazard(float x, float y)
    {
        foreach (var rule in level.hazards)
        {
            if (y < rule.startHeight || Random.value > rule.chance) continue;
            var hazard = GetFree(rule.prefab);
            hazard.transform.position = new Vector3(x, y + Random.Range(-level.heightSpread, level.heightSpread) + hazard.spawnHeightOffset, 0f);
            hazard.Init(rexy);
            hazard.gameObject.SetActive(true);
            return true;
        }
        return false;
    }

    void SpawnCoinArc(float x, float y)
    {
        for (int i = 0; i < CoinsInArc; i++)
        {
            float t = i / (CoinsInArc - 1f);                       // 0 at the first coin, 1 at the last
            SpawnPickup(coinPrefab, x + (t - 0.5f) * CoinGap * CoinsInArc, y + Mathf.Sin(t * Mathf.PI) * 2f);
        }
    }

    void SpawnPickup(Pickup prefab, float x, float y)
    {
        var pickup = GetFree(prefab);
        pickup.transform.position = new Vector3(x, y, 0f);
        pickup.Init(rexy);
        pickup.gameObject.SetActive(true);
    }

    // Re-use a hidden object, or make a new one if all are in use.
    T GetFree<T>(T prefab) where T : Component
    {
        if (!pools.TryGetValue(prefab, out var pool)) pools[prefab] = pool = new List<Component>();
        foreach (var item in pool)
            if (!item.gameObject.activeSelf) return (T)item;

        var created = Instantiate(prefab, transform);
        created.gameObject.SetActive(false);
        pool.Add(created);
        return created;
    }
}
