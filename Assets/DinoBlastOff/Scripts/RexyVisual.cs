using UnityEngine;

// Everything the player sees of the dinosaur: model, animation, rocket pack, wings, shield, tilt and blinking.
// The controller moves; this script only looks at it.
public class RexyVisual : MonoBehaviour
{
    const int LevelsPerPackTier = 3;       // the pack evolves at Rocket Power 3 and 6

    public RexyController rexy;
    public GameCatalog catalog;
    public GameObject[] packTiers;         // three rocket packs, weakest first; each has a child called Jets
    public Transform packHolder, wings, shield;
    public ParticleSystem dust;

    [Header("Tilt")]
    public float tiltPerSpeed = 2.2f;
    public float maxTilt = 35f;
    public float tiltSmooth = 8f;

    [Header("Animation speed")]
    public float runRate = 1.25f;
    public float stepTime = 0.22f;         // seconds between footsteps in the run-up
    public float kickRate = 0.7f;          // legs while blasting
    public float panicRate = 1.9f;         // legs while falling

    Animator animator;
    GameObject model;
    Renderer[] parts;
    Transform anchor, jets;                // anchor is a point on the spine, so the pack moves with the body
    RexyController.State shown;
    string clip;
    float tilt, squash, wingSize, shieldSize, nextStep;

    void Start()
    {
        Refresh();
        rexy.RunEnded += won => { if (!won) squash = 0.45f; };
    }

    // Shows the chosen dinosaur and the pack for the current upgrade level. Also used by the shop.
    public void Refresh()
    {
        if (model != null) Destroy(model);
        var dino = catalog.Dino;
        model = Instantiate(dino.model, transform);
        animator = model.GetComponentInChildren<Animator>();
        parts = model.GetComponentsInChildren<Renderer>();
        foreach (var t in model.GetComponentsInChildren<Transform>())
            if (t.name == "PackAnchor") anchor = t;
        packHolder.localScale = Vector3.one * dino.packSize;
        clip = null;

        int tier = Mathf.Min(catalog.UpgradeLevel(UpgradeType.RocketPower) / LevelsPerPackTier, packTiers.Length - 1);
        for (int i = 0; i < packTiers.Length; i++) packTiers[i].SetActive(i == tier);
        jets = packTiers[tier].transform.Find("Jets");
    }

    void Play(string name, float rate)
    {
        animator.speed = rate;
        if (clip == name) return;
        clip = name;
        animator.CrossFadeInFixedTime(name, 0.12f);
    }

    void Update()
    {
        bool flying = rexy.Current == RexyController.State.Flying;
        if (rexy.Current != shown)
        {
            shown = rexy.Current;
            if (flying) squash = -0.35f;   // stretch at take-off
        }
        Animate();

        float wantedTilt = flying ? Mathf.Clamp(rexy.Velocity.y * tiltPerSpeed, -maxTilt, maxTilt) : 0f;
        tilt = Mathf.Lerp(tilt, wantedTilt, tiltSmooth * Time.deltaTime);
        transform.localRotation = Quaternion.Euler(0f, 0f, tilt);

        // Squash and stretch, fading back to normal.
        squash = Mathf.Lerp(squash, 0f, 7f * Time.deltaTime);
        transform.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f);

        // Blink while Rexy cannot be hit again.
        bool visible = !rexy.IsSafe || !flying || Mathf.Repeat(Time.time, 0.16f) < 0.1f;
        foreach (var p in parts) p.enabled = visible;

        wingSize = Mathf.MoveTowards(wingSize, rexy.IsGliding ? 1f : 0f, 6f * Time.deltaTime);
        wings.gameObject.SetActive(wingSize > 0f);
        wings.localScale = new Vector3(1f, 1f, wingSize);
        shieldSize = Mathf.MoveTowards(shieldSize, rexy.HasShield || rexy.IsTurbo ? 1f : 0f, 5f * Time.deltaTime);
        shield.gameObject.SetActive(shieldSize > 0f);
        shield.localScale = Vector3.one * (shieldSize * (4.9f + Mathf.Sin(Time.time * 6f) * 0.12f));
    }

    void Animate()
    {
        switch (rexy.Current)
        {
            case RexyController.State.Walking: Play("Walk", 1.3f); break;
            case RexyController.State.Ready: Play(GameManager.State == GameState.Menu ? "Walk" : "Idle", 1f); break;
            case RexyController.State.Running:
                Play("Run", runRate);
                if (Time.time > nextStep)
                {
                    nextStep = Time.time + stepTime;
                    dust.Emit(5);
                    AudioManager.Instance.Play(Sfx.Land, 0.25f);
                }
                break;
            case RexyController.State.Flying: Play("Run", rexy.IsThrusting ? kickRate : rexy.IsGliding ? 0.4f : panicRate); break;
            case RexyController.State.Ended: Play(GameManager.State == GameState.Won ? "Attack" : "Death", 1f); break;
        }
    }

    // After the animation has moved the bones, put the pack on the dino's back.
    void LateUpdate()
    {
        packHolder.SetPositionAndRotation(anchor.position, anchor.rotation);
        jets.gameObject.SetActive(rexy.IsThrusting);
        jets.localScale = new Vector3(Random.Range(0.8f, 1.25f) * (rexy.IsTurbo ? 1.6f : 1f), 1f, 1f);
    }
}