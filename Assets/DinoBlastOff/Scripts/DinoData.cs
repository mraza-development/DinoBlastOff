using UnityEngine;

// A dinosaur the player can buy and play as. Each one has its own small advantage.
[CreateAssetMenu(menuName = "Dino Blast-Off/Dino")]
public class DinoData : ScriptableObject
{
    public string dinoName = "Rexy";
    public string perkText = "A good all-rounder";
    public int cost;
    public Sprite portrait;
    public GameObject model;               // Animator with Idle, Walk, Run, Attack and Death, and a bone child called PackAnchor
    public float menuDistance = 1f;        // long dinosaurs need the menu camera further away
    public float packSize = 1f;

    [Header("Perk")]
    public UpgradeType perk;
    public int perkLevels;                 // counts as this many free upgrade levels
    public bool startsWithShield;
    public float coinMultiplier = 1f;
}