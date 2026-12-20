using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Rexy's whole run: wait -> run-up -> fly (thrust / glide) -> ended.
// Input is read in Update, physics happens in FixedUpdate.
[RequireComponent(typeof(Rigidbody))]
public class RexyController : MonoBehaviour
{
    public enum State { Ready, Running, Flying, Ended }

    const int ComboSize = 3;
    const float GroundCheckDelay = 0.2f;   // ignore the ground just after the jump
    const float FellOffWorldY = -5f;

    public RexyConfig cfg;
    public LevelConfig level;
    public TimingBar timingBar;

    public event Action<bool> RunEnded;    // true = won

    public State Current { get; private set; } = State.Ready;
    public float Fuel { get; private set; }
    public float Height => Mathf.Max(0f, transform.position.y - startPos.y);
    public float Distance => Mathf.Max(0f, transform.position.x - cfg.runUpLength);
    public float MaxHeight { get; private set; }
    public int ComboCount { get; private set; }
    public int ComboColour { get; private set; } = -1;
    public bool IsThrusting { get; private set; }
    public bool IsGliding { get; private set; }
    public Vector3 Velocity => rb.linearVelocity;

    Rigidbody rb;
    Vector3 startPos;
    bool holding;
    float jumpTime;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;             // gravity comes from the config instead
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionZ;
        startPos = transform.position;
        Fuel = cfg.fuelMax;
    }

    void Update()
    {
        ReadInput(out bool pressed, out holding);

        if (Current == State.Ready && pressed)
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

    // Touch or mouse, plus Space for testing in the Editor.
    static void ReadInput(out bool pressed, out bool held)
    {
        var pointer = Pointer.current;
        var keys = Keyboard.current;
        pressed = (pointer != null && pointer.press.wasPressedThisFrame) || (keys != null && keys.spaceKey.wasPressedThisFrame);
        held = (pointer != null && pointer.press.isPressed) || (keys != null && keys.spaceKey.isPressed);
    }

    void FixedUpdate()
    {
        if (Current == State.Running) rb.linearVelocity = new Vector3(cfg.runSpeed, 0f, 0f);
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
        Juice.Instance.Jump(transform.position, result);
    }

    void Fly()
    {
        rb.AddForce(Vector3.down * cfg.gravity, ForceMode.Acceleration);
        float vy = rb.linearVelocity.y;

        IsThrusting = holding && Fuel > 0f;
        IsGliding = holding && Fuel <= 0f && vy < 0f;

        if (IsThrusting)
        {
            Fuel = Mathf.Max(0f, Fuel - Time.fixedDeltaTime);
            if (vy < cfg.maxRiseSpeed) rb.AddForce(Vector3.up * cfg.thrust, ForceMode.Acceleration);
        }
        else if (IsGliding && vy < -cfg.glideFallSpeed)
        {
            rb.AddForce(Vector3.up * cfg.glideBrake, ForceMode.Acceleration);
        }

        MaxHeight = Mathf.Max(MaxHeight, Height);
        if (Height >= level.goalHeight) EndRun(true);
        else if (transform.position.y < FellOffWorldY) EndRun(false);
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

    // Three fruits of the same colour in a row = combo. A different colour starts again at 1.
    public void EatFruit(int colourIndex, Color colour)
    {
        if (Current != State.Flying) return;
        AddFuel(cfg.fruitFuel);
        ComboCount = colourIndex == ComboColour ? ComboCount + 1 : 1;
        ComboColour = colourIndex;

        bool combo = ComboCount >= ComboSize;
        if (combo)
        {
            ComboCount = 0;
            ComboColour = -1;
            AddFuel(cfg.comboFuel);
            SetRiseSpeed(Mathf.Max(rb.linearVelocity.y, cfg.comboBoost));
        }
        Juice.Instance.Fruit(transform.position, colour, combo);
    }

    public void HitCloud()
    {
        if (Current != State.Flying) return;
        Fuel = Mathf.Max(0f, Fuel - cfg.cloudFuelLoss);
        SetRiseSpeed(-cfg.cloudKnockDown);
        Juice.Instance.CloudHit(transform.position);
    }

    void AddFuel(float seconds) => Fuel = Mathf.Min(cfg.fuelMax, Fuel + seconds);

    void SetRiseSpeed(float vy) => rb.linearVelocity = new Vector3(cfg.runSpeed, vy, 0f);
}
