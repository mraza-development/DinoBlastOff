using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

// Editor tool, part 1: turns the downloaded models, fonts and sounds into game-ready assets.
// Level, upgrade and dino assets are only created if missing, so your balancing is never overwritten.
public static class AssetBuilder
{
    public const string Root = "Assets/DinoBlastOff";
    const string Models = Root + "/Art/Models/";
    const string OutlinePass = "SRPDefaultUnlit";

    public static TMP_FontAsset Font { get; private set; }
    public static Material OutlineFont { get; private set; }
    public static Dictionary<string, GameObject> Prefabs { get; } = new Dictionary<string, GameObject>();

    public static GameCatalog BuildAll()
    {
        foreach (var f in new[] { "Data", "Prefabs", "Scenes", "Materials", "Art/Generated" }) MakeFolder(f);
        ImportSprites();
        MakeFont();
        MakeScenery();
        MakePickupsAndHazards();
        return MakeData();
    }

    static void MakeFolder(string path)
    {
        string parent = Root;
        foreach (var part in path.Split('/'))
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + part)) AssetDatabase.CreateFolder(parent, part);
            parent += "/" + part;
        }
    }

    // ---------- sprites and font ----------
    public static void ImportSprites()
    {
        // Borders for sprites that stretch: left, bottom, right, top.
        var borders = new Dictionary<string, Vector4>
        {
            ["Panel"] = Vector4.one * 62f, ["Card"] = Vector4.one * 36f, ["Pill"] = Vector4.one * 32f, ["Round"] = Vector4.one * 22f,
            ["BarFrame"] = new Vector4(30f, 26f, 30f, 26f), ["BarFill"] = new Vector4(18f, 18f, 18f, 18f), ["Ribbon"] = new Vector4(130f, 0f, 130f, 0f)
        };
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Art/UI" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            var border = name.StartsWith("Btn") ? Vector4.one * 44f : borders.TryGetValue(name, out var b) ? b : Vector4.zero;
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.textureType == TextureImporterType.Sprite && imp.spriteBorder == border) continue;
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.mipmapEnabled = true;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.spriteBorder = border;
            imp.SaveAndReimport();
        }
    }

    public static Sprite Icon(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/UI/{name}.png");

    public static void MakeFont()
    {
        string path = Root + "/Art/Fonts/Lilita SDF.asset";
        Font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (Font == null)
        {
            Font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/Fonts/LilitaOne-Regular.ttf"));
            AssetDatabase.CreateAsset(Font, path);
            Font.material.name = "Lilita Material";
            Font.atlasTexture.name = "Lilita Atlas";
            AssetDatabase.AddObjectToAsset(Font.material, Font);
            AssetDatabase.AddObjectToAsset(Font.atlasTexture, Font);
            Font.TryAddCharacters(new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray()));
            EditorUtility.SetDirty(Font);
            AssetDatabase.SaveAssetIfDirty(Font);
        }
        string matPath = Root + "/Art/Fonts/Lilita Outline.mat";
        OutlineFont = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (OutlineFont == null) AssetDatabase.CreateAsset(OutlineFont = new Material(Font.material), matPath);
        OutlineFont.EnableKeyword("OUTLINE_ON");
        OutlineFont.SetFloat("_FaceDilate", 0.2f);
        OutlineFont.SetFloat("_OutlineWidth", 0.24f);
        OutlineFont.SetColor("_OutlineColor", Palette.Choco);
        Finish(OutlineFont);
    }

    // ---------- materials ----------
    // Saves at once: an import in between would load the old file again and lose the change.
    static void Finish(Object asset)
    {
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssetIfDirty(asset);
    }

    public static Material LoadOrMake(string name, string shader)
    {
        string path = $"{Root}/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find(shader)), path);
        if (m.shader.name != shader) m.shader = Shader.Find(shader);
        return m;
    }

    // The cartoon material. Characters and pickups get an outline, scenery does not.
    public static Material Toon(string name, Color c, float outline = 0f, float gloss = 0f, Color? glow = null)
    {
        var m = LoadOrMake(name, "Dino Blast-Off/Toon");
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Outline", outline);
        m.SetShaderPassEnabled(OutlinePass, outline > 0f);
        m.SetFloat("_Gloss", gloss);
        m.SetFloat("_Rim", outline > 0f ? 0.3f : 0.1f);
        m.SetColor("_EmissionColor", glow ?? Color.black);
        Finish(m);
        return m;
    }

    // See-through particle material.
    public static Material Particle()
    {
        var m = LoadOrMake("Particle", "Universal Render Pipeline/Particles/Unlit");
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/UI/Soft.png"));
        Finish(m);
        return m;
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out var c);
        return c;
    }

    // The downloaded models are rather grey, so the important ones get brighter colours.
    static readonly Dictionary<string, string> Recolour = new Dictionary<string, string>
    {
        ["TRex_Green"] = "58A83C", ["TRex_LightGreen"] = "F4E79A", ["TRex_LightYellow"] = "FFFBEA", ["TRex_Red"] = "D8434A", ["TRex_Black"] = "3A2A30",
        ["Velociraptor_Brown"] = "35A8DC", ["Velociraptor_LightBrown"] = "FFD27A", ["Velociraptor_Black"] = "2A2838",
        ["Triceratops_Purple"] = "A568DC", ["Triceratops_Brown"] = "F2D9FF", ["Triceratops_LightBrown"] = "FFF0CC",
        ["Stegosaurus_Brown"] = "F08A3C", ["Stegosaurus_LightBrown"] = "FFE0A0", ["Stegosaurus_DarkBrown"] = "C8403C",
        ["Parasaurolophus_Green"] = "F46A9A", ["Parasaurolophus_LightGreen"] = "FFD6DC", ["Parasaurolophus_LightYellow"] = "FFF0D8", ["Parasaurolophus_Red"] = "8C3CB4",
        ["Apatosaurus_Brown"] = "3CB89C", ["Apatosaurus_Material"] = "D8F4C0",
        ["Apple_red"] = "EE3830", ["Apple_green"] = "6CC038", ["Apple_brown"] = "7A4A2A",
        ["Banana_yellow"] = "FFD21E", ["Banana_brownDark"] = "7A4A2A",
        ["Grapes_purple"] = "A048E4", ["Grapes_green"] = "6CC038", ["Grapes_brownDark"] = "7A4A2A"
    };

    static Material Convert(string file, Material m, float outline)
    {
        bool textured = m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null;
        Color c = m.HasProperty("baseColorFactor") ? m.GetColor("baseColorFactor") : m.color;
        if (Recolour.TryGetValue($"{file}_{m.name}", out var hex)) c = Hex(hex);
        var toon = Toon($"{file}_{m.name}", c, outline);
        if (!textured) return toon;
        toon.SetTexture("_BaseMap", m.GetTexture("baseColorTexture"));
        toon.SetFloat("_Cutoff", 0.4f);
        toon.SetFloat("_Cull", 0f);
        Finish(toon);
        return toon;
    }

    // ---------- models ----------
    // Puts a downloaded model inside a clean parent: a known height, standing on (or centred at) 0,0,0.
    static GameObject Wrap(string file, float height, bool centred = false, float yaw = 0f, Material force = null, bool firstPartOnly = false, float outline = 0f, bool smooth = false)
    {
        var root = new GameObject(file);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Models + file + ".glb"));
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        model.transform.SetParent(root.transform, false);
        var renderers = model.GetComponentsInChildren<Renderer>();
        if (firstPartOnly)
        {
            foreach (var r in renderers.Skip(1)) Object.DestroyImmediate(r.gameObject);
            renderers = new[] { renderers[0] };
        }

        int part = 0;
        foreach (var r in renderers)
        {
            r.sharedMaterials = r.sharedMaterials.Select(m => force != null ? force : Convert(file, m, outline)).ToArray();
            if (!smooth) continue;
            string name = $"{file}_Smooth{part++}";
            if (r is SkinnedMeshRenderer s) s.sharedMesh = MeshTools.Smooth(name, s.sharedMesh);
            else r.GetComponent<MeshFilter>().sharedMesh = MeshTools.Smooth(name, r.GetComponent<MeshFilter>().sharedMesh);
        }

        model.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation;
        model.transform.localScale *= height / Measure(renderers).size.y;
        Bounds b = Measure(renderers);
        model.transform.position -= new Vector3(b.center.x, centred ? b.center.y : b.min.y, b.center.z);
        return root;
    }

    static Vector3[] WorldPoints(Renderer r)
    {
        Mesh mesh;
        if (r is SkinnedMeshRenderer s)
        {
            mesh = new Mesh();             // skinned meshes report loose bounds, so use the posed vertices
            s.BakeMesh(mesh, true);
        }
        else mesh = r.GetComponent<MeshFilter>().sharedMesh;
        var matrix = r.transform.localToWorldMatrix;
        return mesh.vertices.Select(v => matrix.MultiplyPoint3x4(v)).ToArray();
    }

    static Bounds Measure(IEnumerable<Renderer> renderers) => Box(renderers.SelectMany(WorldPoints));

    static Bounds Box(IEnumerable<Vector3> points)
    {
        var b = new Bounds(points.First(), Vector3.zero);
        foreach (var p in points) b.Encapsulate(p);
        return b;
    }

    static GameObject SavePrefab(GameObject go, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/{name}.prefab");
        Object.DestroyImmediate(go);
        Prefabs[name] = prefab;
        return prefab;
    }

    static Vector2 P(float x, float r) => new Vector2(x, r);

    static void MakeScenery()
    {
        SavePrefab(Wrap("Palm1", 8f), "Palm1");
        SavePrefab(Wrap("Palm2", 10f), "Palm2");
        SavePrefab(Wrap("Fern", 1.6f), "Fern");
        SavePrefab(Wrap("PlantBig", 2.4f), "PlantBig");
        SavePrefab(Wrap("Bushes", 2f, firstPartOnly: true), "Bush");
        SavePrefab(Wrap("RockLarge", 2.4f, force: Toon("Rock", Hex("B8A094")), smooth: true), "Rock");
        SavePrefab(Wrap("RockLarge", 7.5f, force: Toon("Mesa", Hex("D8744A")), smooth: true), "Mesa");
        SavePrefab(Wrap("Cactus", 3.5f), "Cactus");
        SavePrefab(Wrap("Pine", 9f), "Pine");
        SavePrefab(Wrap("Mushroom", 2.2f), "Mushroom");
        SavePrefab(Wrap("Bone", 1.6f), "Bone");
        SavePrefab(Puffs(Toon("SkyCloud", Color.white, 0f, 0f, Color.white * 0.12f), 1.5f), "SkyCloud");

        var grass = new GameObject("Grass");
        var blades = LoadOrMake("Grass", "Dino Blast-Off/Toon");
        blades.SetFloat("_Cull", 0f);
        Toon("Grass", Palette.Green);
        MeshTools.Object3D("Blades", grass.transform, MeshTools.Grass("Grass", 26, new Vector2(3.4f, 2.6f)), blades, Vector3.zero, Vector3.zero, Vector3.one)
            .GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        SavePrefab(grass, "Grass");

        // Floating island: rock underneath, grass and a palm on top.
        var up = new Vector3(0f, 0f, 90f);
        var island = new GameObject("Island");
        MeshTools.Object3D("Rock", island.transform, MeshTools.Lathe("IslandRock", P(-5f, 0f), P(-4f, 0.7f), P(-2.6f, 1.5f), P(-1.6f, 2.9f), P(-0.3f, 3.6f), P(0f, 3.5f)), Toon("IslandRock", Hex("B07858")), Vector3.zero, up, Vector3.one);
        MeshTools.Object3D("Top", island.transform, MeshTools.Lathe("IslandTop", P(-0.5f, 3.5f), P(-0.3f, 3.85f), P(0.1f, 3.8f), P(0.45f, 2.6f), P(0.6f, 0f)), Toon("IslandTop", Palette.Green), Vector3.zero, up, Vector3.one);
        Add("Palm1", island, new Vector3(0.6f, 0.4f, 0f), 0.6f);
        Add("Bush", island, new Vector3(-1.6f, 0.3f, -0.6f), 0.6f);
        SavePrefab(island, "Island");

        // Hot-air balloon.
        var balloon = new GameObject("Balloon");
        var envelope = MeshTools.Lathe("Balloon", P(-2.6f, 0.45f), P(-1.6f, 1.2f), P(-0.4f, 2f), P(0.7f, 2.2f), P(1.6f, 1.8f), P(2.2f, 1f), P(2.45f, 0f));
        MeshTools.Object3D("Envelope", balloon.transform, envelope, Toon("BalloonRed", Palette.Red, 0.05f), Vector3.up * 3f, up, Vector3.one);
        MeshTools.Object3D("Band", balloon.transform, MeshTools.Lathe("BalloonBand", P(0.1f, 2.18f), P(0.4f, 2.25f), P(0.9f, 2.23f), P(1.2f, 2.08f)), Toon("BalloonBand", Palette.Yellow), Vector3.up * 3f, up, Vector3.one);
        MeshTools.Object3D("Basket", balloon.transform, MeshTools.Lathe("Basket", P(-0.4f, 0f), P(-0.4f, 0.5f), P(0.3f, 0.6f), P(0.3f, 0.45f)), Toon("Basket", Hex("B0703C"), 0.05f), Vector3.down * 0.6f, up, Vector3.one);
        foreach (int side in new[] { -1, 1 })
            Part(PrimitiveType.Cylinder, balloon, Toon("Rope", Palette.Choco), new Vector3(side * 0.45f, 0.1f, 0f), new Vector3(0.05f, 0.5f, 0.05f), 0f);
        SavePrefab(balloon, "Balloon");
    }

    static void Add(string prefab, GameObject parent, Vector3 pos, float size)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(Prefabs[prefab], parent.transform);
        g.transform.localPosition = pos;
        g.transform.localScale = Vector3.one * size;
    }

    // ---------- pickups and hazards ----------
    static void MakePickupsAndHazards()
    {
        const float Line = 0.05f;
        MakePickup("Apple", Pickup.Kind.Fruit, 0, new Color(0.93f, 0.22f, 0.2f), Wrap("Apple", 1.8f, true, outline: Line, smooth: true), 1f);
        var banana = Wrap("Banana", 0.85f, true, outline: Line, smooth: true);
        banana.transform.GetChild(0).localRotation = Quaternion.Euler(0f, 0f, 25f) * banana.transform.GetChild(0).localRotation;
        MakePickup("Banana", Pickup.Kind.Fruit, 1, new Color(1f, 0.82f, 0.12f), banana, 1f);
        MakePickup("Grapes", Pickup.Kind.Fruit, 2, new Color(0.62f, 0.28f, 0.85f), Wrap("Grapes", 2f, true, outline: Line), 1f);

        var coin = new GameObject("Coin");
        MeshTools.Object3D("Rim", coin.transform, MeshTools.Lathe("Coin", P(-0.13f, 0f), P(-0.13f, 0.58f), P(-0.07f, 0.66f), P(0.07f, 0.66f), P(0.13f, 0.58f), P(0.13f, 0f)), Toon("Gold", Palette.Yellow, Line, 1f, Palette.Orange * 0.2f), Vector3.zero, new Vector3(0f, 90f, 0f), Vector3.one);
        MeshTools.Object3D("Middle", coin.transform, MeshTools.Lathe("CoinMiddle", P(-0.16f, 0f), P(-0.16f, 0.38f), P(0.16f, 0.38f), P(0.16f, 0f)), Toon("GoldDark", Palette.Orange, 0f, 1f), Vector3.zero, new Vector3(0f, 90f, 0f), Vector3.one);
        MakePickup("Coin", Pickup.Kind.Coin, 0, Palette.Yellow, coin, 0.7f);

        var ring = new GameObject("Ring");
        MeshTools.Object3D("Outer", ring.transform, MeshTools.Torus("RingOuter", 2f, 0.24f), Toon("BoostRing", Palette.Orange, Line, 1f, Palette.Orange * 0.35f), Vector3.zero, new Vector3(0f, 0f, 65f), Vector3.one);
        MeshTools.Object3D("Inner", ring.transform, MeshTools.Torus("RingInner", 1.62f, 0.1f), Toon("BoostRingInner", Palette.Yellow, 0f, 0f, Palette.Yellow * 0.6f), Vector3.zero, new Vector3(0f, 0f, 65f), Vector3.one);
        MakePickup("BoostRing", Pickup.Kind.Ring, 0, Palette.Orange, ring, 2f);

        // Power-ups float in a bubble.
        var shield = new GameObject("Shield");
        MeshTools.Object3D("Badge", shield.transform, MeshTools.Lathe("Badge", P(-0.15f, 0f), P(-0.15f, 0.55f), P(0f, 0.68f), P(0.15f, 0.55f), P(0.24f, 0f)), Toon("ShieldBadge", Palette.Teal, Line, 1f), Vector3.zero, new Vector3(0f, 90f, 0f), new Vector3(1f, 1.15f, 1f));
        MakePickup("ShieldPower", Pickup.Kind.Shield, 0, Palette.Teal, InBubble(shield, Palette.Teal), 1.5f);
        var turbo = new GameObject("Turbo");
        Rocket(turbo.transform, Toon("PackRed", Palette.Red, 0.035f, 0.6f), Vector3.zero, 0.62f, null).transform.localRotation = Quaternion.Euler(0f, 0f, 55f);
        MakePickup("TurboPower", Pickup.Kind.Turbo, 0, Palette.Yellow, InBubble(turbo, Palette.Yellow), 1.5f);

        // Rain cloud with an angry face and drops.
        var storm = Puffs(Toon("StormCloud", Hex("5A6488"), Line), 1f);
        var ink = Toon("Ink", new Color(0.1f, 0.06f, 0.12f), 0f, 0.6f);
        foreach (int side in new[] { -1, 1 })
        {
            Part(PrimitiveType.Sphere, storm, Toon("EyeWhite", Color.white), new Vector3(side * 0.42f, 0.2f, -0.82f), new Vector3(0.42f, 0.46f, 0.2f), 0f);
            Part(PrimitiveType.Sphere, storm, ink, new Vector3(side * 0.36f, 0.14f, -0.92f), new Vector3(0.18f, 0.2f, 0.12f), 0f);
            Part(PrimitiveType.Capsule, storm, ink, new Vector3(side * 0.42f, 0.48f, -0.9f), new Vector3(0.12f, 0.3f, 0.12f), 90f + side * 22f);
        }
        var cloud = MakeHazard("RainCloud", Hazard.Kind.RainCloud, 1.5f, storm);
        var rain = MakeParticles("Rain", cloud.transform, 0.7f, 0f, 0.2f, new Color(0.45f, 0.75f, 1f), 26f);
        var main = rain.main; main.gravityModifier = 1.4f; main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var shape = rain.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(3.4f, 0.1f, 1f);
        rain.transform.localPosition = Vector3.down;
        SavePrefab(cloud, "RainCloud");

        // Pterodactyl
        var skin = Toon("Ptero", Hex("E8663C"), Line);
        var beak = Toon("PteroBeak", Palette.Yellow, Line);
        var bird = new GameObject("Body");
        Part(PrimitiveType.Sphere, bird, skin, Vector3.zero, new Vector3(1.9f, 0.75f, 0.75f), 0f);
        Part(PrimitiveType.Sphere, bird, skin, new Vector3(-1.1f, 0.3f, 0f), new Vector3(0.85f, 0.6f, 0.55f), 0f);
        var cone = MeshTools.Lathe("Cone", P(0f, 0f), P(0f, 0.2f), P(0.5f, 0.12f), P(1f, 0f));
        MeshTools.Object3D("Beak", bird.transform, cone, beak, new Vector3(-1.4f, 0.24f, 0f), new Vector3(0f, 180f, 0f), Vector3.one);
        MeshTools.Object3D("Crest", bird.transform, cone, skin, new Vector3(-0.95f, 0.5f, 0f), new Vector3(0f, 0f, 28f), Vector3.one * 0.9f);
        MeshTools.Object3D("Tail", bird.transform, cone, skin, new Vector3(0.75f, 0f, 0f), Vector3.zero, Vector3.one * 0.7f);
        Part(PrimitiveType.Sphere, bird, Toon("EyeWhite", Color.white), new Vector3(-1.2f, 0.42f, -0.22f), Vector3.one * 0.25f, 0f);
        Part(PrimitiveType.Sphere, bird, ink, new Vector3(-1.25f, 0.42f, -0.31f), Vector3.one * 0.13f, 0f);
        var ptero = MakeHazard("Pterodactyl", Hazard.Kind.Pterodactyl, 1.1f, bird);
        var hz = ptero.GetComponent<Hazard>();
        hz.speed = new Vector2(-4f, 0f); hz.waveHeight = 2.2f; hz.waveSpeed = 2.4f;
        var membrane = Toon("PteroWing", Hex("FFB45A"), 0.03f);
        hz.wings = new[] { 1f, -1f }.Select(side => MeshTools.Object3D("Wing", bird.transform, MeshTools.Wing("PteroWing" + (side > 0f ? "L" : "R"), 2.9f, side), membrane, Vector3.zero, Vector3.zero, Vector3.one).transform).ToArray();
        SavePrefab(ptero, "Pterodactyl");

        // Meteor with a fire trail
        var meteor = MakeHazard("Meteor", Hazard.Kind.Meteor, 1.1f, Wrap("RockLarge", 1.9f, true, force: Toon("MeteorRock", Hex("6A3A48"), Line, 0f, new Color(0.5f, 0.12f, 0.02f)), smooth: true));
        hz = meteor.GetComponent<Hazard>();
        hz.speed = new Vector2(-5f, -7f); hz.spinSpeed = 160f; hz.spawnHeightOffset = 13f;
        MakeParticles("Trail", meteor.transform, 0.7f, 0.5f, 2.2f, new Color(1f, 0.5f, 0.12f), 60f);
        SavePrefab(meteor, "Meteor");

        MakeWhirlwind();
    }

    // Whirlwind: a tall spinning funnel with wind bands and leaves flying round it.
    // It does not hit; it pulls Rexy down while he is inside (see Hazard.windPull).
    public static void MakeWhirlwind()
    {
        const float Line = 0.05f, Height = 8.4f;
        var spin = new GameObject("Twirl");
        var upright = new Vector3(0f, 0f, 90f);  // lathe and torus shapes point along X; turn them to stand up

        // Narrow at the ground, wide at the top. Profile points are (height, radius).
        var funnel = MeshTools.Lathe("WhirlwindFunnel", P(0f, 0f), P(0.15f, 0.35f), P(1.5f, 0.55f), P(3.5f, 0.95f),
                                     P(5.5f, 1.5f), P(7.4f, 2.2f), P(Height, 2.5f), P(Height + 0.05f, 0f));
        MeshTools.Object3D("Funnel", spin.transform, funnel, Toon("Whirlwind", Hex("8FA6BC"), Line, 0.2f), new Vector3(0f, -Height / 2f, 0f), upright, Vector3.one);

        // Lighter bands, a little off-centre so the spin is easy to see.
        var band = Toon("WhirlwindBand", Hex("D8E4EE"), 0f, 0.3f);
        float[] heights = { -2.6f, -0.6f, 1.4f, 3.2f };
        float[] radii = { 0.75f, 1.15f, 1.65f, 2.15f };
        for (int i = 0; i < heights.Length; i++)
        {
            float side = i % 2 == 0 ? 0.18f : -0.18f;
            MeshTools.Object3D("Band" + i, spin.transform, MeshTools.Torus("WhirlwindBand" + i, radii[i], 0.09f), band,
                               new Vector3(side, heights[i], -side), upright, Vector3.one);
        }

        // Leaves caught in the wind.
        var leaf = Toon("WhirlwindLeaf", Hex("7CC04A"), 0.03f);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad, h = -2.8f + i * 1.4f, r = 1.0f + i * 0.3f;
            Part(PrimitiveType.Sphere, spin, leaf, new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), new Vector3(0.45f, 0.12f, 0.28f), i * 40f);
        }
        foreach (var rend in spin.GetComponentsInChildren<Renderer>()) rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var root = MakeHazard("Whirlwind", Hazard.Kind.Whirlwind, 1f, spin);
        Object.DestroyImmediate(root.GetComponent<SphereCollider>());
        var col = root.AddComponent<CapsuleCollider>();     // tall and thin, like the funnel
        col.isTrigger = true;
        col.direction = 1;                                  // Y axis
        col.height = Height - 0.6f;
        col.radius = 1.3f;

        var hz = root.GetComponent<Hazard>();
        hz.speed = new Vector2(-2f, 0f);                    // drifts slowly towards Rexy
        hz.windPull = 34f;                                  // with gravity (12) this beats full thrust (26): Rexy sinks even while blasting
        hz.twirl = spin.transform;
        hz.twirlSpeed = 260f;

        var dust = MakeParticles("Dust", root.transform, 0.9f, 1.5f, 0.9f, new Color(0.85f, 0.9f, 0.95f, 0.6f), 22f);
        dust.transform.localPosition = new Vector3(0f, -Height / 2f + 0.3f, 0f);
        SavePrefab(root, "Whirlwind");
    }

    static GameObject InBubble(GameObject inside, Color colour)
    {
        var root = new GameObject("Bubble");
        inside.transform.SetParent(root.transform, false);
        Part(PrimitiveType.Sphere, root, Bubble("Bubble" + inside.name, colour), Vector3.zero, Vector3.one * 2.5f, 0f);
        return root;
    }

    public static Material Bubble(string name, Color colour)
    {
        var m = LoadOrMake(name, "Dino Blast-Off/Bubble");
        m.color = colour;
        Finish(m);
        return m;
    }

    // One toy rocket pointing along X. Its jet goes into "jets", which is shown only while blasting.
    public static GameObject Rocket(Transform parent, Material body, Vector3 pos, float size, Transform jets)
    {
        var g = new GameObject("Rocket");
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        g.transform.localScale = Vector3.one * size;
        var cream = Toon("PackNose", Palette.Cream, 0.035f, 0.6f);
        var dark = Toon("PackDark", Hex("5C4A58"), 0.035f, 0.6f);
        void Add(string name, Mesh mesh, Material m, Vector3 at, Vector3 turn) => MeshTools.Object3D(name, g.transform, mesh, m, at, turn, Vector3.one);
        Add("Body", MeshTools.Lathe("RocketBody", P(-0.8f, 0f), P(-0.8f, 0.3f), P(-0.5f, 0.4f), P(0.1f, 0.42f), P(0.55f, 0.36f)), body, Vector3.zero, Vector3.zero);
        Add("Nose", MeshTools.Lathe("RocketNose", P(0.5f, 0.38f), P(0.8f, 0.3f), P(1.05f, 0.14f), P(1.15f, 0f)), cream, Vector3.zero, Vector3.zero);
        Add("Band", MeshTools.Lathe("RocketBand", P(-0.2f, 0.4f), P(-0.2f, 0.45f), P(0f, 0.455f), P(0f, 0.4f)), cream, Vector3.zero, Vector3.zero);
        Add("Nozzle", MeshTools.Lathe("RocketNozzle", P(-1.1f, 0f), P(-1.1f, 0.34f), P(-1f, 0.34f), P(-0.75f, 0.2f)), dark, Vector3.zero, Vector3.zero);
        var fin = MeshTools.Lathe("RocketFin", P(-0.45f, 0f), P(-0.4f, 0.2f), P(-0.1f, 0.26f), P(0.35f, 0.1f), P(0.5f, 0f));
        for (int i = 0; i < 3; i++)
        {
            var f = MeshTools.Object3D("Fin", g.transform, fin, cream, Quaternion.Euler(i * 120f, 0f, 0f) * new Vector3(-0.72f, 0.45f, 0f), new Vector3(i * 120f, 0f, 0f), new Vector3(0.8f, 1.2f, 0.3f));
            f.name = "Fin" + i;
        }
        if (jets == null) return g;
        var at2 = pos + Vector3.left * (1.05f * size);
        var fire = MeshTools.Lathe("Jet", P(0f, 0.22f), P(-0.4f, 0.3f), P(-1.1f, 0.16f), P(-1.9f, 0f));
        MeshTools.Object3D("Fire", jets, fire, Toon("JetFire", Color.black, 0f, 0f, new Color(1f, 0.4f, 0.04f)), at2, Vector3.zero, Vector3.one * size);
        MeshTools.Object3D("Core", jets, fire, Toon("JetCore", Color.black, 0f, 0f, new Color(1f, 0.8f, 0.25f)), at2 + new Vector3(0f, 0f, -0.16f * size), Vector3.zero, new Vector3(0.6f, 0.6f, 0.6f) * size);
        return g;
    }

    // A soft cloud made of four balls.
    static GameObject Puffs(Material m, float size)
    {
        var cloud = new GameObject("Cloud");
        Part(PrimitiveType.Sphere, cloud, m, new Vector3(-1.3f, -0.25f, 0f), new Vector3(1.9f, 1.4f, 1.4f), 0f);
        Part(PrimitiveType.Sphere, cloud, m, new Vector3(-0.3f, 0.3f, 0f), new Vector3(2.1f, 2.1f, 1.7f), 0f);
        Part(PrimitiveType.Sphere, cloud, m, new Vector3(0.8f, 0.05f, 0f), new Vector3(1.8f, 1.7f, 1.5f), 0f);
        Part(PrimitiveType.Sphere, cloud, m, new Vector3(1.6f, -0.35f, 0f), new Vector3(1.5f, 1.1f, 1.2f), 0f);
        foreach (var r in cloud.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cloud.transform.localScale = Vector3.one * size;
        return cloud;
    }

    static void MakePickup(string name, Pickup.Kind kind, int index, Color colour, GameObject visual, float radius)
    {
        var root = new GameObject(name);
        visual.transform.SetParent(root.transform, false);
        var col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = radius;
        var p = root.AddComponent<Pickup>();
        p.kind = kind; p.fruitIndex = index; p.colour = colour; p.visual = visual.transform;
        if (kind == Pickup.Kind.Ring) p.spinSpeed = 0f;
        if (kind == Pickup.Kind.Coin) p.spinSpeed = 200f;
        SavePrefab(root, name);
    }

    static GameObject MakeHazard(string name, Hazard.Kind kind, float radius, GameObject visual)
    {
        var root = new GameObject(name);
        visual.transform.SetParent(root.transform, false);
        var col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = radius;               // a little smaller than the model, so near misses feel fair
        root.AddComponent<Hazard>().kind = kind;
        return root;
    }

    public static GameObject Part(PrimitiveType type, GameObject parent, Material m, Vector3 pos, Vector3 scale, float roll)
    {
        var g = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent.transform, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    public static ParticleSystem MakeParticles(string name, Transform parent, float life, float speed, float size, Color colour, float rate)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = colour;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission; emission.rateOverTime = rate;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.2f;
        var shrink = ps.sizeOverLifetime; shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Particle();
        return ps;
    }

    // ---------- data ----------
    static T Asset<T>(string name, Action<T> setup) where T : ScriptableObject
    {
        string path = $"{Root}/Data/{name}.asset";
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a != null) return a;
        a = ScriptableObject.CreateInstance<T>();
        setup(a);
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    static GameCatalog MakeData()
    {
        var dinos = new[]
        {
            Dino("Rexy", "TRex", 0, 3.8f, 1f, new Vector2(0.4f, 0.74f), d => d.perkText = "A good all-rounder"),
            Dino("Dash", "Velociraptor", 300, 3.2f, 0.68f, new Vector2(0.42f, 0.68f), d => { d.perkText = "Climbs faster"; d.perk = UpgradeType.RocketPower; d.perkLevels = 2; }),
            Dino("Trixie", "Triceratops", 600, 3.2f, 0.9f, new Vector2(0.55f, 0.5f), d => { d.perkText = "Starts with a shield"; d.startsWithShield = true; }),
            Dino("Melody", "Parasaurolophus", 900, 3.6f, 0.75f, new Vector2(0.5f, 0.5f), d => { d.perkText = "Stronger fruit magnet"; d.perk = UpgradeType.FruitMagnet; d.perkLevels = 4; }),
            Dino("Spike", "Stegosaurus", 1300, 3.6f, 0.85f, new Vector2(0.5f, 0.62f), d => { d.perkText = "Bigger fuel tank"; d.perk = UpgradeType.FuelTank; d.perkLevels = 4; }),
            Dino("Titan", "Apatosaurus", 2000, 3.2f, 0.68f, new Vector2(0.5f, 0.6f), d => { d.perkText = "Earns 50% more coins"; d.coinMultiplier = 1.5f; d.menuDistance = 1.45f; })
        };

        var levels = MakeLevels();

        var upgrades = new[]
        {
            Upgrade(UpgradeType.FuelTank, "Fuel Tank", "+0.3 s fuel", "Tank", 50, 0.3f),
            Upgrade(UpgradeType.RocketPower, "Rocket Power", "+0.8 m/s climb", "Flame", 60, 0.8f),
            Upgrade(UpgradeType.FruitMagnet, "Fruit Magnet", "+0.5 m reach", "Magnet", 40, 0.5f),
            Upgrade(UpgradeType.GlideWings, "Glide Wings", "Slower falling", "Wing", 40, 0.35f)
        };

        Mission M(string text, Stat stat, int target, int reward) => new Mission { text = text, stat = stat, target = target, reward = reward };
        var missions = new[]
        {
            M("Eat 20 fruits", Stat.Fruit, 20, 40), M("Collect 30 coins in the air", Stat.Coins, 30, 50), M("Make 2 combo blasts", Stat.Combos, 2, 60),
            M("Do 3 perfect jumps", Stat.Perfects, 3, 80), M("Win 3 levels", Stat.Wins, 3, 100), M("Grab 4 power-ups", Stat.Powers, 4, 100),
            M("Fly 150 m high", Stat.Height, 150, 150), M("Win 3 times without a hit", Stat.CleanWins, 3, 200), M("Make 15 combo blasts", Stat.Combos, 15, 200),
            M("Fly through 12 rings", Stat.Rings, 12, 200), M("Eat 250 fruits", Stat.Fruit, 250, 300), M("Fly 240 m high", Stat.Height, 240, 500)
        };
        var rexyCfg = Asset<RexyConfig>("RexyConfig", c => { });
        var catalog = Asset<GameCatalog>("GameCatalog", c => { c.rexy = rexyCfg; c.levels = levels; c.upgrades = upgrades; c.dinos = dinos; c.missions = missions; });
        catalog.levels = levels;               // keep the level list in step with the code, even for an old catalog
        SetDailyRewards(catalog);
        return catalog;
    }

    // The wheel's prizes, clockwise from the top, in the same order as the colours in Wheel.png.
    // Weights add up to 100, so each one is also the chance in percent.
    public static void SetDailyRewards(GameCatalog catalog)
    {
        SpinPrize P(PrizeKind kind, int amount, int weight) => new SpinPrize { kind = kind, amount = amount, weight = weight };
        catalog.spinPrizes = new[]
        {
            P(PrizeKind.Coins, 50, 22), P(PrizeKind.Shield, 1, 13), P(PrizeKind.Coins, 100, 17), P(PrizeKind.DoubleCoins, 1, 10),
            P(PrizeKind.Coins, 75, 17), P(PrizeKind.Turbo, 1, 13), P(PrizeKind.Coins, 150, 6), P(PrizeKind.Coins, 500, 2)
        };
        catalog.dailyGifts = new[] { 50, 75, 100, 125, 150, 200, 400 };
        EditorUtility.SetDirty(catalog);
    }

    // ---------- levels ----------
    // Ten levels in play order: two on each part of the island. The second one in each part is a
    // harder return visit with a new look, so the curve rises in steps with a calmer level in between.
    // Assets are only created if missing, so balancing done in the Inspector is kept.
    public static LevelConfig[] MakeLevels() => new[]
    {
        // Jungle
        Level("Level01_JungleJump", "Jungle Jump", "Catch fruit to refuel!", 100, 10, 50, l =>
        {
            Look(l, "2F9BE6", "C9F1FA", "8CC63F", "6BAE9C", "FFFFFF", "FFF4DC");
            l.spacing = 9.5f; l.spacingGrowth = 1.04f; l.coinChance = 0.7f; l.powerChance = 0.06f;
            l.decor = Pieces("Palm1", "Palm2", "Palm1", "Bush", "PlantBig", "Fern");
            l.animals = Pieces("Apatosaurus", "Parasaurolophus", "Triceratops");
        }),
        Level("Level02_FruitGrove", "Fruit Grove", "Bubbles and stars give you powers!", 115, 10, 60, l =>
        {
            Look(l, "3AA6D8", "FFE9B8", "9CCB45", "7BAF8A", "FFF8EC", "FFE6B0");
            l.spacing = 9.5f; l.spacingGrowth = 1.04f; l.twinChance = 0.7f; l.coinChance = 0.7f; l.powerChance = 0.14f;
            l.decor = Pieces("Palm2", "PlantBig", "Palm1", "Fern", "Bush", "Palm2");
            l.animals = Pieces("Parasaurolophus", "Triceratops");
        }),
        // Pine forest
        Level("Level03_RainyRidge", "Rainy Ridge", "Dodge the angry rain clouds!", 130, 10, 80, l =>
        {
            Look(l, "4A7FA8", "C4DDE2", "5FA552", "5C8088", "DCE6EC", "E4EEF4");
            l.spacing = 10f; l.coinChance = 0.65f;
            l.hazards = new[] { Rule("RainCloud", 25, 0.45f) };
            l.decor = Pieces("Pine", "Pine", "Pine", "Rock", "Bush", "Mushroom", "Fern");
            l.animals = Pieces("Stegosaurus", "Parasaurolophus");
        }),
        Level("Level04_MistyPines", "Misty Pines", "Storm clouds hide in the mist!", 145, 11, 100, l =>
        {
            Look(l, "6C8A94", "D4DEDA", "4E8A5A", "6E8C8C", "E6ECEA", "E8EEEC");
            l.spacing = 10f; l.spacingGrowth = 1.05f; l.coinChance = 0.65f;
            l.hazards = new[] { Rule("RainCloud", 20, 0.5f), Rule("Pterodactyl", 100, 0.15f) };
            l.decor = Pieces("Pine", "Pine", "Mushroom", "Fern", "Pine", "Rock");
            l.animals = Pieces("Stegosaurus", "Apatosaurus");
        }),
        // Desert canyon
        Level("Level05_PteroCanyon", "Ptero Canyon", "Pterodactyls fly up and down!", 160, 12, 120, l =>
        {
            Look(l, "3E9AD2", "FFE2AE", "EBAE5C", "CC7A50", "FFF4E0", "FFE8BE");
            l.spacing = 10f; l.spacingGrowth = 1.045f; l.coinChance = 0.65f;
            l.hazards = new[] { Rule("Pterodactyl", 25, 0.35f), Rule("RainCloud", 100, 0.1f) };
            l.decor = Pieces("Cactus", "Cactus", "Mesa", "Rock", "Cactus", "Bone", "Rock");
            l.animals = Pieces("Triceratops", "Velociraptor");
        }),
        Level("Level06_SunsetMesa", "Sunset Mesa", "Whirlwinds drag you down. Fly around!", 175, 13, 130, l =>
        {
            Look(l, "F08A5D", "FFD39A", "D98E4E", "B05A48", "FFE2C8", "FFC890");
            l.spacing = 10.5f; l.spacingGrowth = 1.05f; l.coinChance = 0.7f; l.ringChance = 0.1f;
            l.hazards = new[] { Rule("Whirlwind", 20, 0.3f), Rule("Pterodactyl", 20, 0.35f), Rule("Meteor", 110, 0.15f) };
            l.decor = Pieces("Mesa", "Cactus", "Rock", "Cactus", "Bone", "Mesa");
            l.animals = Pieces("Velociraptor", "Triceratops");
        }),
        // Beach
        Level("Level07_CrystalCoast", "Crystal Coast", "Fly through rings for a boost!", 190, 12, 140, l =>
        {
            Look(l, "1C9AD0", "C4F8F0", "F4DC94", "58B0AC", "FFFFFF", "FFF6DC");
            l.spacing = 12.5f; l.spacingGrowth = 1.08f; l.coinChance = 0.85f; l.ringChance = 0.28f;
            l.hazards = new[] { Rule("RainCloud", 40, 0.35f), Rule("Pterodactyl", 110, 0.2f) };
            l.decor = Pieces("Palm2", "Palm1", "Palm2", "Bush", "Rock");
            l.animals = Pieces("Apatosaurus", "Velociraptor");
            l.seaStart = 16f;
        }),
        Level("Level08_MoonlitLagoon", "Moonlit Lagoon", "Follow the rings through the night!", 215, 14, 200, l =>
        {
            Look(l, "1B2A5C", "4A6FA8", "C9B98A", "2E4E6E", "AFC0DC", "A8C0FF");
            l.spacing = 12.5f; l.spacingGrowth = 1.07f; l.coinChance = 0.85f; l.ringChance = 0.3f; l.powerChance = 0.1f;
            l.hazards = new[] { Rule("RainCloud", 30, 0.3f), Rule("Whirlwind", 50, 0.2f), Rule("Pterodactyl", 70, 0.3f), Rule("Meteor", 150, 0.15f) };
            l.decor = Pieces("Palm2", "Palm1", "Bush", "Rock", "Palm1");
            l.animals = Pieces("Apatosaurus", "Parasaurolophus");
            l.seaStart = 16f;
        }),
        // Volcano
        Level("Level09_MeteorMountain", "Meteor Mountain", "Watch out for falling meteors!", 240, 15, 300, l =>
        {
            Look(l, "54286C", "FF9A62", "8A5A66", "5E3858", "F0AC98", "FFC49C");
            l.spacing = 12.5f; l.spacingGrowth = 1.06f; l.coinChance = 0.7f; l.ringChance = 0.18f; l.powerChance = 0.1f;
            l.hazards = new[] { Rule("Meteor", 25, 0.5f), Rule("Pterodactyl", 90, 0.3f), Rule("RainCloud", 140, 0.2f) };
            l.decor = Pieces("Rock", "Pine", "Rock", "Bone", "Mushroom");
            l.animals = Pieces("Triceratops", "Stegosaurus");
            l.volcano = l.climaxMusic = true;
        }),
        Level("Level10_VolcanoSummit", "Volcano Summit", "The final climb! Reach the summit!", 270, 18, 400, l =>
        {
            Look(l, "2A1030", "FF6A3A", "5A3A44", "3E2438", "D88A7A", "FFB080");
            l.spacing = 12f; l.spacingGrowth = 1.055f; l.coinChance = 0.7f; l.ringChance = 0.15f; l.powerChance = 0.12f;
            l.hazards = new[] { Rule("Meteor", 20, 0.55f), Rule("Pterodactyl", 70, 0.35f), Rule("Whirlwind", 90, 0.2f), Rule("RainCloud", 130, 0.25f) };
            l.decor = Pieces("Rock", "Bone", "Rock", "Mushroom", "Rock");
            l.animals = Pieces("Velociraptor", "Stegosaurus");
            l.volcano = l.climaxMusic = true;
        })
    };

    // Fills the prefab list from the Prefabs folder, for tools that run without rebuilding the art.
    public static void LoadSavedPrefabs()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { Root + "/Prefabs" }))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
            if (!Prefabs.ContainsKey(prefab.name)) Prefabs[prefab.name] = prefab;
        }
    }

    static GameObject[] Pieces(params string[] names) => names.Select(n => Prefabs[n]).ToArray();

    static LevelConfig.HazardRule Rule(string prefab, float from, float chance) =>
        new LevelConfig.HazardRule { prefab = Prefabs[prefab].GetComponent<Hazard>(), startHeight = from, chance = chance };

    static void Look(LevelConfig l, string top, string bottom, string ground, string mountains, string clouds, string sun)
    {
        l.skyTop = Hex(top); l.skyBottom = Hex(bottom); l.ground = Hex(ground); l.mountains = Hex(mountains); l.clouds = Hex(clouds); l.sun = Hex(sun);
    }

    static LevelConfig Level(string file, string title, string hint, float goal, int coins, int bonus, Action<LevelConfig> more) =>
        Asset<LevelConfig>(file, l =>
        {
            l.levelName = title; l.hint = hint; l.goalHeight = goal; l.coinsForStar = coins; l.winBonus = bonus;
            more(l);
        });

    static UpgradeData Upgrade(UpgradeType type, string title, string effect, string icon, int cost, float value) =>
        Asset<UpgradeData>("Upgrade_" + type, u =>
        {
            u.type = type; u.upgradeName = title; u.effect = effect; u.icon = Icon(icon); u.baseCost = cost; u.valuePerLevel = value;
        });

    // ---------- dinosaurs ----------
    // Builds the animated prefab with eyes, straps and a place for the rocket, plus its shop portrait.
    static DinoData Dino(string title, string file, int cost, float height, float packSize, Vector2 eye, Action<DinoData> perk)
    {
        var controller = MakeAnimator(file);
        var go = Wrap(file, height, yaw: 90f, outline: 0.055f, smooth: true);
        var animator = go.GetComponentInChildren<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        AddEyes(go, eye);

        // The same dinosaur without straps and much bigger walks around in the background.
        var wild = Object.Instantiate(go);
        wild.transform.localScale *= file == "Apatosaurus" ? 2.6f : 1.25f;
        SavePrefab(wild, file);

        AddHarness(go, packSize);
        var portrait = Portrait(go, file);
        go.transform.GetChild(0).localPosition += Vector3.down;   // Rexy's centre is 1 m above his feet
        var prefab = SavePrefab(go, "Player" + file);
        return Asset<DinoData>("Dino_" + title, d =>
        {
            d.dinoName = title; d.cost = cost; d.model = prefab; d.portrait = portrait; d.packSize = packSize;
            perk(d);
        });
    }

    // Points of the body that follow the given bones.
    static Vector3[] BonePoints(GameObject go, params string[] bones) => BonePoints(go, n => bones.Contains(n));

    static Vector3[] BonePoints(GameObject go, Func<string, bool> wanted)
    {
        var skin = go.GetComponentInChildren<SkinnedMeshRenderer>();
        var weights = skin.sharedMesh.boneWeights;
        return WorldPoints(skin).Where((p, i) => wanted(skin.bones[weights[i].boneIndex0].name)).ToArray();
    }

    static Transform Bone(GameObject go, string name) => go.GetComponentsInChildren<Transform>().First(t => t.name == name);

    // Big cartoon eyes. "eye" says how far along and how high up the head they sit, 0..1.
    static void AddEyes(GameObject go, Vector2 eye)
    {
        var head = BonePoints(go, "Head");
        Bounds b = Box(head);
        float x = Mathf.Lerp(b.min.x, b.max.x, eye.x), y = Mathf.Lerp(b.min.y, b.max.y, eye.y);
        float wide = head.OrderBy(p => new Vector2(p.x - x, p.y - y).sqrMagnitude).Take(8).Max(p => Mathf.Abs(p.z));
        float size = Mathf.Clamp(b.size.y * 0.26f, 0.2f, 0.34f);
        foreach (int side in new[] { -1, 1 })
        {
            var root = new GameObject("Eye");
            root.transform.position = new Vector3(x, y, side * (wide - size * 0.12f));
            Part(PrimitiveType.Sphere, root, Toon("DinoEye", Color.white, 0.03f), Vector3.zero, new Vector3(size, size * 1.1f, size * 0.7f), 0f);
            Part(PrimitiveType.Sphere, root, Toon("Ink", new Color(0.1f, 0.06f, 0.12f), 0f, 0.6f), new Vector3(size * 0.14f, 0f, side * size * 0.24f), new Vector3(size * 0.55f, size * 0.65f, size * 0.3f), 0f);
            Part(PrimitiveType.Sphere, root, Toon("EyeWhite", Color.white), new Vector3(size * 0.22f, size * 0.15f, side * size * 0.37f), Vector3.one * size * 0.18f, 0f);
            root.transform.SetParent(Bone(go, "Head"), true);
        }
    }

    // Two straps around the body and an anchor on the spine, all children of the Torso bone.
    static void AddHarness(GameObject go, float packSize)
    {
        var body = BonePoints(go, n => !new[] { "UpLeg", "LowLeg", "Foot", "Tail", "Head", "Neck", "Arm", "Hand", "Palm", "Finger" }.Any(n.Contains));
        var torso = Bone(go, "Torso");
        Bounds all = Box(body);
        float middle = Mathf.Lerp(all.min.x, all.max.x, 0.5f), gap = 0.34f * packSize;
        Bounds Slice(float x) => Box(body.OrderBy(p => Mathf.Abs(p.x - x)).Take(Mathf.Max(30, body.Length / 3)));
        Bounds behind = Slice(middle - gap * 1.5f), front = Slice(middle + gap * 1.5f), centre = Slice(middle);
        float slope = Mathf.Clamp(Mathf.Atan2(front.max.y - behind.max.y, gap * 3f) * Mathf.Rad2Deg, -10f, 14f);

        var anchor = new GameObject("PackAnchor").transform;
        anchor.SetPositionAndRotation(new Vector3(middle, centre.max.y, 0f), Quaternion.Euler(0f, 0f, slope));
        anchor.SetParent(torso, true);

        var leather = Toon("Strap", Hex("7A4630"), 0.03f);
        foreach (int side in new[] { -1, 1 })
        {
            Bounds s = Slice(middle + side * gap);
            var strap = MeshTools.Object3D("Strap", null, MeshTools.Torus("Strap", 1f, 0.07f), leather, new Vector3(middle + side * gap, s.center.y, 0f), new Vector3(0f, 0f, slope), new Vector3(1.6f, s.extents.y * 1.02f, s.extents.z * 1.04f));
            strap.transform.SetParent(torso, true);
        }
    }

    static AnimatorController MakeAnimator(string file)
    {
        string path = $"{Root}/Art/Generated/{file}.controller";
        AssetDatabase.DeleteAsset(path);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        var clips = AssetDatabase.LoadAllAssetsAtPath(Models + file + ".glb").OfType<AnimationClip>().ToArray();
        foreach (var name in new[] { "Idle", "Walk", "Run", "Attack", "Death" })
        {
            var clip = Object.Instantiate(clips.First(c => c.name.EndsWith("_" + name)));   // a copy, so looping can be changed
            clip.name = name;
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = name != "Death";
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.AddObjectToAsset(clip, controller);
            controller.AddMotion(clip).name = name;    // the first one, Idle, is the default state
        }
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();        // must be on disk before the next import, or the states are lost
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
    }

    // Puts one portrait pixel on a round sky-blue badge with a dark ring.
    static Color Badge(Color c, int x, int y, int size)
    {
        float r = new Vector2(x - size / 2f, y - size / 2f).magnitude / (size / 2f);
        if (r > 0.985f) return new Color(Palette.Choco.r, Palette.Choco.g, Palette.Choco.b, 0f);
        if (r > 0.9f) return Palette.Choco;
        if (r > 0.84f) return Palette.Cream;
        c = Color.Lerp(Color.Lerp(Hex("8ADCEC"), Hex("D6F6FA"), 1f - (float)y / size), c, c.a);
        c.a = 1f;
        return c;
    }

    // Photographs the dinosaur's face for the shop, the map and the height meter.
    static Sprite Portrait(GameObject dino, string file)
    {
        const int Size = 1024, Layer = 31;
        foreach (var t in dino.GetComponentsInChildren<Transform>()) t.gameObject.layer = Layer;
        Bounds face = Box(BonePoints(dino, "Head"));
        var camGo = new GameObject("PortraitCam");
        var cam = camGo.AddComponent<Camera>();
        cam.cullingMask = 1 << Layer;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.clear;
        cam.orthographic = true;
        // Zoom in on the face: that is what players remember.
        cam.orthographicSize = Mathf.Max(0.85f, face.extents.x * 1.35f);
        Vector3 look = face.center - new Vector3(0.3f, 0.35f, 0f) * cam.orthographicSize;
        camGo.transform.position = look + new Vector3(7f, 3f, -20f);
        camGo.transform.LookAt(look);
        var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
        RenderTexture.active = null;
        cam.targetTexture = null;
        tex.SetPixels(tex.GetPixels().Select((c, i) => Badge(c, i % Size, i / Size, Size)).ToArray());
        Object.DestroyImmediate(camGo);
        foreach (var t in dino.GetComponentsInChildren<Transform>()) t.gameObject.layer = 0;

        string path = $"{Root}/Art/Generated/{file}_Portrait.png";
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = true;
        imp.maxTextureSize = 512;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
