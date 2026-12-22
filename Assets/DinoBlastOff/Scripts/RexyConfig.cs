using UnityEngine;

// Rexy's base numbers, before shop upgrades. Edit the asset in Assets/DinoBlastOff/Data, not the code.
[CreateAssetMenu(menuName = "Dino Blast-Off/Rexy Config")]
public class RexyConfig : ScriptableObject
{
    [Header("Run-up")]
    public float walkInFrom = -8f;         // Rexy walks onto the road from here
    public float walkSpeed = 4f;
    public float runUpLength = 30f;        // metres of track before the automatic weak jump
    public float runSpeed = 10f;           // m/s, also the forward speed in the air

    [Header("Timing bar (zone sizes are fractions of the bar)")]
    public float needleSpeed = 1.1f;       // full left-right-left sweeps per second
    [Range(0f, 1f)] public float goodZone = 0.4f;
    [Range(0f, 1f)] public float perfectZone = 0.14f;

    [Header("Jump")]
    public float jumpForce = 12f;          // impulse; Rexy's mass is 1, so this is also m/s
    public float perfectMultiplier = 1.3f;
    public float goodMultiplier = 1f;
    public float weakMultiplier = 0.65f;

    [Header("Rocket pack")]
    public float fuelMax = 3f;             // seconds of thrust
    public float thrust = 26f;             // upward acceleration, must beat gravity
    public float maxRiseSpeed = 14f;       // thrust adds nothing above this speed

    [Header("Air")]
    public float gravity = 12f;
    public float glideFallSpeed = 5.5f;    // hold with an empty tank to fall this slowly
    public float minGlideFallSpeed = 2f;   // upgrades cannot make the glide slower than this
    public float glideBrake = 30f;         // how hard the glide slows a fast fall

    [Header("Pickups")]
    public float fruitFuel = 0.65f;        // seconds of fuel per fruit
    public float comboFuel = 1.2f;         // extra fuel for 3 of the same colour in a row
    public float comboBoost = 16f;         // upward speed given by a combo
    public float ringBoost = 20f;          // upward speed given by a boost ring
    public float magnetRadius = 3f;
    public float magnetSpeed = 18f;

    [Header("Power-ups")]
    public float turboTime = 2.5f;         // seconds of free thrust; nothing can hurt Rexy
    public float turboExtraSpeed = 5f;

    [Header("Hazards")]
    public float hitFuelLoss = 0.9f;
    public float hitKnockDown = 5f;        // downward speed after a hit
    public float safeTime = 1f;            // cannot be hit again for this long
    public int closeCallCoins = 3;         // paid for flying just past a hazard
}
