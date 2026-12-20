using System;
using UnityEngine;

// One asset per level: the goal, the stars, what spawns and how the world looks.
[CreateAssetMenu(menuName = "Dino Blast-Off/Level Config")]
public class LevelConfig : ScriptableObject
{
    [Serializable]
    public struct HazardRule
    {
        public Hazard prefab;
        public float startHeight;          // none below this, so the player can warm up
        [Range(0f, 1f)] public float chance;
    }

    public string levelName = "Jungle Jump";
    public string hint = "Catch fruit to refuel!";
    public float goalHeight = 100f;

    [Header("Rewards")]
    public int coinsForStar = 10;          // second star: pick up this many coins
    public int winBonus = 50;

    [Header("Spawning")]
    public float spacing = 9f;             // metres flown between spawn groups
    public float spacingGrowth = 1.05f;    // every gap is this much longer than the last: no endless drifting
    public float heightSpread = 4f;        // random height around Rexy's predicted path
    [Range(0f, 1f)] public float twinChance = 0.5f;   // two fruits at once: pick one for the combo
    public float twinGap = 6f;
    [Range(0f, 1f)] public float coinChance = 0.6f;
    [Range(0f, 1f)] public float ringChance;          // boost rings
    [Range(0f, 1f)] public float powerChance = 0.08f; // shield bubbles and turbo stars
    public HazardRule[] hazards = new HazardRule[0];
    public float spawnAhead = 30f;         // just outside the right edge of the screen
    public float despawnBehind = 28f;
    public float minSpawnHeight = 3f;

    [Header("Look")]
    public Color skyTop = new Color(0.2f, 0.55f, 0.85f);
    public Color skyBottom = new Color(0.75f, 0.92f, 1f);
    public Color ground = new Color(0.5f, 0.72f, 0.25f);
    public Color mountains = new Color(0.45f, 0.65f, 0.6f);
    public Color clouds = Color.white;
    public Color sun = new Color(1f, 0.95f, 0.86f);
    public GameObject[] decor = new GameObject[0];
    public GameObject[] animals = new GameObject[0];  // dinosaurs walking in the background
    public float seaStart;                 // metres behind the road, 0 = no sea
    public bool volcano;
    public bool climaxMusic;
}
