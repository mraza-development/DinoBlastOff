using System.Collections.Generic;
using UnityEngine;

// The scenery. Nothing here is endless: the same pieces move ahead of Rexy again and again.
public class World : MonoBehaviour
{
    static readonly int TopId = Shader.PropertyToID("_Top");
    static readonly int BottomId = Shader.PropertyToID("_Bottom");
    static readonly int StarsId = Shader.PropertyToID("_Stars");
    static readonly int SunId = Shader.PropertyToID("_Sun");
    static readonly int SeaId = Shader.PropertyToID("_SeaStart");
    static readonly int ScrollId = Shader.PropertyToID("_DinoScroll");

    const float NoSea = 1000f;

    public Transform view;                 // the camera
    public Transform ground, goal, volcano;
    public GameObject startArea;           // ramp and flags, hidden in the menu
    public Transform[] layers;             // hills and mountains, near to far; each repeats every layerRepeat metres
    public float[] layerParallax;          // 1 = never comes closer
    public float layerRepeat = 80f;
    public Light sun;
    public Material sky, groundMaterial, grassMaterial, cloudMaterial, islandMaterial;
    public Material[] layerMaterials;
    public GameObject cloudPrefab, grassPrefab;
    public GameObject[] skyPrefabs;        // floating islands and balloons
    public TMPro.TextMeshPro goalText;
    public Transform bestLine;             // hangs at the player's best height on this level
    public TMPro.TextMeshPro bestText;

    [Header("Scenery")]
    public int decorCount = 60;
    public int grassCount = 30;
    public int animalCount = 3;
    public float decorSpan = 150f;         // length of the strip of plants
    public int cloudCount = 18;
    public int skyCount = 7;
    public Vector2 cloudArea = new Vector2(150f, 90f);
    public float menuWalkSpeed = 2.4f;     // the world rolls past the walking dino in the menu
    public float lowestBest = 20f;         // no record line below this, or close under the goal
    public float spaceHeight = 260f;       // the sky is darkest here
    public Color spaceColour = new Color(0.07f, 0.06f, 0.2f);

    readonly List<Transform> decor = new List<Transform>();
    readonly List<Transform> floating = new List<Transform>();
    readonly List<Transform> animals = new List<Transform>();
    LevelConfig level;
    float scroll;

    // Shows the record line only when there is still a record to beat on the way to the goal.
    // Returns that record, or 0.
    public float ShowBest(float best)
    {
        bool show = best >= lowestBest && best < level.goalHeight - 6f;
        bestLine.gameObject.SetActive(show);
        bestLine.position = new Vector3(0f, best + 2f, 2f);
        bestText.text = $"YOUR BEST  {best:0} m";
        return show ? best : 0f;
    }

    public void Build(LevelConfig l)
    {
        level = l;
        bool sea = l.seaStart > 0f;
        groundMaterial.color = l.ground;
        groundMaterial.SetFloat(SeaId, sea ? l.seaStart : NoSea);
        grassMaterial.color = Color.Lerp(l.ground, Color.white, 0.12f);
        islandMaterial.color = l.ground;
        cloudMaterial.color = l.clouds;
        for (int i = 0; i < layers.Length; i++)
        {
            float far = i / (layers.Length - 1f);
            layerMaterials[i].color = Color.Lerp(Color.Lerp(l.ground, l.mountains, 0.25f + far), l.skyBottom, far * 0.25f);
            layers[i].gameObject.SetActive(!sea || i == layers.Length - 1);   // open water in front of the mountains
        }
        volcano.gameObject.SetActive(l.volcano);
        sun.color = l.sun;
        sky.SetColor(SunId, Color.Lerp(l.sun, Color.white, 0.3f));
        RenderSettings.fogColor = l.skyBottom;
        RenderSettings.ambientSkyColor = Color.Lerp(l.skyTop, Color.white, 0.4f);
        RenderSettings.ambientEquatorColor = Color.Lerp(l.skyBottom, Color.grey, 0.4f);
        RenderSettings.ambientGroundColor = l.ground * 0.6f;
        goal.position = new Vector3(0f, l.goalHeight + 2f, 2f);
        goalText.text = $"GOAL  {l.goalHeight:0} m";

        Random.InitState(l.levelName.Length * 31);   // same layout every time for this level
        float back = sea ? l.seaStart - 5f : 30f;
        for (int i = 0; i < decorCount; i++)
        {
            bool front = i % 7 == 0;       // a few small things in front of the road: the last two in the list
            int first = front ? l.decor.Length - 2 : 0;
            float z = front ? Random.Range(-8.5f, -7f) : Random.Range(6f, back);
            Place(l.decor[Random.Range(first, l.decor.Length)], i, decorCount, z, front ? 0.55f : Random.Range(0.8f, 1.4f), Random.Range(0f, 360f));
        }
        for (int i = 0; i < grassCount; i++)
            Place(grassPrefab, i, grassCount, i % 2 == 0 ? -5.5f : 6.5f, 1f, 0f);
        for (int i = 0; i < animalCount && l.animals.Length > 0; i++)
        {
            var animal = Place(l.animals[i % l.animals.Length], i, animalCount, sea ? 8f : 9f + i * 5f, 1f, i % 2 * 180f);
            animal.GetComponentInChildren<Animator>().Play("Walk", 0, Random.value);
            animals.Add(animal);
        }
        for (int i = 0; i < cloudCount; i++) Float(cloudPrefab, 12f, Random.Range(22f, 60f), Random.Range(0.8f, 2.2f));
        for (int i = 0; i < skyCount; i++) Float(skyPrefabs[i % skyPrefabs.Length], 32f, Random.Range(16f, 34f), Random.Range(0.8f, 1.3f));
        Random.InitState(System.Environment.TickCount);   // gameplay must stay random
    }

