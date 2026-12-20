using UnityEngine;

public enum UpgradeType { FuelTank, RocketPower, FruitMagnet, GlideWings }

// One asset per upgrade. Balance the shop by editing the assets, not the code.
[CreateAssetMenu(menuName = "Dino Blast-Off/Upgrade")]
public class UpgradeData : ScriptableObject
{
    public UpgradeType type;
    public string upgradeName = "Fuel Tank";
    public string effect = "+0.3 s fuel";
    public Sprite icon;
    public int baseCost = 50;
    public float costGrowth = 1.5f;        // each level costs 50% more than the last
    public float valuePerLevel = 0.3f;
    public int maxLevel = 8;

    public int CostAt(int level) => Mathf.RoundToInt(baseCost * Mathf.Pow(costGrowth, level));
}
