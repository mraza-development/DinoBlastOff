using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// The dinosaur's whole run: walk in -> wait -> run-up -> fly (thrust / glide) -> ended.
// Input is read in Update, physics happens in FixedUpdate.
[RequireComponent(typeof(Rigidbody))]
public class RexyController : MonoBehaviour
{
    public enum State { Ready, Walking, Running, Flying, Ended }

    const int ComboSize = 3;
    const float GroundCheckDelay = 0.2f;   // ignore the ground just after the jump

    public GameCatalog catalog;
    public TimingBar timingBar;

    public event Action<bool> RunEnded;    // true = won

    public State Current { get; private set; } = State.Ready;
    public float Fuel { get; private set; }
    public float FuelMax { get; private set; }
    public float MagnetRadius { get; private set; }
    public float MaxHeight { get; private set; }
    public int ComboCount { get; private set; }
    public int ComboColour { get; private set; } = -1;
    public int Coins { get; private set; }
    public int Hits { get; private set; }
    public bool IsThrusting { get; private set; }
    public bool IsGliding { get; private set; }
    public bool HasShield { get; private set; }
    public bool IsTurbo => Current == State.Flying && Time.time < turboUntil;
    public bool IsSafe => Time.time < safeUntil;       // just been hit
    public float Height => Mathf.Max(0f, transform.position.y - startPos.y);
    public float Distance => Mathf.Max(0f, transform.position.x - cfg.runUpLength);
    public Vector3 Velocity => rb.linearVelocity;
    public RexyConfig Config => cfg;

    RexyConfig cfg;
    LevelConfig level;
    Rigidbody rb;
    Vector3 startPos;
    bool holding, pressOnButton;
    float jumpTime, safeUntil, turboUntil, thrust, maxRise, glideSpeed;

    void Awake()
    {
        cfg = catalog.rexy;
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;             // gravity comes from the config instead
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;
        startPos = transform.position;
        Fuel = FuelMax = cfg.fuelMax;
    }

    // Called by the GameManager when a run starts: base numbers + shop upgrades.
    public void BeginRun(LevelConfig runLevel)
    {
        level = runLevel;
        Fuel = FuelMax = cfg.fuelMax + catalog.Bonus(UpgradeType.FuelTank);
        maxRise = cfg.maxRiseSpeed + catalog.Bonus(UpgradeType.RocketPower);
        thrust = cfg.thrust + catalog.Bonus(UpgradeType.RocketPower);
        MagnetRadius = cfg.magnetRadius + catalog.Bonus(UpgradeType.FruitMagnet);
        HasShield = catalog.Dino.startsWithShield || SaveSystem.Data.shieldBoosts > 0;
        Current = State.Walking;
        transform.position = rb.position = new Vector3(cfg.walkInFrom, startPos.y, 0f);
        glideSpeed = Mathf.Max(cfg.minGlideFallSpeed, cfg.glideFallSpeed - catalog.Bonus(UpgradeType.GlideWings));
    }

    void Update()
    {
        if (GameManager.State != GameState.Playing) { holding = false; return; }
        ReadInput(out bool pressed);

        if (pressed && (Current == State.Ready || Current == State.Walking))
        {
            Current = State.Running;
            timingBar.Begin(cfg);
        }
        else if (Current == State.Running)
        {
            if (pressed) Jump(timingBar.Stop());
            else if (transform.position.x >= cfg.runUpLength)
            {
                timingBar.Stop();
                Jump(TimingBar.Result.Weak);   // too late: weak jump
            }
        }
    }

    // Touch or mouse, plus Space for testing on a PC. Presses on UI buttons do not count.
    void ReadInput(out bool pressed)
    {
        var pointer = Pointer.current;
        var keys = Keyboard.current;
        bool tap = pointer != null && pointer.press.wasPressedThisFrame;
        if (tap) pressOnButton = EventSystem.current.IsPointerOverGameObject();

        pressed = (tap && !pressOnButton) || (keys != null && keys.spaceKey.wasPressedThisFrame);
        holding = (pointer != null && pointer.press.isPressed && !pressOnButton) || (keys != null && keys.spaceKey.isPressed);
    }

    void FixedUpdate()
    {
        if (Current == State.Walking)
        {
            bool arrived = rb.position.x >= startPos.x;
            rb.linearVelocity = arrived ? Vector3.zero : new Vector3(cfg.walkSpeed, 0f, 0f);
            if (arrived) Current = State.Ready;
        }
        else if (Current == State.Running) rb.linearVelocity = new Vector3(cfg.runSpeed, 0f, 0f);
        else if (Current == State.Flying) Fly();
    }

    void Jump(TimingBar.Result result)
    {
        Current = State.Flying;
        jumpTime = Time.time;

        float multiplier = result == TimingBar.Result.Perfect ? cfg.perfectMultiplier
                         : result == TimingBar.Result.Good ? cfg.goodMultiplier
                         : cfg.weakMultiplier;
        rb.linearVelocity = new Vector3(cfg.runSpeed, 0f, 0f);
        rb.AddForce(Vector3.up * (cfg.jumpForce * multiplier), ForceMode.Impulse);
        if (result == TimingBar.Result.Perfect) Missions.Add(Stat.Perfects);
        Juice.Instance.Jump(transform.position, result);
        UseBoosters();
    }

