using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Menu: Dino Blast-Off > Build A3 Greybox Scene
// Builds the whole greybox scene (level, Rexy, camera, HUD, timing bar, result panel),
// creates the ScriptableObject configs and prefabs, wires every reference and saves the scene.
public static class GreyboxBuilder
{
    const string Root = "Assets/DinoBlastOff";
    static Font font;
    static readonly Color Choco = new Color(0.29f, 0.16f, 0.15f);

    [MenuItem("Dino Blast-Off/Build A3 Greybox Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets", "DinoBlastOff");
        foreach (var f in new[] { "Data", "Prefabs", "Scenes", "Materials" })
            if (!AssetDatabase.IsValidFolder(Root + "/" + f)) AssetDatabase.CreateFolder(Root, f);

        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        var cfg = LoadOrCreate<RexyConfig>(Root + "/Data/RexyConfig.asset");
        var lvl = LoadOrCreate<LevelConfig>(Root + "/Data/Level1_JungleJump.asset");

        // ---------- materials ----------
        var mGround = Mat("Ground", new Color(0.49f, 0.78f, 0.29f));
        var mTrack = Mat("Track", new Color(0.6f, 0.36f, 0.2f));
        var mRexy = Mat("Rexy", new Color(0.37f, 0.75f, 0.23f));
        var mDark = Mat("Dark", Choco);
        var mPack = Mat("RocketPack", new Color(0.91f, 0.41f, 0.18f));
        var mCloudBg = Mat("CloudBg", Color.white);
        var mRain = Mat("RainCloud", new Color(0.52f, 0.58f, 0.66f));
        var mGoal = Mat("Goal", new Color(0.88f, 0.33f, 0.29f));
        var mLine = Mat("HeightLine", new Color(1f, 1f, 1f));
        var mLeaf = Mat("Leaf", new Color(0.53f, 0.67f, 0.15f));

        // ---------- level ----------
        Prim(PrimitiveType.Cube, "Ground", new Vector3(950f, -0.5f, 0f), new Vector3(2000f, 1f, 20f), mGround);
        Prim(PrimitiveType.Cube, "RunUpTrack", new Vector3(cfg.runUpLength / 2f, 0.03f, 0f), new Vector3(cfg.runUpLength + 4f, 0.06f, 3f), mTrack, false);
        var ramp = Prim(PrimitiveType.Cube, "Ramp (visual)", new Vector3(cfg.runUpLength + 1f, 0.5f, 1.6f), new Vector3(3f, 0.3f, 1f), mTrack, false);
        ramp.transform.rotation = Quaternion.Euler(0f, 0f, 25f);
        Prim(PrimitiveType.Cylinder, "Palm Trunk", new Vector3(-3f, 2f, 2f), new Vector3(0.5f, 2f, 0.5f), mTrack, false);
        Prim(PrimitiveType.Sphere, "Palm Leaves", new Vector3(-3f, 4.3f, 2f), new Vector3(3f, 1.2f, 3f), mLeaf, false);

        var deco = new GameObject("Background").transform;
        Random.InitState(7);
        for (int i = 0; i < 70; i++)
            Prim(PrimitiveType.Sphere, "Cloud", new Vector3(i * 28f + Random.Range(0f, 15f), Random.Range(6f, 130f), 15f),
                 new Vector3(8f, 4f, 1f), mCloudBg, false, deco);
        for (int h = 25; h <= 150; h += 25)
        {
            Prim(PrimitiveType.Cube, $"Line {h} m", new Vector3(950f, h + 1f, 8f), new Vector3(2000f, 0.15f, 0.1f), mLine, false, deco);
            for (int x = 0; x < 1600; x += 80) WorldLabel($"{h} m", new Vector3(x, h + 2f, 8f), 0.25f, Color.white, deco);
        }

        var goal = Prim(PrimitiveType.Cube, "GoalLine", new Vector3(0f, lvl.goalHeight + 1f, 0f), new Vector3(60f, 0.4f, 0.4f), mGoal, false);
        WorldLabel("GOAL", new Vector3(0f, lvl.goalHeight + 2.5f, 0f), 0.4f, mGoal.color, goal.transform).transform.localScale =
            new Vector3(1f / 60f, 1f / 0.4f, 1f / 0.4f);

        // ---------- Rexy (greybox capsule) ----------
        var rexy = Prim(PrimitiveType.Capsule, "Rexy", new Vector3(0f, 1f, 0f), Vector3.one, mRexy);
        Prim(PrimitiveType.Cube, "Head", new Vector3(0.45f, 1.6f, 0f), new Vector3(0.9f, 0.5f, 0.6f), mRexy, false, rexy.transform);
        Prim(PrimitiveType.Sphere, "Eye", new Vector3(0.7f, 1.75f, -0.32f), Vector3.one * 0.15f, mDark, false, rexy.transform);
        Prim(PrimitiveType.Cube, "RocketPack", new Vector3(-0.55f, 1.2f, 0f), new Vector3(0.4f, 0.9f, 0.5f), mPack, false, rexy.transform);
        var rb = rexy.AddComponent<Rigidbody>();
        rb.mass = 1f;
        var ctrl = rexy.AddComponent<RexyController>();
        ctrl.cfg = cfg; ctrl.level = lvl;

        // ---------- prefabs ----------
        var fg = Prim(PrimitiveType.Sphere, "Fruit", Vector3.zero, Vector3.one * 1.3f, Mat("Fruit", Color.white));
        fg.GetComponent<Collider>().isTrigger = true;
        fg.AddComponent<Fruit>();
        var fruitPrefab = PrefabUtility.SaveAsPrefabAsset(fg, Root + "/Prefabs/Fruit.prefab").GetComponent<Fruit>();
        Object.DestroyImmediate(fg);

        var cg = Prim(PrimitiveType.Sphere, "RainCloud", Vector3.zero, new Vector3(5f, 2.5f, 1.5f), mRain);
        cg.GetComponent<Collider>().isTrigger = true;
        cg.AddComponent<Cloud>();
        var cloudPrefab = PrefabUtility.SaveAsPrefabAsset(cg, Root + "/Prefabs/RainCloud.prefab").GetComponent<Cloud>();
        Object.DestroyImmediate(cg);

        var spawner = new GameObject("FruitSpawner").AddComponent<FruitSpawner>();
        spawner.rexy = ctrl; spawner.level = lvl; spawner.fruitPrefab = fruitPrefab; spawner.cloudPrefab = cloudPrefab;

        new GameObject("Juice").AddComponent<Juice>();

        // ---------- camera ----------
        var cam = Camera.main;
        cam.transform.position = new Vector3(6f, 4f, -22f);
        cam.transform.rotation = Quaternion.identity;
        cam.fieldOfView = 50f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.5f, 0.8f, 0.95f);
        cam.farClipPlane = 300f;
        var follow = cam.gameObject.AddComponent<CameraFollow>();
        follow.target = rexy.transform;

