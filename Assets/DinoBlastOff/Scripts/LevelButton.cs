using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One stop on the adventure map.
public class LevelButton : MonoBehaviour
{
    public Button button;
    public Image image;
    public TMP_Text number;
    public Image[] stars;
    public GameObject lockIcon, starRow;
    public Sprite openSprite, lockedSprite, selectedSprite;

    public void Show(int levelNumber, bool unlocked, bool selected, int earned, Sprite full, Sprite empty)
    {
        number.text = unlocked ? levelNumber.ToString() : "";
        lockIcon.SetActive(!unlocked);
        starRow.SetActive(unlocked);
        image.sprite = !unlocked ? lockedSprite : selected ? selectedSprite : openSprite;
        for (int i = 0; i < stars.Length; i++) stars[i].sprite = i < earned ? full : empty;
    }
}