    // Puts piece number i of count somewhere along the strip.
    Transform Place(GameObject prefab, int i, int count, float z, float size, float turn)
    {
        var t = Instantiate(prefab, transform).transform;
        t.SetPositionAndRotation(new Vector3(-55f + (i + Random.value * 0.6f) * decorSpan / count, 0f, z), Quaternion.Euler(0f, turn, 0f));
        t.localScale *= size;
        decor.Add(t);
        return t;
    }

    void Float(GameObject prefab, float lowest, float z, float size)
    {
        var t = Instantiate(prefab, transform).transform;
        t.position = new Vector3(Random.Range(-60f, 90f), Random.Range(lowest, lowest + cloudArea.y), z);
        t.localScale *= size;
        floating.Add(t);
    }

    void LateUpdate()
    {
        if (level == null) return;
        Vector3 v = view.position;

        // In the menu Rexy walks on the spot and the world moves instead.
        float step = GameManager.State == GameState.Menu ? menuWalkSpeed * Time.deltaTime : 0f;
        scroll += step;
        startArea.SetActive(GameManager.State != GameState.Menu);
        Shader.SetGlobalFloat(ScrollId, scroll);
        foreach (var d in decor)
        {
            Vector3 p = d.position;
            p.x -= step;
            if (p.x < v.x - decorSpan * 0.4f) p.x += decorSpan;
            d.position = p;
        }
        foreach (var a in animals) a.position += a.right * (1.1f * Time.deltaTime);

        ground.position = new Vector3(v.x, ground.position.y, ground.position.z);
        goal.position = new Vector3(v.x, goal.position.y, goal.position.z);
        bestLine.position = new Vector3(v.x, bestLine.position.y, bestLine.position.z);
        volcano.position = new Vector3(v.x * 0.97f + 48f, volcano.position.y, volcano.position.z);
        for (int i = 0; i < layers.Length; i++)
        {
            Vector3 p = layers[i].position;
            p.x = v.x - Mathf.Repeat((v.x + scroll) * (1f - layerParallax[i]), layerRepeat);
            layers[i].position = p;
        }

        // Clouds and islands wrap around the camera in both directions, but never drop to the ground.
        for (int i = 0; i < floating.Count; i++)
        {
            float lowest = i < cloudCount ? 12f : 32f;
            Vector3 p = floating[i].position;
            p.x -= step * 0.3f;
            if (p.x < v.x - cloudArea.x / 2f) p.x += cloudArea.x;
            if (p.y < v.y - cloudArea.y / 2f) p.y += cloudArea.y;
            else if (p.y > v.y + cloudArea.y / 2f && p.y - cloudArea.y > lowest) p.y -= cloudArea.y;
            floating[i].position = p;
        }

        // The higher Rexy flies, the closer he gets to space.
        float t = Mathf.Clamp01(v.y / spaceHeight);
        sky.SetColor(TopId, Color.Lerp(level.skyTop, spaceColour, t));
        sky.SetColor(BottomId, Color.Lerp(level.skyBottom, level.skyTop, t * 0.8f));
        sky.SetFloat(StarsId, Mathf.Clamp01(t * 3f - 1.4f));
    }
}