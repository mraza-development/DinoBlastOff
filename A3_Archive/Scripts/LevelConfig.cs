using UnityEngine;

// One asset per level: the goal and what spawns on the way up.
[CreateAssetMenu(menuName = "Dino Blast-Off/Level Config")]
public class LevelConfig : ScriptableObject
{
    public string levelName = "Jungle Jump";
    public float goalHeight = 100f;        // metres Rexy must reach to win

    [Header("Fruit")]
    public Color[] fruitColours =
    {
        new Color(0.93f, 0.2f, 0.2f),      // apple
        new Color(1f, 0.82f, 0.1f),        // banana
        new Color(0.6f, 0.25f, 0.8f)       // grape
    };
    public float fruitSpacing = 9f;        // metres flown between spawns
    public float heightSpread = 4f;        // random height around Rexy's predicted path
    [Range(0f, 1f)] public float twinChance = 0.5f;  // two colours at once: pick one for the combo
    public float twinGap = 6f;             // metres between the two fruits

    [Header("Rain clouds")]
    public float cloudStartHeight = 25f;   // no clouds below this, so new players can learn
    [Range(0f, 1f)] public float cloudChance = 0.3f;

    [Header("Spawn window")]
    public float spawnAhead = 28f;         // just outside the right edge of the screen
    public float despawnBehind = 25f;
    public float minSpawnHeight = 3f;
}
