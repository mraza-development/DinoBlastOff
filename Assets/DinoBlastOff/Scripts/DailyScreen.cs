using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The daily rewards screen: the lucky wheel on the left, seven gifts on the right.
public class DailyScreen : MonoBehaviour
{
    const int FlyingCoins = 12;

    public UIManager ui;
    public GameCatalog catalog;
    public SpinWheel wheel;
    public Button spinButton, giftButton;
    public TMP_Text spinText, giftText, message;
    public Image[] giftCards;
    public GameObject[] giftTicks;
    public Sprite giftToday, giftOther, buttonOn, buttonOff;
    public RectTransform flyingCoin, coinTarget;   // a hidden coin to copy, and the counter it flies to

    void Awake()
    {
        spinButton.onClick.AddListener(PressSpin);
        giftButton.onClick.AddListener(PressGift);
    }

    void OnEnable()
    {
        message.text = "Spin for coins and boosters!";
        message.transform.localScale = Vector3.one;
    }

    public void Show()
    {
        bool canSpin = (Daily.SpinReady || Daily.AdSpinReady) && !wheel.Spinning;
        spinText.text = Daily.SpinReady ? "SPIN!" : Daily.AdSpinReady ? "WATCH AD\nSPIN AGAIN" : "COME BACK\nTOMORROW";
        Set(spinButton, canSpin);

        int taken = Daily.GiftsTaken(giftCards.Length);
        for (int i = 0; i < giftCards.Length; i++)
        {
            giftCards[i].sprite = i == taken && Daily.GiftReady ? giftToday : giftOther;
            giftTicks[i].SetActive(i < taken);
        }
        giftText.text = Daily.GiftReady ? "OPEN GIFT" : "NEXT GIFT\nTOMORROW";
        Set(giftButton, Daily.GiftReady);
    }

    void Set(Button b, bool on)
    {
        b.interactable = on;
        b.image.sprite = on ? buttonOn : buttonOff;
    }

    void PressSpin()
    {
        if (Daily.SpinReady) StartCoroutine(Spin());
        else ui.WatchAd(() => StartCoroutine(Spin()));
    }

    IEnumerator Spin()
    {
        int slice = Daily.Spin(catalog.spinPrizes);
        Set(spinButton, false);
        message.text = "Good luck!";
        yield return wheel.Turn(slice);
        var prize = catalog.spinPrizes[slice];
        Celebrate(prize.Text, prize.kind == PrizeKind.Coins, wheel.transform.position);
    }

    void PressGift()
    {
        int day = Daily.GiftsTaken(giftCards.Length);
        int coins = Daily.TakeGift(catalog.dailyGifts);
        Celebrate($"+{coins} COINS!", true, giftCards[day].transform.position);
    }

    void Celebrate(string text, bool coins, Vector3 from)
    {
        message.text = text;
        AudioManager.Instance.Play(Sfx.Win);
        StartCoroutine(Bounce(message.transform));
        if (coins) StartCoroutine(FlyCoins(from));
        else ui.Refresh();
    }

    static IEnumerator Bounce(Transform t)
    {
        for (float time = 0f; time < 0.6f; time += UiTime.Delta)
        {
            float fade = 1f - time / 0.6f;
            t.localScale = Vector3.one * (1f + Mathf.Sin(time * 22f) * 0.35f * fade * fade);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    // Coins burst out of the prize and fly to the coin counter, which then shows the new total.
    IEnumerator FlyCoins(Vector3 from)
    {
        var coins = new RectTransform[FlyingCoins];
        var burst = new Vector3[FlyingCoins];
        float size = transform.lossyScale.x;       // the canvas is scaled to the screen
        for (int i = 0; i < FlyingCoins; i++)
        {
            coins[i] = Instantiate(flyingCoin, transform);
            coins[i].gameObject.SetActive(true);
            burst[i] = from + (Vector3)(Random.insideUnitCircle * 230f * size);
        }
        for (float t = 0f; t < 1.1f; t += UiTime.Delta)
        {
            for (int i = 0; i < FlyingCoins; i++)
            {
                float open = Mathf.Clamp01(t / 0.3f), fly = Mathf.Clamp01((t - 0.35f - i * 0.025f) / 0.4f);
                Vector3 spread = Vector3.Lerp(from, burst[i], 1f - (1f - open) * (1f - open));
                coins[i].position = Vector3.Lerp(spread, coinTarget.position, fly * fly);
                coins[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, fly);
            }
            yield return null;
        }
        foreach (var c in coins) Destroy(c.gameObject);
        AudioManager.Instance.Play(Sfx.Buy);
        ui.Refresh();
    }
}