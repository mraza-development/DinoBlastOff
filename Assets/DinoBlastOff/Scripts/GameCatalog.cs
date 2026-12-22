using UnityEngine;

// The one list of everything in the game: levels, upgrades and dinosaurs.
[CreateAssetMenu(menuName = "Dino Blast-Off/Game Catalog")]
public class GameCatalog : ScriptableObject
{
    public RexyConfig rexy;
    public LevelConfig[] levels;
    public UpgradeData[] upgrades;
    public DinoData[] dinos;
    public Mission[] missions;

    [Header("Economy")]
    public float coinsPerMetre = 0.3f;     // every run pays something, even a loss
    public SpinPrize[] spinPrizes;         // the wheel, clockwise from the top
    public int[] dailyGifts;               // coins for day 1, day 2...

    public int UpgradeLevel(UpgradeType type) => SaveSystem.Data.upgrades[IndexOf(type)];

    public DinoData Dino => dinos[SaveSystem.Data.currentDino];

    // Total bonus for one upgrade type: bought levels plus the dinosaur's perk.
    public float Bonus(UpgradeType type) =>
        (UpgradeLevel(type) + (Dino.perk == type ? Dino.perkLevels : 0)) * upgrades[IndexOf(type)].valuePerLevel;

    int IndexOf(UpgradeType type) => System.Array.FindIndex(upgrades, u => u.type == type);
}