    // Boosters won on the wheel are used up at take-off, so leaving during the run-up wastes nothing.
    void UseBoosters()
    {
        var save = SaveSystem.Data;
        if (save.shieldBoosts > 0 && !catalog.Dino.startsWithShield) save.shieldBoosts--;
        if (save.turboBoosts > 0)
        {
            save.turboBoosts--;
            turboUntil = Time.time + cfg.turboTime;
        }
        SaveSystem.Save();
    }

    void Fly()
    {
        rb.AddForce(Vector3.down * cfg.gravity, ForceMode.Acceleration);
        float vy = rb.linearVelocity.y;

        IsThrusting = IsTurbo || (holding && Fuel > 0f);
        IsGliding = !IsTurbo && holding && Fuel <= 0f && vy < 0f;

        if (IsThrusting)
        {
            if (!IsTurbo) Fuel = Mathf.Max(0f, Fuel - Time.fixedDeltaTime);
            if (vy < maxRise + (IsTurbo ? cfg.turboExtraSpeed : 0f)) rb.AddForce(Vector3.up * thrust, ForceMode.Acceleration);
        }
        else if (IsGliding && vy < -glideSpeed)
        {
            rb.AddForce(Vector3.up * cfg.glideBrake, ForceMode.Acceleration);
        }

        MaxHeight = Mathf.Max(MaxHeight, Height);
        if (Height >= level.goalHeight) EndRun(true);
    }

    // Stay, not Enter: Rexy is already touching the ground when he jumps.
    void OnCollisionStay(Collision c)
    {
        if (Current == State.Flying && Time.time - jumpTime > GroundCheckDelay) EndRun(false);
    }

    void EndRun(bool won)
    {
        Current = State.Ended;
        IsThrusting = IsGliding = false;
        rb.linearVelocity = Vector3.zero;
        rb.isKinematic = true;
        RunEnded?.Invoke(won);
    }

    // Three fruits of the same kind in a row = combo. A different fruit starts again at 1.
    public void EatFruit(int kind, Color colour)
    {
        AddFuel(cfg.fruitFuel);
        Missions.Add(Stat.Fruit);
        ComboCount = kind == ComboColour ? ComboCount + 1 : 1;
        ComboColour = kind;

        bool combo = ComboCount >= ComboSize;
        if (combo)
        {
            ComboCount = 0;
            ComboColour = -1;
            Missions.Add(Stat.Combos);
            AddFuel(cfg.comboFuel);
            Boost(cfg.comboBoost);
        }
        Juice.Instance.Fruit(transform.position, colour, combo);
    }

    public void TakeCoin()
    {
        Coins++;
        Missions.Add(Stat.Coins);
        Juice.Instance.Coin(transform.position);
    }

    // Flying just past a hazard without touching it.
    public void CloseCall()
    {
        Coins += cfg.closeCallCoins;
        Missions.Add(Stat.Coins, cfg.closeCallCoins);
        Juice.Instance.CloseCall(transform.position, cfg.closeCallCoins);
    }

    public void UseRing()
    {
        Missions.Add(Stat.Rings);
        Boost(cfg.ringBoost);
        Juice.Instance.Ring(transform.position);
    }

    public void TakeShield()
    {
        HasShield = true;
        Missions.Add(Stat.Powers);
        Juice.Instance.Power(transform.position, "SHIELD!", Palette.Teal);
    }

    public void StartTurbo()
    {
        turboUntil = Time.time + cfg.turboTime;
        Boost(0f);                         // stop falling, or a low turbo could still end on the ground
        Missions.Add(Stat.Powers);
        Juice.Instance.Power(transform.position, "TURBO!", Palette.Yellow);
    }

    public void Hit(Hazard.Kind kind)
    {
        // Turbo smashes through, a shield takes one hit.
        if (IsTurbo || HasShield)
        {
            if (!IsTurbo) { HasShield = false; safeUntil = Time.time + cfg.safeTime; }
            Juice.Instance.Block(transform.position);
            return;
        }
        Hits++;
        safeUntil = Time.time + cfg.safeTime;
        Fuel = Mathf.Max(0f, Fuel - cfg.hitFuelLoss);
        SetRiseSpeed(-cfg.hitKnockDown);
        Juice.Instance.Hit(transform.position, kind);
    }

    // Whirlwind: called once on the way in, then every physics step inside it. Turbo flies straight through.
    // A shield does not help, because wind is not a hit.
    public void EnterWind()
    {
        if (!IsTurbo) Juice.Instance.Wind(transform.position);
    }

    public void PushedByWind(float pull)
    {
        if (!IsTurbo) rb.AddForce(Vector3.down * pull, ForceMode.Acceleration);
    }

    void AddFuel(float seconds) => Fuel = Mathf.Min(FuelMax, Fuel + seconds);

    void Boost(float speed) => SetRiseSpeed(Mathf.Max(rb.linearVelocity.y, speed));

    void SetRiseSpeed(float vy) => rb.linearVelocity = new Vector3(cfg.runSpeed, vy, 0f);
}
