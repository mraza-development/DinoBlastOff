using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One card in the shop. Used for both upgrades and dinosaurs.
public class ShopCard : MonoBehaviour
{
    public Button button;
    public Image icon, buttonImage, coinIcon;
    public TMP_Text title, info, price;
    public Sprite buySprite, cannotSprite, ownedSprite;

    public void ShowUpgrade(UpgradeData upgrade, int level, int coins)
    {
        icon.sprite = upgrade.icon;
        title.text = upgrade.upgradeName;
        info.text = $"Level {level}/{upgrade.maxLevel}\n{upgrade.effect}";
        if (level >= upgrade.maxLevel) SetButton("MAX", false, ownedSprite);
        else ShowPrice(upgrade.CostAt(level), coins);
    }

    public void ShowDino(DinoData dino, bool owned, bool chosen, int coins)
    {
        icon.sprite = dino.portrait;
        title.text = dino.dinoName;
        info.text = dino.perkText;
        if (chosen) SetButton("PLAYING", false, ownedSprite);
        else if (owned) SetButton("CHOOSE", false, buySprite);
        else ShowPrice(dino.cost, coins);
    }

    void ShowPrice(int cost, int coins) => SetButton(cost.ToString("N0"), true, coins >= cost ? buySprite : cannotSprite);

    void SetButton(string text, bool isPrice, Sprite sprite)
    {
        price.text = text;
        coinIcon.gameObject.SetActive(isPrice);
        buttonImage.sprite = sprite;
    }
}
