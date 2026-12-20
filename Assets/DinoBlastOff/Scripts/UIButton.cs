using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Makes every button feel alive: it shrinks when pressed and clicks.
public class UIButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public float pressedScale = 0.92f;
    public float speed = 14f;

    float wanted = 1f;

    void OnEnable()
    {
        wanted = 1f;
        transform.localScale = Vector3.one;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (!GetComponent<Button>().interactable) return;
        wanted = pressedScale;
        AudioManager.Instance.Play(Sfx.Click);
    }

    public void OnPointerUp(PointerEventData e) => wanted = 1f;

    void Update() =>
        transform.localScale = Vector3.one * Mathf.Lerp(transform.localScale.x, wanted, speed * Time.unscaledDeltaTime);
}