        // ---------- UI ----------
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var canvas = canvasGo.transform;

        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif

        // HUD
        var hud = canvasGo.AddComponent<HUD>();
        hud.rexy = ctrl;
        var fuelBg = UI("FuelBar", canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(520f, 56f), Choco);
        var fill = UI("Fill", fuelBg, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, hud.fuelColour);
        fill.offsetMin = new Vector2(6f, 6f); fill.offsetMax = new Vector2(-6f, -6f);
        hud.fuelFill = fill; hud.fuelFillImage = fill.GetComponent<Image>();
        Label("FuelLabel", fuelBg, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(520f, 56f), 30, TextAnchor.MiddleCenter, "FUEL", Color.white);
        hud.comboDots = new Image[3];
        for (int i = 0; i < 3; i++)
            hud.comboDots[i] = UI("ComboDot" + i, canvas, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(40f + i * 56f, -112f), new Vector2(44f, 44f), new Color(1f, 1f, 1f, 0.25f)).GetComponent<Image>();
        Label("ComboLabel", canvas, new Vector2(0f, 1f), new Vector2(320f, -134f), new Vector2(200f, 50f), 28, TextAnchor.MiddleLeft, "COMBO", Color.white);
        hud.heightText = Label("HeightText", canvas, new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(900f, 80f), 56, TextAnchor.MiddleCenter, "0 m", Color.white);
        hud.bestText = Label("BestText", canvas, new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(900f, 50f), 30, TextAnchor.MiddleCenter, "Best", Color.white);
        hud.statusText = Label("StatusText", canvas, new Vector2(0.5f, 0f), new Vector2(0f, 60f), new Vector2(1400f, 60f), 36, TextAnchor.MiddleCenter, "", Color.white);

