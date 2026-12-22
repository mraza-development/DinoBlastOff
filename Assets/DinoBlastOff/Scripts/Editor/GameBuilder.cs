using System.Linq;
using TMPro;
using Unity.Cinemachine;
using Unity.Cinemachine.TargetTracking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Editor tool, part 2. Menu: Dino Blast-Off > Build Game Scene
// Builds the world, Rexy and every UI screen, connects them and saves the scene.
public static class GameBuilder
{
    const string Root = AssetBuilder.Root;
    static readonly Vector2 Mid = Vector2.one * 0.5f;
    static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = Vector2.one, Top = new Vector2(0.5f, 1f), Bottom = new Vector2(0.5f, 0f);

    [MenuItem("Dino Blast-Off/Build Game Scene")]
    public static void Build()
    {
        if (EditorSceneManager.GetActiveScene().isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var catalog = AssetBuilder.BuildAll();

        var rexy = MakeRexy(catalog, out var visual, out var flame, out var smoke);
        var cam = MakeCamera(rexy);
        var world = MakeWorld(Camera.main.transform);
        var spawner = new GameObject("Spawner").AddComponent<Spawner>();
        spawner.rexy = rexy;
        spawner.fruitPrefabs = new[] { "Apple", "Banana", "Grapes" }.Select(n => AssetBuilder.Prefabs[n].GetComponent<Pickup>()).ToArray();
        spawner.coinPrefab = AssetBuilder.Prefabs["Coin"].GetComponent<Pickup>();
        spawner.powerPrefabs = new[] { "ShieldPower", "TurboPower" }.Select(n => AssetBuilder.Prefabs[n].GetComponent<Pickup>()).ToArray();
        spawner.ringPrefab = AssetBuilder.Prefabs["BoostRing"].GetComponent<Pickup>();
        MakeJuice(rexy, cam, flame, smoke);
        MakeAudio();

        var game = new GameObject("GameManager").AddComponent<GameManager>();
        game.catalog = catalog; game.rexy = rexy; game.spawner = spawner; game.world = world; game.cam = cam;
        game.ui = MakeUI(game, catalog, rexy, spawner, visual);

        string path = Root + "/Scenes/DinoBlastOff.unity";
        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Dino Blast-Off built: " + path);
    }

    // ---------- Rexy ----------
    static RexyController MakeRexy(GameCatalog catalog, out RexyVisual visual, out ParticleSystem flame, out ParticleSystem smoke)
    {
        var go = new GameObject("Rexy");
        go.transform.position = new Vector3(0f, 1f, 0f);
        var capsule = go.AddComponent<CapsuleCollider>();
        capsule.height = 2f;
        capsule.radius = 0.7f;
        go.AddComponent<Rigidbody>().mass = 1f;
        var rexy = go.AddComponent<RexyController>();
        rexy.catalog = catalog;

        var look = new GameObject("Visual");
        look.transform.SetParent(go.transform, false);
        visual = look.AddComponent<RexyVisual>();
        visual.rexy = rexy;
        visual.catalog = catalog;
        var pack = new GameObject("RocketPack");
        pack.transform.SetParent(look.transform, false);
        visual.packHolder = pack.transform;
        visual.packTiers = new[]
        {
            Pack(pack, "Starter", 1, 1f, AssetBuilder.Toon("PackRed", Palette.Red, 0.035f, 0.6f)),
            Pack(pack, "Turbo", 2, 0.95f, AssetBuilder.Toon("PackTeal", Palette.Teal, 0.035f, 0.6f)),
            Pack(pack, "Golden", 3, 0.95f, AssetBuilder.Toon("PackGold", Palette.Yellow, 0.035f, 1f, Palette.Orange * 0.15f))
        };
        visual.wings = new GameObject("Wings").transform;
        visual.wings.SetParent(pack.transform, false);
        visual.wings.localPosition = new Vector3(0f, 0.25f, 0f);
        foreach (int side in new[] { -1, 1 })
            MeshTools.Object3D("Wing", visual.wings, MeshTools.Wing("GlideWing" + (side > 0 ? "L" : "R"), 3.2f, side), AssetBuilder.Toon("GlideWing", Palette.Orange, 0.035f), Vector3.zero, new Vector3(side * -14f, 0f, 0f), new Vector3(1.5f, 1f, 1f));
        visual.shield = AssetBuilder.Part(PrimitiveType.Sphere, look, AssetBuilder.Bubble("ShieldBubble", Palette.Teal), new Vector3(0.2f, 0.8f, 0f), Vector3.zero, 0f).transform;
        visual.dust = AssetBuilder.MakeParticles("Dust", go.transform, 0.6f, 1.6f, 1.1f, new Color(0.93f, 0.78f, 0.58f, 0.75f), 0f);
        visual.dust.transform.localPosition = new Vector3(-0.5f, -0.9f, -0.2f);
        flame = AssetBuilder.MakeParticles("Flame", pack.transform, 0.4f, 2f, 1.5f, new Color(1f, 0.6f, 0.12f), 0f);
        smoke = AssetBuilder.MakeParticles("Smoke", pack.transform, 1f, 0.8f, 1.4f, new Color(1f, 1f, 1f, 0.4f), 0f);
        flame.transform.localPosition = smoke.transform.localPosition = new Vector3(-1.5f, 0.35f, 0f);
        return rexy;
    }

    // Rockets side by side on the back. They lie along the spine with the nose a little up.
    static GameObject Pack(GameObject parent, string name, int rockets, float size, Material body)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent.transform, false);
        g.transform.localPosition = new Vector3(0f, 0.24f, 0f);
        g.transform.localRotation = Quaternion.Euler(0f, 0f, 10f);
        var jets = new GameObject("Jets").transform;
        jets.SetParent(g.transform, false);
        for (int i = 0; i < rockets; i++)
        {
            float side = i - (rockets - 1) / 2f;
            AssetBuilder.Rocket(g.transform, body, new Vector3(0f, -Mathf.Abs(side) * 0.16f, side * 0.72f), size, jets);
        }
        return g;
    }
    // ---------- camera, light, world ----------
    // The Main Camera gets a Cinemachine Brain. Three Cinemachine Cameras follow Rexy at
    // different distances, and CameraDirector picks the live one.
    static CameraDirector MakeCamera(RexyController rexy)
    {
        var cam = Camera.main;
        cam.fieldOfView = 45f;
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cam.transform.rotation = Quaternion.Euler(4f, 0f, 0f);

        var director = new GameObject("Cameras").AddComponent<CameraDirector>();
        director.rexy = rexy;
        director.brain = cam.GetComponent<CinemachineBrain>();
        if (director.brain == null) director.brain = ObjectFactory.AddComponent<CinemachineBrain>(cam.gameObject);
        director.brain.UpdateMethod = CinemachineBrain.UpdateMethods.LateUpdate;   // Rexy's Rigidbody is interpolated
        director.menuCam = FollowCamera("CM Menu", director.transform, rexy.transform, new Vector3(-2.2f, 1.6f, -7.5f), 0f);
        director.roadCam = FollowCamera("CM Road", director.transform, rexy.transform, new Vector3(3.5f, 2f, -13.5f), 0.3f);
        director.flyCam = FollowCamera("CM Fly", director.transform, rexy.transform, new Vector3(8f, 3f, -23f), 0.3f);

        director.impulse = ObjectFactory.AddComponent<CinemachineImpulseSource>(director.gameObject);
        var shake = director.impulse.ImpulseDefinition;
        shake.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform;     // felt the same everywhere
        shake.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Explosion; // sharp kick, then settles
        shake.ImpulseDuration = 0.4f;
        director.impulse.DefaultVelocity = new Vector3(0.3f, 0.55f, 0f);           // mostly up and down; a hit (0.8) peaks near 0.8 m
        return director;
    }

    // Follows the target at a fixed world offset. Only height is damped, so Rexy never slides
    // off the side of the screen. The listener lets this camera feel impulses (shake).
    static CinemachineCamera FollowCamera(string name, Transform parent, Transform target, Vector3 offset, float heightDamping)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.rotation = Quaternion.Euler(4f, 0f, 0f);
        var vcam = ObjectFactory.AddComponent<CinemachineCamera>(go);
        vcam.Follow = target;
        vcam.Lens.FieldOfView = 45f;
        vcam.Lens.NearClipPlane = 0.3f;
        vcam.Lens.FarClipPlane = 400f;
        var follow = ObjectFactory.AddComponent<CinemachineFollow>(go);
        follow.FollowOffset = offset;
        follow.TrackerSettings.BindingMode = BindingMode.WorldSpace;
        follow.TrackerSettings.PositionDamping = new Vector3(0f, heightDamping, 0f);
        ObjectFactory.AddComponent<CinemachineImpulseListener>(go);
        return vcam;
    }

    // Swaps the old hand-written CameraFollow in the saved scene for the Cinemachine set-up.
    [MenuItem("Dino Blast-Off/Setup Cinemachine Camera")]
    public static void SetupCinemachine()
    {
        string path = Root + "/Scenes/DinoBlastOff.unity";
        if (EditorSceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path);
        var old = Object.FindAnyObjectByType<CameraDirector>();
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var main = Camera.main.gameObject;
        GameObjectUtility.RemoveMonoBehavioursWithMissingScript(main);   // the deleted CameraFollow

        var rexy = Object.FindAnyObjectByType<RexyController>();
        var director = MakeCamera(rexy);
        Object.FindAnyObjectByType<GameManager>().cam = director;
        Object.FindAnyObjectByType<Juice>().cam = director;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        Debug.Log("Cinemachine camera set up");
    }

    static World MakeWorld(Transform view)
    {
        var world = new GameObject("World").AddComponent<World>();
        world.view = view;
        world.sky = AssetBuilder.LoadOrMake("Sky", "Dino Blast-Off/Gradient Sky");
        RenderSettings.skybox = world.sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 50f;
        RenderSettings.fogEndDistance = 230f;

        world.sun = Object.FindAnyObjectByType<Light>();
        world.sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        world.sun.intensity = 1f;
        world.sun.shadows = LightShadows.Soft;

        // The ground follows the camera. Its collider is one big flat box.
        world.groundMaterial = AssetBuilder.LoadOrMake("Ground", "Dino Blast-Off/Ground");
        world.ground = Box("Ground", world.transform, world.groundMaterial, new Vector3(0f, -0.5f, 70f), new Vector3(500f, 1f, 200f), true);
        MakeHills(world);
        world.startArea = new GameObject("StartArea");
        world.startArea.transform.SetParent(world.transform, false);
        MakeRamp(world.startArea.transform);
        world.grassMaterial = AssetBuilder.LoadOrMake("Grass", "Dino Blast-Off/Toon");
        world.grassPrefab = AssetBuilder.Prefabs["Grass"];
        world.islandMaterial = AssetBuilder.LoadOrMake("IslandTop", "Dino Blast-Off/Toon");
        world.skyPrefabs = new[] { AssetBuilder.Prefabs["Island"], AssetBuilder.Prefabs["Balloon"], AssetBuilder.Prefabs["Island"] };
        world.cloudMaterial = AssetBuilder.LoadOrMake("SkyCloud", "Dino Blast-Off/Toon");
        world.cloudPrefab = AssetBuilder.Prefabs["SkyCloud"];

        world.goal = new GameObject("Goal").transform;
        world.goal.SetParent(world.transform, false);
        var red = AssetBuilder.Toon("GoalRed", Palette.Red, 0f, 0f, Palette.Red * 0.3f);
        var white = AssetBuilder.Toon("GoalWhite", Palette.Cream, 0f, 0f, Palette.Cream * 0.3f);
        for (int i = 0; i < 40; i++) Box("Stripe", world.goal, i % 2 == 0 ? red : white, new Vector3(i * 2f - 40f, 0f, 0f), new Vector3(2f, 0.7f, 0.3f), false);
        world.goalText = WorldText("GoalText", world.goal, 14f);
        world.goalText.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        world.goalText.color = Palette.Yellow;
        MakeBestLine(world);

        // Post-processing: gentle glow and richer colour.
        string profilePath = Root + "/Art/Generated/GameLook.asset";
        AssetDatabase.DeleteAsset(profilePath);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, profilePath);
        var tone = profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.Neutral);
        var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.35f); bloom.threshold.Override(1.05f);
        var vignette = profile.Add<Vignette>(); vignette.intensity.Override(0.2f);
        var colour = profile.Add<ColorAdjustments>(); colour.saturation.Override(12f); colour.contrast.Override(6f); colour.postExposure.Override(0.1f);
        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        var volume = new GameObject("Look").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
        return world;
    }

    // A dashed line across the sky at the player's best height on this level. World.ShowBest moves it.
    static void MakeBestLine(World world)
    {
        world.bestLine = new GameObject("BestLine").transform;
        world.bestLine.SetParent(world.transform, false);
        var teal = AssetBuilder.Toon("BestLine", Palette.Teal, 0f, 0f, Palette.Teal * 0.4f);
        for (int i = 0; i < 27; i++) Box("Dash", world.bestLine, teal, new Vector3(i * 3f - 39f, 0f, 0f), new Vector3(1.6f, 0.28f, 0.2f), false);
        world.bestText = WorldText("BestText", world.bestLine, 9f);
        world.bestText.transform.localPosition = new Vector3(12f, 1.2f, 0f);     // clear of the height counter
        world.bestText.color = Palette.Teal;
    }

    // Three sliding layers: near hills, far hills and mountains. Plus one volcano for the last level.
    static void MakeHills(World world)
    {
        world.layers = new Transform[3];
        world.layerMaterials = new Material[3];
        world.layerParallax = new[] { 0.55f, 0.75f, 0.9f };
        for (int i = 0; i < 3; i++)
        {
            world.layers[i] = new GameObject("Layer" + i).transform;
            world.layers[i].SetParent(world.transform, false);
            world.layerMaterials[i] = AssetBuilder.Toon("Layer" + i, Color.grey);
        }
        MeshTools.Object3D("Hills", world.layers[0], MeshTools.Hills("HillsNear", world.layerRepeat, 8f, 12f, 2, 1), world.layerMaterials[0], new Vector3(0f, 0f, 44f), Vector3.zero, Vector3.one);
        MeshTools.Object3D("Hills", world.layers[1], MeshTools.Hills("HillsFar", world.layerRepeat, 17f, 16f, 3, 4), world.layerMaterials[1], new Vector3(0f, 0f, 70f), Vector3.zero, Vector3.one);
        var peak = MeshTools.Lathe("Peak", new Vector2(0f, 1f), new Vector2(0.25f, 0.74f), new Vector2(0.5f, 0.46f), new Vector2(0.78f, 0.2f), new Vector2(0.95f, 0.07f), new Vector2(1f, 0f));
        var snow = MeshTools.Lathe("PeakSnow", new Vector2(0.66f, 0.33f), new Vector2(0.8f, 0.21f), new Vector2(0.96f, 0.08f), new Vector2(1.02f, 0f));
        var white = AssetBuilder.Toon("Snow", new Color(0.96f, 0.97f, 1f));
        var up = new Vector3(0f, 0f, 90f);
        for (int r = -3; r < 4; r++)
            for (int i = 0; i < 4; i++)
            {
                var size = new Vector3(22f + i * 13 % 5 * 5f, 17f + i * 7 % 4 * 4f, 17f);
                var at = new Vector3(r * world.layerRepeat + i * 20f + i % 2 * 5f, -1f, 112f + i % 2 * 14f);
                MeshTools.Object3D("Peak", world.layers[2], peak, world.layerMaterials[2], at, up, size);
                if (size.x > 30f) MeshTools.Object3D("Snow", world.layers[2], snow, white, at, up, size);
            }

        world.volcano = new GameObject("Volcano").transform;
        world.volcano.SetParent(world.transform, false);
        world.volcano.position = new Vector3(48f, -2f, 95f);
        MeshTools.Object3D("Cone", world.volcano, MeshTools.Lathe("VolcanoCone", new Vector2(0f, 30f), new Vector2(10f, 20f), new Vector2(24f, 11f), new Vector2(36f, 7f), new Vector2(36f, 5f), new Vector2(33f, 0f)), AssetBuilder.Toon("VolcanoRock", AssetBuilder.Hex("6A3C54")), Vector3.zero, up, Vector3.one);
        MeshTools.Object3D("Lava", world.volcano, MeshTools.Lathe("VolcanoLava", new Vector2(28f, 9.4f), new Vector2(31f, 8.7f), new Vector2(36.3f, 7.2f), new Vector2(36.3f, 0f)), AssetBuilder.Toon("Lava", Palette.Orange, 0f, 0f, new Color(1f, 0.35f, 0.05f)), Vector3.zero, up, Vector3.one);
        var smoke = AssetBuilder.MakeParticles("Smoke", world.volcano, 7f, 4f, 14f, new Color(0.35f, 0.22f, 0.32f, 0.5f), 3f);
        smoke.transform.localPosition = Vector3.up * 37f;
        var main = smoke.main; main.gravityModifier = -0.06f; main.prewarm = true;
    }

    // Wooden launch ramp, start line and flags along the road.
    static void MakeRamp(Transform parent)
    {
        var wood = AssetBuilder.Toon("Wood", AssetBuilder.Hex("C98A4B"), 0.04f);
        var dark = AssetBuilder.Toon("WoodDark", AssetBuilder.Hex("9A5E34"), 0.04f);
        const int Planks = 9;
        for (int i = 0; i < Planks; i++)
        {
            float t = i / (Planks - 1f);
            var at = new Vector3(31f + t * 4.6f, 0.15f + t * t * 2.3f, 0f);
            Box("Plank", parent, i % 2 == 0 ? wood : dark, at, new Vector3(0.6f, 0.16f, 3.6f), false).rotation = Quaternion.Euler(0f, 0f, Mathf.Atan(t) * Mathf.Rad2Deg);
            if (i % 3 != 2) continue;
            foreach (int side in new[] { -1, 1 }) Box("Post", parent, dark, new Vector3(at.x, at.y / 2f, side * 1.5f), new Vector3(0.22f, at.y, 0.22f), false);
        }
        var red = AssetBuilder.Toon("FlagRed", Palette.Red, 0.03f);
        var yellow = AssetBuilder.Toon("FlagYellow", Palette.Yellow, 0.03f);
        var cone = MeshTools.Lathe("Cone", new Vector2(0f, 0f), new Vector2(0f, 0.2f), new Vector2(0.5f, 0.12f), new Vector2(1f, 0f));
        for (int i = 0; i < 9; i++)
        {
            var at = new Vector3(i * 4.2f, 0f, 3.1f);
            Box("Pole", parent, wood, at + Vector3.up * 1.3f, new Vector3(0.13f, 2.6f, 0.13f), false);
            MeshTools.Object3D("Flag", parent, cone, i % 2 == 0 ? red : yellow, at + new Vector3(0.05f, 2.25f, 0f), Vector3.zero, new Vector3(1.1f, 1.7f, 0.5f));
        }
        var white = AssetBuilder.Toon("LineWhite", Color.white);
        var black = AssetBuilder.Toon("LineBlack", AssetBuilder.Hex("3A2A30"));
        for (int x = 0; x < 2; x++)
            for (int z = 0; z < 8; z++)
                Box("Check", parent, (x + z) % 2 == 0 ? white : black, new Vector3(2.6f + x * 0.5f, 0.02f, (z - 3.5f) * 0.5f), new Vector3(0.5f, 0.02f, 0.5f), false);
    }

    static Transform Box(string name, Transform parent, Material m, Vector3 pos, Vector3 scale, bool solid)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        if (!solid) Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g.transform;
    }
    static TextMeshPro WorldText(string name, Transform parent, float size)
    {
        var t = new GameObject(name).AddComponent<TextMeshPro>();
        t.transform.SetParent(parent, false);
        t.font = AssetBuilder.Font;
        t.fontSharedMaterial = AssetBuilder.OutlineFont;
        t.fontSize = size;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    // ---------- effects and audio ----------
    static void MakeJuice(RexyController rexy, CameraDirector cam, ParticleSystem flame, ParticleSystem smoke)
    {
        var juice = new GameObject("Juice").AddComponent<Juice>();
        juice.rexy = rexy; juice.cam = cam; juice.flame = flame; juice.smoke = smoke;
        juice.burst = AssetBuilder.MakeParticles("Burst", juice.transform, 0.6f, 8f, 0.6f, Color.white, 0f);

        juice.confetti = AssetBuilder.MakeParticles("Confetti", juice.transform, 2.4f, 5f, 0.45f, Color.white, 0f);
        var main = juice.confetti.main;
        main.loop = false; main.playOnAwake = false; main.gravityModifier = 0.35f;
        var rainbow = new Gradient();
        rainbow.SetKeys(new[] { new GradientColorKey(Palette.Red, 0f), new GradientColorKey(Palette.Yellow, 0.33f), new GradientColorKey(Palette.Teal, 0.66f), new GradientColorKey(Palette.Green, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        main.startColor = new ParticleSystem.MinMaxGradient(rainbow) { mode = ParticleSystemGradientMode.RandomColor };
        var emission = juice.confetti.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 130), new ParticleSystem.Burst(0.4f, 90) });
        var shape = juice.confetti.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(34f, 2f, 1f);

        var pop = WorldText("Pop", null, 13f);
        juice.popPrefab = PrefabUtility.SaveAsPrefabAsset(pop.gameObject, Root + "/Prefabs/PopText.prefab").GetComponent<TextMeshPro>();
        Object.DestroyImmediate(pop.gameObject);
    }

    static void MakeAudio()
    {
        var audio = new GameObject("AudioManager").AddComponent<AudioManager>();
        audio.mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Root + "/Audio/GameMixer.mixer");
        audio.musicGroup = audio.mixer.FindMatchingGroups("Music")[0];
        audio.sfxGroup = audio.mixer.FindMatchingGroups("SFX")[0];
        audio.menuMusic = Clip("Music/ChillJungle");
        audio.gameMusic = Clip("Music/JoyfulJungle");
        audio.climaxMusic = Clip("Music/JoyfulJungleClimax");
        audio.sounds = System.Enum.GetNames(typeof(Sfx)).Select(n => Clip("SFX/" + n)).ToArray();
    }

    static AudioClip Clip(string name) =>
        new[] { ".ogg", ".mp3" }.Select(e => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Root}/Audio/{name}{e}")).First(c => c != null);

    // ---------- UI screens ----------
    static UIManager MakeUI(GameManager game, GameCatalog catalog, RexyController rexy, Spawner spawner, RexyVisual visual)
    {
        new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        var canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var ui = canvasGo.AddComponent<UIManager>();
        ui.game = game; ui.catalog = catalog; ui.rexyVisual = visual;
        ui.starFull = AssetBuilder.Icon("Star"); ui.starEmpty = AssetBuilder.Icon("StarEmpty");
        var root = canvasGo.transform;
        var coins = new System.Collections.Generic.List<TMP_Text>();
        var backs = new System.Collections.Generic.List<Button>();

        // Game HUD
        var hud = Screen("HUD", root, false);
        ui.hud = hud.gameObject;
        MakeHud(hud, ui, game, rexy, spawner);

        // Main menu
        var menu = Screen("Menu", root, false);
        ui.menu = menu.gameObject;
        var logo = Img("Logo", menu, "Logo", Color.white);
        logo.preserveAspect = true;
        Place(logo.rectTransform, new Vector2(0.27f, 1f), new Vector2(0f, -240f), new Vector2(840f, 400f));
        ui.playButton = TextButton("Play", menu, new Vector2(0.27f, 0.5f), new Vector2(0f, -40f), new Vector2(520f, 170f), "Green", "PLAY", 96);
        ui.menuShopButton = LabelButton("Shop", menu, new Vector2(0.27f, 0.5f), new Vector2(-180f, -225f), "Orange", "Cart", "SHOP");
        ui.menuDinosButton = LabelButton("Dinos", menu, new Vector2(0.27f, 0.5f), new Vector2(0f, -225f), "Teal", "Foot", "DINOS");
        ui.menuMissionsButton = LabelButton("Missions", menu, new Vector2(0.27f, 0.5f), new Vector2(180f, -225f), "Yellow", "Scroll", "MISSIONS");
        var badge = Img("Badge", ui.menuMissionsButton.transform, "Bang", Color.white);
        Place(badge.rectTransform, TopRight, new Vector2(-4f, -4f), Vector2.one * 58f);
        ui.missionBadge = badge.gameObject;
        ui.menuExitButton = LabelButton("Exit", menu, new Vector2(1f, 0f), new Vector2(-120f, 110f), "Red", "Exit", "EXIT");
        ui.menuSettingsButton = LabelButton("Settings", menu, new Vector2(1f, 0f), new Vector2(-300f, 110f), "Grey", "Gear", "SETTINGS");
        ui.bestText = Text("Best", menu, new Vector2(0.27f, 0f), new Vector2(0f, 60f), new Vector2(1000f, 60f), 38, "", Palette.Cream);
        coins.Add(CoinCounter(menu));
        MakeOnlineWeather(menu);
        MakeDailyButton(menu, ui);

        // Adventure map
        var levels = Screen("Levels", root, true);
        ui.levels = levels.gameObject;
        MakeMap(levels, ui, catalog);
        Ribbon(levels, "DINO ISLAND", -72f);
        coins.Add(CoinCounter(levels));
        backs.Add(BackButton(levels));

        // Shop
        var shop = Screen("Shop", root, true);
        ui.shop = shop.gameObject;
        Panel(shop, new Vector2(1700f, 640f));
        Ribbon(shop, "UPGRADES");
        coins.Add(CoinCounter(shop));
        backs.Add(BackButton(shop));
        ui.upgradeCards = new ShopCard[4];
        for (int i = 0; i < 4; i++) ui.upgradeCards[i] = Card(shop, new Vector2((i - 1.5f) * 400f, -50f), new Vector2(380f, 520f), true);

        // Dinosaurs
        var dinos = Screen("Dinos", root, true);
        ui.dinos = dinos.gameObject;
        Ribbon(dinos, "CHOOSE YOUR DINO");
        coins.Add(CoinCounter(dinos));
        backs.Add(BackButton(dinos));
        ui.dinoCards = new ShopCard[catalog.dinos.Length];
        for (int i = 0; i < ui.dinoCards.Length; i++)
            ui.dinoCards[i] = Card(dinos, new Vector2((i % 3 - 1) * 530f, i < 3 ? 105f : -270f), new Vector2(512f, 360f), false);

        MakeMissions(root, ui, coins, backs);
        MakeDaily(root, ui, catalog, coins, backs);
        // Pause
        var pause = Screen("Pause", root, true);
        ui.pause = pause.gameObject;
        var pausePanel = Panel(pause, new Vector2(860f, 640f));
        Ribbon(pausePanel, "PAUSED", 20f);
        ui.resumeButton = TextButton("Resume", pausePanel, Mid, new Vector2(0f, 60f), new Vector2(480f, 160f), "Green", "RESUME", 72);
        ui.pauseRetryButton = LabelButton("Retry", pausePanel, Mid, new Vector2(-264f, -140f), "Orange", "Restart", "RETRY");
        ui.pauseSettingsButton = LabelButton("Settings", pausePanel, Mid, new Vector2(-88f, -140f), "Teal", "Gear", "SETTINGS");
        ui.pauseHomeButton = LabelButton("Home", pausePanel, Mid, new Vector2(88f, -140f), "Yellow", "Home", "MENU");
        ui.pauseExitButton = LabelButton("Exit", pausePanel, Mid, new Vector2(264f, -140f), "Red", "Exit", "EXIT");

        MakeResult(root, ui);
        MakeSettings(root, ui, backs);
        MakeCredits(root, ui, backs);

        // Exit question, on top of the menu or the pause screen
        var exit = Screen("ConfirmExit", root, true);
        ui.confirmExit = exit.gameObject;
        var exitBox = Panel(exit, new Vector2(860f, 480f));
        Ribbon(exitBox, "EXIT GAME?", 20f);
        Text("Ask", exitBox, Mid, new Vector2(0f, 60f), new Vector2(740f, 130f), 46, "Your progress is saved.\nYour dino will wait for you!", Palette.Choco, false);
        ui.exitNoButton = TextButton("Stay", exitBox, Mid, new Vector2(-180f, -110f), new Vector2(320f, 140f), "Green", "STAY", 62);
        ui.exitYesButton = TextButton("Exit", exitBox, Mid, new Vector2(180f, -110f), new Vector2(320f, 140f), "Red", "EXIT", 62);

        // Fake ad
        var ad = Screen("Ad", root, false);
        ui.ad = ad.gameObject;
        Stretch(Img("Back", ad, "Round", Palette.Teal, true));
        Text("Label", ad, Top, new Vector2(0f, -60f), new Vector2(900f, 50f), 34, "PRETEND AD - made for a class project", Palette.Cream);
        var snack = Img("Snack", ad, "", Color.white);
        snack.sprite = catalog.dinos[2].portrait;
        Place(snack.rectTransform, Mid, new Vector2(0f, 110f), new Vector2(420f, 420f));
        Text("Slogan", ad, Mid, new Vector2(0f, -190f), new Vector2(1500f, 120f), 92, "DINO SNACKS: CRUNCHY SINCE 66,000,000 BC", Palette.Yellow).enableAutoSizing = true;
        ui.adTimer = Text("Timer", ad, Bottom, new Vector2(0f, 130f), new Vector2(800f, 80f), 60, "", Palette.Cream);
        ui.adCloseButton = IconButton("Close", ad, TopRight, new Vector2(-110f, -100f), new Vector2(130f, 120f), "Red", "Close");

        var fade = Img("Fader", root, "", Palette.Choco, true);
        Stretch(fade);
        ui.fader = fade.gameObject.AddComponent<CanvasGroup>();

        ui.coinTexts = coins.ToArray();
        ui.backButtons = backs.ToArray();
        return ui;
    }

    static void MakeHud(RectTransform hud, UIManager ui, GameManager game, RexyController rexy, Spawner spawner)
    {
        var h = hud.gameObject.AddComponent<HUD>();
        h.game = game; h.rexy = rexy; h.spawner = spawner;

        var flame = Img("FuelIcon", hud, "Flame", Color.white);
        var bar = Img("FuelBar", hud, "BarFrame", Color.white);
        Place(bar.rectTransform, TopLeft, new Vector2(390f, -80f), new Vector2(520f, 66f));
        var inner = Rect("Inner", bar.transform);
        Stretch(inner, 9f);
        var fill = Img("Fill", inner, "BarFill", Palette.Orange);
        Stretch(fill);
        h.fuelFill = fill.rectTransform; h.fuelImage = fill;
        Place(flame.rectTransform, TopLeft, new Vector2(108f, -78f), new Vector2(104f, 104f));
        flame.transform.SetAsLastSibling();

        h.comboDots = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var ring = Img("ComboRing" + i, hud, "Pill", Color.white);
            Place(ring.rectTransform, TopLeft, new Vector2(176f + i * 62f, -150f), new Vector2(54f, 54f));
            h.comboDots[i] = Img("Dot", ring.transform, "Round", Color.white);
            Place(h.comboDots[i].rectTransform, Mid, Vector2.zero, new Vector2(38f, 38f));
        }
        Text("Combo", hud, TopLeft, new Vector2(450f, -150f), new Vector2(220f, 50f), 36, "COMBO", Palette.Cream);

        h.heightText = Text("Height", hud, Top, new Vector2(0f, -84f), new Vector2(600f, 110f), 100, "0 m", Palette.Cream);
        h.distanceText = Text("Distance", hud, Top, new Vector2(0f, -158f), new Vector2(600f, 50f), 38, "", Palette.Cream);
        h.levelText = Text("Level", hud, TopRight, new Vector2(-400f, -150f), new Vector2(560f, 50f), 34, "", Palette.Cream);

        var coin = Img("Coin", hud, "Coin", Color.white);
        Place(coin.rectTransform, TopRight, new Vector2(-400f, -78f), new Vector2(84f, 84f));
        h.coinText = Text("Coins", hud, TopRight, new Vector2(-290f, -78f), new Vector2(130f, 80f), 60, "0", Palette.Cream);
        h.coinText.alignment = TextAlignmentOptions.Left;
        ui.pauseButton = IconButton("Pause", hud, TopRight, new Vector2(-110f, -92f), new Vector2(130f, 120f), "Orange", "Pause");

        // Height meter: a marker climbs to the flag.
        var meter = Img("Meter", hud, "BarFrame", Color.white);
        Place(meter.rectTransform, new Vector2(1f, 0.5f), new Vector2(-110f, -60f), new Vector2(44f, 560f));
        var flag = Img("Flag", meter.transform, "Flag", Color.white);
        Place(flag.rectTransform, Top, new Vector2(14f, 40f), new Vector2(84f, 84f));
        var track = Rect("Track", meter.transform);
        Stretch(track, 24f);
        var marker = Img("Marker", track, "", Color.white);
        h.markerImage = marker;
        Place(marker.rectTransform, Bottom, Vector2.zero, new Vector2(92f, 92f));
        h.heightMarker = marker.rectTransform;

        h.hintText = Text("Hint", hud, Bottom, new Vector2(0f, 90f), new Vector2(1500f, 90f), 62, "", Palette.Yellow);

        // Timing bar
        var tb = Img("TimingBar", hud, "BarFrame", Color.white);
        Place(tb.rectTransform, Bottom, new Vector2(0f, 235f), new Vector2(676f, 96f));
        var timing = tb.gameObject.AddComponent<TimingBar>();
        Zone("Weak", tb, Palette.Red, 640f);
        timing.goodZone = Zone("Good", tb, Palette.Yellow, 256f);
        timing.perfectZone = Zone("Perfect", tb, Palette.Green, 90f);
        var needle = Img("Needle", tb.transform, "Pill", Color.white);
        Place(needle.rectTransform, Mid, Vector2.zero, new Vector2(34f, 130f));
        var tip = Img("Tip", needle.transform, "Round", Palette.Cream);
        Stretch(tip, 7f);
        timing.needle = needle.rectTransform;
        Text("Power", tb.transform, Top, new Vector2(0f, 42f), new Vector2(600f, 60f), 44, "LAUNCH POWER", Palette.Cream);
        rexy.timingBar = timing;
        tb.gameObject.SetActive(false);
    }

    static RectTransform Zone(string name, Image bar, Color colour, float width)
    {
        var z = Img(name, bar.transform, "", colour);
        Place(z.rectTransform, Mid, Vector2.zero, new Vector2(width, 60f));
        return z.rectTransform;
    }

    static void MakeResult(Transform root, UIManager ui)
    {
        var screen = Screen("Result", root, true);
        ui.result = screen.gameObject;
        var panel = Panel(screen, new Vector2(1120f, 780f));
        ui.resultTitle = Ribbon(panel, "", 20f);
        ui.resultStars = new Image[3];
        ui.starLabels = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            var star = Img("Star" + i, panel, "StarEmpty", Color.white);
            Place(star.rectTransform, Mid, new Vector2((i - 1) * 270f, 225f), Vector2.one * 170f);
            ui.resultStars[i] = star;
            ui.starLabels[i] = Text("Label" + i, panel, Mid, new Vector2((i - 1) * 270f, 118f), new Vector2(270f, 44f), 34, "", Palette.Choco, false);
        }
        ui.resultStats = Text("Stats", panel, Mid, new Vector2(0f, 28f), new Vector2(980f, 100f), 38, "", Palette.Choco, false);
        var coin = Img("Coin", panel, "Coin", Color.white);
        Place(coin.rectTransform, Mid, new Vector2(-300f, -90f), Vector2.one * 110f);
        ui.resultCoins = Text("Coins", panel, Mid, new Vector2(-120f, -90f), new Vector2(230f, 100f), 84, "+0", Palette.Yellow);
        ui.resultCoins.alignment = TextAlignmentOptions.Left;
        ui.adButton = TextButton("Ad", panel, Mid, new Vector2(230f, -90f), new Vector2(400f, 130f), "Teal", "WATCH AD\n2x COINS", 40);
        ui.resultHomeButton = LabelButton("Home", panel, Mid, new Vector2(-415f, -275f), "Red", "Home", "MENU");
        ui.resultShopButton = LabelButton("Shop", panel, Mid, new Vector2(-240f, -275f), "Orange", "Cart", "SHOP");
        ui.retryButton = TextButton("Retry", panel, Mid, new Vector2(0f, -275f), new Vector2(290f, 150f), "Yellow", "RETRY", 58);
        ui.nextButton = TextButton("Next", panel, Mid, new Vector2(315f, -275f), new Vector2(310f, 150f), "Green", "NEXT", 66);
    }

    static void MakeSettings(Transform root, UIManager ui, System.Collections.Generic.List<Button> backs)
    {
        var screen = Screen("Settings", root, true);
        ui.settings = screen.gameObject;
        var panel = Panel(screen, new Vector2(980f, 760f));
        Ribbon(panel, "SETTINGS", 20f);
        backs.Add(BackButton(screen));
        ui.musicSlider = VolumeSlider(panel, "Music", 165f);
        ui.sfxSlider = VolumeSlider(panel, "Sound", 35f);
        ui.resetButton = TextButton("Reset", panel, Mid, new Vector2(0f, -115f), new Vector2(460f, 110f), "Red", "RESET PROGRESS", 42);
        MakeCreditsButton(panel, ui);

        var confirm = Screen("ConfirmReset", screen, true);
        ui.confirmReset = confirm.gameObject;
        var box = Panel(confirm, new Vector2(820f, 440f));
        Text("Ask", box, Mid, new Vector2(0f, 80f), new Vector2(700f, 130f), 48, "Delete all coins, stars\nand upgrades?", Palette.Choco, false);
        ui.resetNoButton = TextButton("No", box, Mid, new Vector2(-165f, -90f), new Vector2(290f, 130f), "Green", "KEEP", 56);
        ui.resetYesButton = TextButton("Yes", box, Mid, new Vector2(165f, -90f), new Vector2(290f, 130f), "Red", "DELETE", 56);
    }

    static void MakeCreditsButton(Transform settingsPanel, UIManager ui) =>
        ui.creditsButton = TextButton("CreditsButton", settingsPanel, Mid, new Vector2(0f, -245f), new Vector2(460f, 110f), "Teal", "CREDITS", 42);

    // A scrolling list that rolls up by itself. The words come from Data/Credits.txt.
    static void MakeCredits(Transform root, UIManager ui, System.Collections.Generic.List<Button> backs)
    {
        var screen = Screen("Credits", root, true);
        ui.credits = screen.gameObject;
        var panel = Panel(screen, new Vector2(1500f, 820f));
        Ribbon(panel, "CREDITS", 20f);
        backs.Add(BackButton(screen));

        var viewport = Img("Viewport", panel, "", Color.clear, true);     // clear, but it catches drags
        Stretch(viewport);
        viewport.rectTransform.offsetMin = new Vector2(80f, 60f);
        viewport.rectTransform.offsetMax = new Vector2(-80f, -110f);
        viewport.gameObject.AddComponent<RectMask2D>();

        var text = Text("Text", viewport.transform, Top, Vector2.zero, Vector2.zero, 42, "", Palette.Choco, false);
        var content = text.rectTransform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        text.alignment = TextAlignmentOptions.Top;
        text.lineSpacing = 8f;
        text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport.rectTransform;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        var roll = viewport.gameObject.AddComponent<CreditsRoll>();
        roll.text = text;
        roll.source = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/Credits.txt");
    }

    // The weather report on the main menu, under the coin counter. OnlineWeather fills it in.
    static void MakeOnlineWeather(Transform menu)
    {
        var board = Img("WeatherBoard", menu, "Pill", new Color(1f, 1f, 1f, 0.9f));
        Place(board.rectTransform, TopRight, new Vector2(-370f, -215f), new Vector2(660f, 120f));
        var text = Text("Report", board.transform, Mid, new Vector2(0f, 2f), new Vector2(600f, 100f), 34, "", Palette.Cream);
        text.enableAutoSizing = true;
        text.fontSizeMin = 20f;
        var online = board.gameObject.AddComponent<OnlineWeather>();
        online.label = text;
    }

    // Menu: Dino Blast-Off > Add Online Weather
    // Adds the weather report to the main menu of the saved scene. Running it again remakes it.
    [MenuItem("Dino Blast-Off/Add Online Weather")]
    public static void AddOnlineWeather()
    {
        string path = Root + "/Scenes/DinoBlastOff.unity";
        if (EditorSceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path);
        AssetBuilder.MakeFont();
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        var old = ui.menu.transform.Find("WeatherBoard");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        MakeOnlineWeather(ui.menu.transform);
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        Debug.Log("Online weather added");
    }

    // Menu: Dino Blast-Off > Add Credits Screen
    // Adds the Credits button to Settings and the Credits screen to the saved scene,
    // without rebuilding the rest of it. Running it again remakes both.
    [MenuItem("Dino Blast-Off/Add Credits Screen")]
    public static void AddCreditsScreen()
    {
        string path = Root + "/Scenes/DinoBlastOff.unity";
        if (EditorSceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path);
        AssetBuilder.MakeFont();               // loads the Lilita font the UI text uses
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        var settingsPanel = ui.settings.transform.Find("Panel");
        foreach (var name in new[] { "Credits", "CreditsButton" })
        {
            var old = settingsPanel.Find(name);   // "Credits" was the old small text
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }
        MakeCreditsButton(settingsPanel, ui);

        var backs = ui.backButtons.Where(b => b != null).ToList();
        if (ui.credits != null)
        {
            backs.Remove(ui.credits.transform.Find("Back").GetComponent<Button>());
            Object.DestroyImmediate(ui.credits);
        }
        MakeCredits(ui.transform, ui, backs);
        ui.credits.transform.SetSiblingIndex(ui.settings.transform.GetSiblingIndex() + 1);
        ui.backButtons = backs.ToArray();

        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        Debug.Log("Credits screen added");
    }

    static Slider VolumeSlider(Transform panel, string icon, float y)
    {
        Place(Img(icon, panel, icon, Color.white).rectTransform, Mid, new Vector2(-330f, y), Vector2.one * 110f);
        var bar = Img(icon + "Slider", panel, "BarFrame", Color.white, true);
        Place(bar.rectTransform, Mid, new Vector2(70f, y), new Vector2(600f, 62f));
        var slider = bar.gameObject.AddComponent<Slider>();
        var area = Rect("Area", bar.transform);
        Stretch(area, 9f);
        var fill = Img("Fill", area, "BarFill", Palette.Green);
        Stretch(fill);
        slider.fillRect = fill.rectTransform;
        var handleArea = Rect("Handles", bar.transform);
        Stretch(handleArea, 24f);
        var handle = Img("Handle", handleArea, "BtnOrange", Color.white, true);
        handle.rectTransform.sizeDelta = new Vector2(92f, 64f);
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        return slider;
    }

    // Ten points spaced evenly along the dotted path in Map.png, measured in pixels from its top left
    // corner. Two stops in each part of the island: jungle, pine forest, desert, beach, volcano.
    static readonly Vector2[] MapStops =
    {
        new Vector2(250f, 534f), new Vector2(394f, 463f), new Vector2(475f, 323f), new Vector2(624f, 302f), new Vector2(734f, 416f),
        new Vector2(862f, 494f), new Vector2(993f, 408f), new Vector2(1091f, 286f), new Vector2(1243f, 337f), new Vector2(1380f, 423f)
    };
    const float NodeScale = 0.8f;          // ten stops sit closer together than five did

    // The island picture with a stop for every level, and a card about the chosen one.
    static void MakeMap(RectTransform screen, UIManager ui, GameCatalog catalog)
    {
        var map = Img("Map", screen, "Map", Color.white, true);
        Place(map.rectTransform, Mid, new Vector2(0f, 12f), new Vector2(1640f, 760f));
        MakeLevelNodes(map.transform, ui, catalog);
        var dino = Img("Dino", map.transform, "", Color.white);
        dino.sprite = catalog.dinos[0].portrait;
        Place(dino.rectTransform, TopLeft, Vector2.zero, Vector2.one * 116f);
        ui.mapDino = dino.rectTransform;

        var card = Img("Info", screen, "Card", Color.white, true);
        Place(card.rectTransform, Bottom, new Vector2(0f, 98f), new Vector2(1240f, 170f));
        ui.mapTitle = Text("Title", card.transform, new Vector2(0f, 0.5f), new Vector2(430f, 44f), new Vector2(780f, 64f), 54, "", Palette.Choco, false);
        ui.mapGoal = Text("Goal", card.transform, new Vector2(0f, 0.5f), new Vector2(430f, -8f), new Vector2(780f, 46f), 34, "", Palette.Orange, false);
        ui.mapHint = Text("Hint", card.transform, new Vector2(0f, 0.5f), new Vector2(430f, -50f), new Vector2(780f, 46f), 32, "", new Color32(130, 86, 64, 255), false);
        foreach (var t in new[] { ui.mapTitle, ui.mapGoal, ui.mapHint }) t.alignment = TextAlignmentOptions.Left;
        ui.startButton = TextButton("Start", card.transform, new Vector2(1f, 0.5f), new Vector2(-200f, 0f), new Vector2(340f, 130f), "Green", "START", 70);
    }

    // One round button per level, with its number, a padlock and a row of three stars.
    static void MakeLevelNodes(Transform map, UIManager ui, GameCatalog catalog)
    {
        if (catalog.levels.Length > MapStops.Length) throw new System.Exception($"The map has {MapStops.Length} stops but there are {catalog.levels.Length} levels.");
        ui.levelButtons = new LevelButton[catalog.levels.Length];
        for (int i = 0; i < catalog.levels.Length; i++)
        {
            var node = Img("Level" + (i + 1), map, "NodeOpen", Color.white, true);
            Place(node.rectTransform, TopLeft, new Vector2(MapStops[i].x, -MapStops[i].y), Vector2.one * 132f);
            node.rectTransform.localScale = Vector3.one * NodeScale;
            var lb = ui.levelButtons[i] = node.gameObject.AddComponent<LevelButton>();
            lb.button = node.gameObject.AddComponent<Button>();
            node.gameObject.AddComponent<UIButton>();
            lb.image = node;
            lb.openSprite = AssetBuilder.Icon("NodeOpen"); lb.selectedSprite = AssetBuilder.Icon("NodeSel"); lb.lockedSprite = AssetBuilder.Icon("NodeLock");
            lb.number = Text("Number", node.transform, Mid, new Vector2(0f, 9f), new Vector2(120f, 90f), 66, "", Palette.Cream);
            var padlock = Img("Lock", node.transform, "Lock", Color.white);
            Place(padlock.rectTransform, Mid, new Vector2(0f, 10f), Vector2.one * 70f);
            lb.lockIcon = padlock.gameObject;
            var row = Rect("Stars", node.transform);
            Place(row, Bottom, new Vector2(0f, -16f), new Vector2(150f, 50f));
            lb.starRow = row.gameObject;
            lb.stars = new Image[3];
            for (int s = 0; s < 3; s++)
            {
                lb.stars[s] = Img("Star" + s, row, "StarEmpty", Color.white);
                Place(lb.stars[s].rectTransform, Mid, new Vector2((s - 1) * 44f, s == 1 ? -5f : 0f), Vector2.one * 50f);
            }
        }
    }

    // Menu: Dino Blast-Off > Update Levels And Map
    // Makes the Whirlwind prefab if it is missing, creates any missing level assets, puts all levels in the catalog and remakes the map stops in the
    // open scene, without rebuilding the rest of the scene (so changes made by hand are kept).
    [MenuItem("Dino Blast-Off/Update Levels And Map")]
    public static void UpdateLevelsAndMap()
    {
        AssetBuilder.LoadSavedPrefabs();
        if (!AssetBuilder.Prefabs.ContainsKey("Whirlwind")) AssetBuilder.MakeWhirlwind();
        var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(Root + "/Data/GameCatalog.asset");
        catalog.levels = AssetBuilder.MakeLevels();
        EditorUtility.SetDirty(catalog);
        AssetDatabase.SaveAssets();

        string scenePath = Root + "/Scenes/DinoBlastOff.unity";
        if (EditorSceneManager.GetActiveScene().path != scenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(scenePath);
        }
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        var map = ui.levelButtons[0].transform.parent;
        foreach (var old in ui.levelButtons) Object.DestroyImmediate(old.gameObject);
        MakeLevelNodes(map, ui, catalog);
        ui.mapDino.SetAsLastSibling();     // the dino portrait stays on top of the stops
        EditorUtility.SetDirty(ui);
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        Debug.Log($"Levels and map updated: {catalog.levels.Length} levels.");
    }

    static void MakeMissions(Transform root, UIManager ui, System.Collections.Generic.List<TMP_Text> coins, System.Collections.Generic.List<Button> backs)
    {
        var screen = Screen("Missions", root, true);
        ui.missions = screen.gameObject;
        var panel = Panel(screen, new Vector2(1320f, 760f));
        Ribbon(panel, "MISSIONS", 20f);
        coins.Add(CoinCounter(screen));
        backs.Add(BackButton(screen));
        Text("Done", panel, Mid, Vector2.zero, new Vector2(1100f, 120f), 44, "", Palette.Choco, false);
        ui.missionRows = new MissionRow[3];
        for (int i = 0; i < 3; i++)
        {
            var bg = Img("Mission" + i, panel, "Card", Color.white);
            Place(bg.rectTransform, Mid, new Vector2(0f, 185f - i * 205f), new Vector2(1200f, 188f));
            var row = ui.missionRows[i] = bg.gameObject.AddComponent<MissionRow>();
            row.text = Text("Text", bg.transform, new Vector2(0f, 0.5f), new Vector2(425f, 36f), new Vector2(760f, 60f), 46, "", Palette.Choco, false);
            row.text.alignment = TextAlignmentOptions.Left;
            var bar = Img("Bar", bg.transform, "BarFrame", Color.white);
            Place(bar.rectTransform, new Vector2(0f, 0.5f), new Vector2(425f, -38f), new Vector2(760f, 60f));
            var inner = Rect("Inner", bar.transform);
            Stretch(inner, 9f);
            var fill = Img("Fill", inner, "BarFill", Palette.Green);
            Stretch(fill);
            row.fill = fill.rectTransform;
            row.count = Text("Count", bar.transform, Mid, Vector2.zero, new Vector2(400f, 50f), 34, "", Palette.Cream);
            row.button = TextButton("Claim", bg.transform, new Vector2(1f, 0.5f), new Vector2(-180f, 0f), new Vector2(290f, 120f), "Green", "", 54);
            row.buttonImage = row.button.GetComponent<Image>();
            row.reward = row.button.GetComponentInChildren<TMP_Text>();
            Place(Img("Coin", row.button.transform, "Coin", Color.white).rectTransform, new Vector2(0f, 0.5f), new Vector2(58f, 5f), Vector2.one * 70f);
            row.readySprite = AssetBuilder.Icon("BtnGreen");
            row.notReadySprite = AssetBuilder.Icon("BtnGrey");
        }
    }

    // ---------- daily rewards ----------
    // The fourth button under PLAY. It also moves the other three along to make room.
    static void MakeDailyButton(Transform menu, UIManager ui)
    {
        ui.menuDailyButton = LabelButton("Daily", menu, new Vector2(0.27f, 0.5f), Vector2.zero, "Red", "Spin", "DAILY");
        ui.dailyBadge = Badge(ui.menuDailyButton.transform);
        var row = new[] { ui.menuShopButton, ui.menuDinosButton, ui.menuMissionsButton, ui.menuDailyButton };
        for (int i = 0; i < row.Length; i++) ((RectTransform)row[i].transform).anchoredPosition = new Vector2((i - 1.5f) * 180f, -225f);
    }

    static GameObject Badge(Transform button)
    {
        var badge = Img("Badge", button, "Bang", Color.white);
        Place(badge.rectTransform, TopRight, new Vector2(-4f, -4f), Vector2.one * 58f);
        return badge.gameObject;
    }

    static void MakeDaily(Transform root, UIManager ui, GameCatalog catalog, System.Collections.Generic.List<TMP_Text> coins, System.Collections.Generic.List<Button> backs)
    {
        const float WheelX = -480f, GiftX = 335f, ButtonY = -340f;
        var screen = Screen("Daily", root, true);
        ui.daily = screen.gameObject;
        var panel = Panel(screen, new Vector2(1700f, 830f));
        Ribbon(panel, "DAILY REWARDS", 20f);
        var counter = CoinCounter(screen);
        coins.Add(counter);
        backs.Add(BackButton(screen));

        var d = ui.dailyScreen = screen.gameObject.AddComponent<DailyScreen>();
        d.ui = ui; d.catalog = catalog;
        d.giftToday = AssetBuilder.Icon("BtnYellow"); d.giftOther = AssetBuilder.Icon("Card");
        d.buttonOn = AssetBuilder.Icon("BtnGreen"); d.buttonOff = AssetBuilder.Icon("BtnGrey");

        // The wheel. Prizes are children of the wheel picture, so they turn with it.
        var wheel = Img("Wheel", panel, "Wheel", Color.white);
        Place(wheel.rectTransform, Mid, new Vector2(WheelX, 20f), Vector2.one * 590f);
        d.wheel = wheel.gameObject.AddComponent<SpinWheel>();
        d.wheel.wheel = wheel.rectTransform;
        d.wheel.slices = catalog.spinPrizes.Length;
        for (int i = 0; i < catalog.spinPrizes.Length; i++)
        {
            var slice = Rect("Prize" + i, wheel.transform);
            Place(slice, Mid, Vector2.zero, Vector2.zero);
            slice.localEulerAngles = new Vector3(0f, 0f, -360f / catalog.spinPrizes.Length * i);
            MakePrize(slice, catalog.spinPrizes[i]);
        }
        var pointer = Img("Pointer", panel, "Pointer", Color.white);
        pointer.rectTransform.pivot = new Vector2(0.5f, 0.68f);           // it swings around its hole
        Place(pointer.rectTransform, Mid, new Vector2(WheelX, 325f), new Vector2(76f, 95f));
        d.wheel.pointer = pointer.rectTransform;
        d.spinButton = TextButton("Spin", panel, Mid, new Vector2(WheelX, ButtonY), new Vector2(400f, 124f), "Green", "SPIN!", 62);
        d.spinText = FitText(d.spinButton, 62);

        // Seven gifts: four and three.
        d.message = Text("Message", panel, Mid, new Vector2(GiftX, 282f), new Vector2(880f, 90f), 60, "", Palette.Red, false);
        d.message.enableAutoSizing = true;
        int days = catalog.dailyGifts.Length;
        d.giftCards = new Image[days];
        d.giftTicks = new GameObject[days];
        for (int i = 0; i < days; i++)
        {
            float x = i < 4 ? (i - 1.5f) * 212f : (i - 5f) * 212f;
            var card = d.giftCards[i] = Img("Day" + (i + 1), panel, "Card", Color.white);
            Place(card.rectTransform, Mid, new Vector2(GiftX + x, i < 4 ? 130f : -90f), new Vector2(200f, 208f));
            Text("Day", card.transform, Top, new Vector2(0f, -34f), new Vector2(180f, 40f), 32, "DAY " + (i + 1), Palette.Choco, false);
            Place(Img("Gift", card.transform, "Gift", Color.white).rectTransform, Mid, new Vector2(0f, 4f), Vector2.one * (i == days - 1 ? 104f : 88f));
            Text("Coins", card.transform, Bottom, new Vector2(0f, 38f), new Vector2(180f, 44f), 40, "+" + catalog.dailyGifts[i], Palette.Choco, false);
            var tick = Img("Tick", card.transform, "Check", Color.white);
            Place(tick.rectTransform, Mid, new Vector2(42f, -8f), Vector2.one * 84f);
            d.giftTicks[i] = tick.gameObject;
        }
        d.giftButton = TextButton("Open", panel, Mid, new Vector2(GiftX, ButtonY), new Vector2(400f, 124f), "Green", "OPEN GIFT", 56);
        d.giftText = FitText(d.giftButton, 56);

        d.coinTarget = (RectTransform)counter.transform.parent.Find("Coin");
        var fly = Img("FlyingCoin", screen, "Coin", Color.white);
        Place(fly.rectTransform, Mid, Vector2.zero, Vector2.one * 90f);
        d.flyingCoin = fly.rectTransform;
        fly.gameObject.SetActive(false);
    }

    // The picture and words of one slice, near the rim and pointing outwards.
    static void MakePrize(Transform slice, SpinPrize prize)
    {
        string icon = prize.kind == PrizeKind.Shield ? "Shield" : prize.kind == PrizeKind.Turbo ? "Flame" : "Coin";
        string word = prize.kind == PrizeKind.Shield ? "SHIELD" : prize.kind == PrizeKind.Turbo ? "TURBO" : prize.kind == PrizeKind.DoubleCoins ? "2x" : prize.amount.ToString();
        Text("Word", slice, Mid, new Vector2(0f, 208f), new Vector2(170f, 50f), word.Length > 4 ? 34 : 46, word, Palette.Cream);
        Place(Img("Icon", slice, icon, Color.white).rectTransform, Mid, new Vector2(0f, 145f), Vector2.one * 72f);
    }

    // Button text that shrinks to fit two lines.
    static TMP_Text FitText(Button b, float size)
    {
        var t = b.GetComponentInChildren<TMP_Text>();
        t.enableAutoSizing = true;
        t.fontSizeMin = 20f;
        t.fontSizeMax = size;
        t.margin = new Vector4(16f, 10f, 16f, 8f);
        return t;
    }

    // Menu: Dino Blast-Off > Add Daily Rewards
    // Adds the daily screen, its menu button and the record line to the saved scene. Running it again remakes them.
    [MenuItem("Dino Blast-Off/Add Daily Rewards")]
    public static void AddDailyRewards()
    {
        string path = Root + "/Scenes/DinoBlastOff.unity";
        if (EditorSceneManager.GetActiveScene().path != path) EditorSceneManager.OpenScene(path);
        AssetBuilder.ImportSprites();
        AssetBuilder.MakeFont();
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        var catalog = ui.catalog;
        AssetBuilder.SetDailyRewards(catalog);

        var coins = ui.coinTexts.ToList();
        var backs = ui.backButtons.ToList();
        if (ui.menuDailyButton != null) Object.DestroyImmediate(ui.menuDailyButton.gameObject);
        if (ui.daily != null) Object.DestroyImmediate(ui.daily);
        coins.RemoveAll(c => c == null);
        backs.RemoveAll(b => b == null);
        MakeDailyButton(ui.menu.transform, ui);
        MakeDaily(ui.transform, ui, catalog, coins, backs);
        ui.daily.transform.SetSiblingIndex(ui.missions.transform.GetSiblingIndex() + 1);   // under the ad and the fader
        ui.coinTexts = coins.ToArray();
        ui.backButtons = backs.ToArray();

        var world = Object.FindAnyObjectByType<World>();
        if (world.bestLine != null) Object.DestroyImmediate(world.bestLine.gameObject);
        MakeBestLine(world);

        EditorUtility.SetDirty(ui);
        EditorUtility.SetDirty(world);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(ui.gameObject.scene);
        EditorSceneManager.SaveScene(ui.gameObject.scene);
        Debug.Log("Daily rewards added");
    }

    // Square button with an icon and a word under it.
    static Button LabelButton(string name, Transform parent, Vector2 anchor, Vector2 pos, string colour, string icon, string label)
    {
        var b = MakeButton(name, parent, anchor, pos, new Vector2(164f, 160f), colour);
        Place(Img("Icon", b.transform, icon, Color.white).rectTransform, Mid, new Vector2(0f, 24f), Vector2.one * 88f);
        var t = Text("Label", b.transform, Bottom, new Vector2(0f, 37f), new Vector2(132f, 40f), 30, label, Palette.Cream);
        t.enableAutoSizing = true;
        return b;
    }
    static ShopCard Card(Transform parent, Vector2 pos, Vector2 size, bool upgrade)
    {
        var bg = Img(upgrade ? "Upgrade" : "Dino", parent, "Card", Color.white);
        Place(bg.rectTransform, Mid, pos, size);
        var card = bg.gameObject.AddComponent<ShopCard>();
        card.icon = Img("Icon", bg.transform, "", Color.white);
        card.icon.preserveAspect = true;
        var brown = new Color32(130, 86, 64, 255);
        if (upgrade)
        {
            Place(card.icon.rectTransform, Top, new Vector2(0f, -120f), Vector2.one * 170f);
            card.title = Text("Title", bg.transform, Top, new Vector2(0f, -240f), new Vector2(340f, 60f), 46, "", Palette.Choco, false);
            card.info = Text("Info", bg.transform, Top, new Vector2(0f, -320f), new Vector2(340f, 90f), 34, "", brown, false);
        }
        else
        {
            Place(card.icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(136f, 48f), Vector2.one * 212f);
            card.title = Text("Title", bg.transform, Top, new Vector2(116f, -70f), new Vector2(240f, 70f), 56, "", Palette.Choco, false);
            card.info = Text("Info", bg.transform, Top, new Vector2(116f, -155f), new Vector2(230f, 100f), 33, "", brown, false);
        }        card.button = TextButton("Buy", bg.transform, Bottom, new Vector2(0f, 72f), new Vector2(upgrade ? 270f : 320f, 100f), "Green", "", 46);
        card.buttonImage = card.button.GetComponent<Image>();
        card.price = card.button.GetComponentInChildren<TMP_Text>();
        card.coinIcon = Img("Coin", card.button.transform, "Coin", Color.white);
        Place(card.coinIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(54f, 5f), Vector2.one * 62f);
        card.buySprite = AssetBuilder.Icon("BtnGreen");
        card.cannotSprite = AssetBuilder.Icon("BtnGrey");
        card.ownedSprite = AssetBuilder.Icon("BtnYellow");
        return card;
    }

    // ---------- small UI helpers ----------
    static RectTransform Rect(string name, Transform parent)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        return r;
    }

    static void Place(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    static void Stretch(Component c, float margin = 0f)
    {
        var r = (RectTransform)c.transform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.one * margin;
        r.offsetMax = Vector2.one * -margin;
    }

    static RectTransform Screen(string name, Transform parent, bool dim)
    {
        var r = Rect(name, parent);
        Stretch(r);
        if (!dim) return r;
        var shade = Img("Dim", r, "", new Color(0.16f, 0.08f, 0.08f, 0.62f), true);
        Stretch(shade, -200f);            // bigger than the screen, so the pop-in never shows its edges
        return r;
    }

    static Image Img(string name, Transform parent, string sprite, Color colour, bool blocksTaps = false)
    {
        var i = Rect(name, parent).gameObject.AddComponent<Image>();
        if (sprite != "") i.sprite = AssetBuilder.Icon(sprite);
        if (i.sprite != null && i.sprite.border != Vector4.zero) i.type = Image.Type.Sliced;
        i.color = colour;
        i.raycastTarget = blocksTaps;
        return i;
    }

    static TMP_Text Text(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, float fontSize, string text, Color colour, bool outline = true)
    {
        var t = Rect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        Place(t.rectTransform, anchor, pos, size);
        t.font = AssetBuilder.Font;
        if (outline) t.fontSharedMaterial = AssetBuilder.OutlineFont;
        t.fontSize = fontSize;
        t.fontSizeMax = fontSize;
        t.text = text;
        t.color = colour;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        return t;
    }

    static Button MakeButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string colour)
    {
        var img = Img(name, parent, "Btn" + colour, Color.white, true);
        Place(img.rectTransform, anchor, pos, size);
        var b = img.gameObject.AddComponent<Button>();
        img.gameObject.AddComponent<UIButton>();
        return b;
    }

    static Button TextButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string colour, string text, float fontSize)
    {
        var b = MakeButton(name, parent, anchor, pos, size, colour);
        Stretch(Text("Text", b.transform, Mid, Vector2.zero, Vector2.zero, fontSize, text, Palette.Cream));
        ((RectTransform)b.transform.GetChild(0)).offsetMin = new Vector2(0f, 10f);
        return b;
    }

    static Button IconButton(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, string colour, string icon)
    {
        var b = MakeButton(name, parent, anchor, pos, size, colour);
        Place(Img("Icon", b.transform, icon, Color.white).rectTransform, Mid, new Vector2(0f, 5f), Vector2.one * size.y * 0.68f);
        return b;
    }

    static Transform Panel(Transform parent, Vector2 size)
    {
        var p = Img("Panel", parent, "Panel", Color.white, true);
        Place(p.rectTransform, Mid, new Vector2(0f, -40f), size);
        return p.transform;
    }

    static TMP_Text Ribbon(Transform parent, string text, float y = -100f)
    {
        var r = Img("Ribbon", parent, "Ribbon", Color.white);
        Place(r.rectTransform, Top, new Vector2(0f, y), new Vector2(880f, 150f));
        var t = Text("Text", r.transform, Mid, new Vector2(0f, 9f), new Vector2(620f, 100f), 76, text, Palette.Cream);
        t.enableAutoSizing = true;
        return t;
    }

    static Button BackButton(Transform parent) =>
        IconButton("Back", parent, TopLeft, new Vector2(120f, -100f), new Vector2(140f, 126f), "Red", "Close");

    static TMP_Text CoinCounter(Transform parent)
    {
        var pill = Img("CoinCounter", parent, "Pill", Color.white);
        Place(pill.rectTransform, TopRight, new Vector2(-200f, -96f), new Vector2(290f, 92f));
        Place(Img("Coin", pill.transform, "Coin", Color.white).rectTransform, new Vector2(0f, 0.5f), new Vector2(38f, 0f), Vector2.one * 104f);
        return Text("Coins", pill.transform, Mid, new Vector2(28f, 0f), new Vector2(200f, 80f), 52, "0", Palette.Cream);
    }
}
