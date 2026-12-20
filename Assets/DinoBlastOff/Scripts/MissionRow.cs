using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One line on the missions screen.
public class MissionRow : MonoBehaviour
{
    public TMP_Text text, count, reward;
    public RectTransform fill;             // its right anchor is the progress, 0..1
    public Button button;
    public Image buttonImage;
    public Sprite readySprite, notReadySprite;

    public int Index { get; private set; } // which mission this row shows

    public void Show(Mission[] all, int index)
    {
        Index = index;
        gameObject.SetActive(index >= 0);
        if (index < 0) return;
        var m = all[index];
        int progress = Missions.Progress(m);
        text.text = m.text;
        count.text = $"{progress} / {m.target}";
        reward.text = m.reward.ToString();
        fill.anchorMax = new Vector2((float)progress / m.target, 1f);
        button.interactable = Missions.Ready(m);
        buttonImage.sprite = Missions.Ready(m) ? readySprite : notReadySprite;
    }
}