        // Timing bar
        var bar = UI("TimingBar", canvas, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(600f, 60f), new Color(0.88f, 0.33f, 0.29f));
        var tb = bar.gameObject.AddComponent<TimingBar>();
        tb.barWidth = 600f;
        tb.goodZone = UI("GoodZone", bar, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(100f, 60f), new Color(1f, 0.78f, 0.18f));
        tb.perfectZone = UI("PerfectZone", bar, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(40f, 60f), new Color(0.53f, 0.67f, 0.15f));
        tb.needle = UI("Needle", bar, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(12f, 100f), Color.white);
        Label("BarLabel", bar, new Vector2(0.5f, 0.5f), new Vector2(0f, 75f), new Vector2(600f, 50f), 32, TextAnchor.MiddleCenter, "LAUNCH POWER", Color.white);
        ctrl.timingBar = tb;

        // Result panel
        var dim = UI("ResultPanel", canvas, Vector2.zero, Vector2.one, Vector2.one * 0.5f, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f));
        var panel = UI("Panel", dim, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(900f, 560f), new Color(0.97f, 0.89f, 0.75f));
        var gm = new GameObject("GameManager").AddComponent<GameManager>();
        gm.rexy = ctrl; gm.level = lvl; gm.goalLine = goal.transform; gm.resultPanel = dim.gameObject;
        gm.resultTitle = Label("Title", panel, Vector2.one * 0.5f, new Vector2(0f, 190f), new Vector2(860f, 100f), 80, TextAnchor.MiddleCenter, "YOU DID IT!", new Color(0.91f, 0.41f, 0.18f));
        gm.resultBody = Label("Body", panel, Vector2.one * 0.5f, new Vector2(0f, 10f), new Vector2(820f, 260f), 40, TextAnchor.MiddleCenter, "", Choco);
        var btn = UI("RestartButton", panel, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0f, -200f), new Vector2(420f, 110f), new Color(0.53f, 0.67f, 0.15f));
        gm.restartButton = btn.gameObject.AddComponent<Button>();
        Label("Text", btn, Vector2.one * 0.5f, Vector2.zero, new Vector2(420f, 110f), 48, TextAnchor.MiddleCenter, "RESTART  (R)", Color.white);

        // ---------- save ----------
        string path = Root + "/Scenes/A3_Greybox.unity";
        EditorSceneManager.SaveScene(scene, path);
        var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        list.RemoveAll(s => s.path == path);
        list.Insert(0, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = list.ToArray();
        AssetDatabase.SaveAssets();
        Debug.Log("Dino Blast-Off greybox built: " + path + ". Press Play!");
    }

    // ---------- helpers ----------
    static T LoadOrCreate<T>(string p) where T : ScriptableObject
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(p);
        if (a == null) { a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, p); }
        return a;
    }

    static Material Mat(string name, Color c)
    {
        string p = $"{Root}/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, p);
        }
        m.color = c;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Prim(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Material m, bool keepCollider = true, Transform parent = null)
    {
        var g = GameObject.CreatePrimitive(t);
        g.name = name;
        if (parent != null) g.transform.SetParent(parent, true);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    static GameObject WorldLabel(string text, Vector3 pos, float size, Color c, Transform parent)
    {
        var g = new GameObject("Label " + text);
        g.transform.SetParent(parent, true);
        g.transform.position = pos;
        var tm = g.AddComponent<TextMesh>();
        tm.font = font; tm.text = text; tm.fontSize = 48; tm.characterSize = size; tm.color = c;
        tm.anchor = TextAnchor.MiddleCenter; tm.fontStyle = FontStyle.Bold;
        g.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        return g;
    }

    static RectTransform UI(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color? col)
    {
        var g = new GameObject(name, typeof(RectTransform));
        g.transform.SetParent(parent, false);
        var r = (RectTransform)g.transform;
        r.anchorMin = aMin; r.anchorMax = aMax; r.pivot = pivot;
        r.anchoredPosition = pos; r.sizeDelta = size;
        if (col.HasValue) g.AddComponent<Image>().color = col.Value;
        return r;
    }

    static Text Label(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align, string txt, Color col)
    {
        var r = UI(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), pos, size, null);
        var t = r.gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = fontSize; t.alignment = align; t.text = txt; t.color = col;
        t.fontStyle = FontStyle.Bold; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
        var o = r.gameObject.AddComponent<Outline>();
        o.effectColor = Choco; o.effectDistance = new Vector2(2f, -2f);
        return t;
    }
}
