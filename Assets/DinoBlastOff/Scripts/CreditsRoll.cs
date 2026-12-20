using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The credits text comes from Credits.txt, so it can be changed without touching code.
// It rolls up slowly by itself. Once the player drags or scrolls, they are in control.
[RequireComponent(typeof(ScrollRect))]
public class CreditsRoll : MonoBehaviour, IBeginDragHandler, IScrollHandler
{
    public TextAsset source;
    public TMP_Text text;
    public float speed = 70f;              // pixels per second
    public float startDelay = 1f;          // time to read the title first

    ScrollRect scroll;
    float startTime;
    bool rolling;

    void Awake()
    {
        scroll = GetComponent<ScrollRect>();
        text.text = source.text;
    }

    // Starts from the top every time the screen opens.
    void OnEnable()
    {
        scroll.content.anchoredPosition = Vector2.zero;
        scroll.velocity = Vector2.zero;
        startTime = Time.unscaledTime + startDelay;
        rolling = true;
    }

    void Update()
    {
        if (!rolling || Time.unscaledTime < startTime) return;
        float end = scroll.content.rect.height - scroll.viewport.rect.height;
        var pos = scroll.content.anchoredPosition;
        pos.y = Mathf.Min(pos.y + speed * Time.unscaledDeltaTime, Mathf.Max(0f, end));
        scroll.content.anchoredPosition = pos;
        if (pos.y >= end) rolling = false;
    }

    public void OnBeginDrag(PointerEventData e) => rolling = false;
    public void OnScroll(PointerEventData e) => rolling = false;
}
