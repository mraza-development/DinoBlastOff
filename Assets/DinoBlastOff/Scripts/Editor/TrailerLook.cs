using System.Collections.Generic;
using System.Reflection;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Editor tool, used by TrailerRecorder. The film look of a shot: an extra Cinemachine camera, a field of
// moving grass, leaves or sparks in the wind, soft focus and colour. It only exists while recording,
// so nothing of this ends up in the game.
public class TrailerLook
{
    readonly Transform host;
    readonly Material leafMaterial;
    readonly ParticleSystem leaves;
    readonly VolumeProfile profile;
    readonly Volume volume;
    readonly List<Transform> grass = new List<Transform>();

    TrailerRecorder.Shot shot;
    RexyController rexy;
    CinemachineCamera camera;
    CinemachineFollow follow;
    DepthOfField focus;
    Juice juice;

    public TrailerLook(GameObject parent)
    {
        host = new GameObject("Look").transform;
        Object.DontDestroyOnLoad(host.gameObject);
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume = host.gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;                     // above the game's own look
        volume.sharedProfile = profile;

        leafMaterial = new Material(AssetBuilder.LoadOrMake("Grass", "Dino Blast-Off/Toon"));
        leaves = new GameObject("Leaves").AddComponent<ParticleSystem>();
        leaves.transform.SetParent(host, false);
        var main = leaves.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 7f;
        main.startSpeed = 0f;
        main.maxParticles = 3000;
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        var shape = leaves.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        var wind = leaves.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = new ParticleSystem.MinMaxCurve(-5f, -2.5f);
        wind.y = new ParticleSystem.MinMaxCurve(-0.7f, 0.5f);
        wind.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);
        var swirl = leaves.noise;
        swirl.enabled = true; swirl.strength = 1.3f; swirl.frequency = 0.25f;
        var turn = leaves.rotationOverLifetime;
        turn.enabled = true; turn.separateAxes = true;
        turn.x = turn.y = turn.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        var drawn = leaves.GetComponent<ParticleSystemRenderer>();
        drawn.renderMode = ParticleSystemRenderMode.Mesh;
        drawn.mesh = Leaf();
        drawn.alignment = ParticleSystemRenderSpace.World;
        drawn.sharedMaterial = leafMaterial;
    }

    // A small bent leaf.
    static Mesh Leaf()
    {
        var m = new Mesh { vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0f, 0.12f, 0.22f), new Vector3(0.5f, 0f, 0f), new Vector3(0f, 0.12f, -0.22f) } };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // Called just after the scene for the shot has loaded.
    public void Begin(TrailerRecorder.Shot next)
    {
        shot = next;
        rexy = Object.FindAnyObjectByType<RexyController>();
        juice = Object.FindAnyObjectByType<Juice>();
        grass.Clear();
        camera = null;

        profile.components.Clear();
        focus = null;
        if (shot.grade)
        {
            var colour = profile.Add<ColorAdjustments>();
            colour.saturation.Override(shot.saturation); colour.contrast.Override(shot.contrast); colour.postExposure.Override(shot.exposure);
            var tone = profile.Add<SplitToning>();
            tone.shadows.Override(Colour(shot.shadows)); tone.highlights.Override(Colour(shot.highlights));
            profile.Add<Vignette>().intensity.Override(0.34f);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.9f); bloom.threshold.Override(0.85f); bloom.scatter.Override(0.75f);
            var grain = profile.Add<FilmGrain>(); grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.25f);
            if (shot.blur > 0f)
            {
                focus = profile.Add<DepthOfField>();
                focus.mode.Override(DepthOfFieldMode.Bokeh);
                focus.focalLength.Override(shot.blur); focus.aperture.Override(4f);
            }
        }
        profile.isDirty = true;

        var emission = leaves.emission;
        emission.rateOverTime = shot.leaves;
        leaves.Clear();
        if (shot.leaves > 0f)
        {
            var c = Colour(shot.leafColour);
            leafMaterial.SetColor("_BaseColor", c);
            leafMaterial.SetColor("_EmissionColor", c * shot.leafGlow);
            var main = leaves.main;
            main.startSize = new ParticleSystem.MinMaxCurve(shot.leafSize * 0.5f, shot.leafSize);
        }

        if (shot.clear) Clear();
        if (shot.grass > 0) GrowGrass();
        if (shot.noRocket) Object.FindAnyObjectByType<RexyVisual>().packHolder.localScale = Vector3.zero;
        if (shot.camFrom.Length == 7)
        {
            var go = new GameObject("CM Trailer");
            camera = go.AddComponent<CinemachineCamera>();
            follow = go.AddComponent<CinemachineFollow>();
            go.AddComponent<CinemachineImpulseListener>();
            follow.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            follow.TrackerSettings.PositionDamping = Vector3.zero;
            camera.Follow = rexy.transform;
            camera.Priority = 100;
            camera.Lens.NearClipPlane = 0.1f; camera.Lens.FarClipPlane = 400f;
            Object.FindAnyObjectByType<CinemachineBrain>().DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }
        Move(0f, 0f);
    }

    static Color Colour(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.grey;

    static List<Transform> Plants(World world) =>
        (List<Transform>)typeof(World).GetField("decor", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(world);

    static void Clear()
    {
        var plants = Plants(Object.FindAnyObjectByType<World>());
        foreach (var p in plants) p.gameObject.SetActive(false);
    }

    // Tufts join the game's own list of plants, so they roll past the walking dino like the rest.
    void GrowGrass()
    {
        var world = Object.FindAnyObjectByType<World>();
        var decor = Plants(world);
        for (int i = 0; i < shot.grass; i++)
        {
            float z = Random.Range(shot.grassFront, 34f);
            if (Mathf.Abs(z) < 3f) z = shot.grassFront < -4f && z < 0f ? -4f : Random.Range(3f, 6f);           // keep the path free
            var t = Object.Instantiate(world.grassPrefab, world.transform).transform;
            t.SetPositionAndRotation(new Vector3(rexy.transform.position.x + Random.Range(-60f, 90f), 0f, z), Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f));
            t.localScale = Vector3.one * (z < 0f ? Random.Range(0.35f, 0.6f) : Random.Range(1f, 1.9f));   // low in front of the dino
            decor.Add(t);
            grass.Add(t);
        }
    }

    // progress 0 to 1 goes from the first camera position to the second. Each is written as
    // distance from the dino (x, y, z), then tilt, turn, roll and lens angle.
    public void Move(float progress, float time)
    {
        if (camera != null)
        {
            float Mix(int i) => Mathf.Lerp(shot.camFrom[i], shot.camTo[i], progress);
            follow.FollowOffset = new Vector3(Mix(0), Mix(1), Mix(2));
            float Hand(float line) => (Mathf.PerlinNoise(time * 0.45f, line) - 0.5f) * 1.1f;   // a camera held by a person
            camera.transform.rotation = Quaternion.Euler(Mix(3) + Hand(3f), Mix(4) + Hand(9f), Mix(5) + Hand(15f) * 0.6f);
            camera.Lens.FieldOfView = Mix(6);
            if (focus != null) focus.focusDistance.Override(follow.FollowOffset.magnitude);
        }
        foreach (var g in grass)
        {
            float gust = Mathf.Sin(time * 2.1f + g.position.x * 0.22f + g.position.z * 0.13f);
            g.rotation = Quaternion.Euler(0f, 0f, 9f + gust * 9f);
        }
        if (shot.hideGameUi && juice != null)
            foreach (var pop in juice.GetComponentsInChildren<TextMeshPro>(true)) pop.enabled = false;

        // The leaves come from a big box around what the camera sees.
        var view = Camera.main.transform;
        leaves.transform.position = view.position + view.forward * 14f + Vector3.right * 6f;
        var shape = leaves.shape;
        shape.scale = new Vector3(44f, 20f, 26f);
    }

    public void Remove() => Object.Destroy(host.gameObject);
}
