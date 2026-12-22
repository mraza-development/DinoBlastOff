using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shows one screen at a time and connects the buttons. All animation uses unscaled time,
// so it also works while the game is paused.
public class UIManager : MonoBehaviour
{
    const float FadeTime = 0.25f;

    public GameManager game;
    public GameCatalog catalog;
    public RexyVisual rexyVisual;

    [Header("Screens")]
    public GameObject menu;
    public GameObject levels, shop, dinos, missions, daily, settings, credits, hud, pause, result, ad, confirmReset, confirmExit;
    public CanvasGroup fader;
    public TMP_Text[] coinTexts;           // every coin counter on every screen

    [Header("Buttons")]
    public Button playButton;
    public Button menuDailyButton, menuShopButton, menuDinosButton, menuMissionsButton, menuSettingsButton, menuExitButton, exitYesButton, exitNoButton, pauseExitButton;
    public Button  pauseButton, resumeButton, pauseRetryButton, pauseSettingsButton, pauseHomeButton;
    public Button retryButton, nextButton, resultShopButton, resultHomeButton, adButton, adCloseButton;
    public Button resetButton, resetYesButton, resetNoButton, creditsButton;
    public Button[] backButtons;

    [Header("Menu, levels and shop")]
    public TMP_Text bestText;
    public LevelButton[] levelButtons;
    public ShopCard[] upgradeCards, dinoCards;
    public MissionRow[] missionRows;
    public GameObject missionBadge, dailyBadge;   // "!" on the menu button when a reward is waiting
    public DailyScreen dailyScreen;

    [Header("Map")]
    public Button startButton;
    public TMP_Text mapTitle, mapGoal, mapHint;
    public RectTransform mapDino;          // stands next to the chosen level

    [Header("Settings")]
    public Slider musicSlider;
    public Slider sfxSlider;

    [Header("Result")]
    public TMP_Text resultTitle;
    public TMP_Text resultStats, resultCoins;
    public Image[] resultStars;
    public TMP_Text[] starLabels;
    public Sprite starFull, starEmpty;

    [Header("Fake ad")]
    public float adSeconds = 3f;
    public TMP_Text adTimer;

    GameObject current, backTo;            // the screen on show, and where Back goes
    GameObject creditsBackTo;              // Settings, which keeps its own Back target
    int chosenLevel;
    RunResult lastResult;
    Coroutine adRoutine;

    void Awake()
    {
        chosenLevel = SaveSystem.Data.unlockedLevel;
        playButton.onClick.AddListener(() => Open(levels));
        startButton.onClick.AddListener(() => game.PlayLevel(chosenLevel));
        menuDinosButton.onClick.AddListener(() => Open(dinos));
        menuMissionsButton.onClick.AddListener(() => Open(missions));
        menuDailyButton.onClick.AddListener(() => Open(daily));
        menuExitButton.onClick.AddListener(() => confirmExit.SetActive(true));
        pauseExitButton.onClick.AddListener(() => confirmExit.SetActive(true));
        exitNoButton.onClick.AddListener(() => confirmExit.SetActive(false));
        exitYesButton.onClick.AddListener(GameManager.Quit);
        foreach (var row in missionRows) row.button.onClick.AddListener(() => ClaimMission(row));
        menuShopButton.onClick.AddListener(() => Open(shop));
        menuSettingsButton.onClick.AddListener(() => Open(settings));
        pauseButton.onClick.AddListener(game.Pause);
        resumeButton.onClick.AddListener(game.Resume);
        pauseRetryButton.onClick.AddListener(game.Retry);
        pauseSettingsButton.onClick.AddListener(() => Open(settings));
        pauseHomeButton.onClick.AddListener(game.GoToMenu);
        retryButton.onClick.AddListener(game.Retry);
        nextButton.onClick.AddListener(game.NextLevel);
        resultShopButton.onClick.AddListener(() => Open(shop));
        resultHomeButton.onClick.AddListener(game.GoToMenu);
        adButton.onClick.AddListener(() => WatchAd(DoubleCoins));
        adCloseButton.onClick.AddListener(CloseAd);
        resetButton.onClick.AddListener(() => confirmReset.SetActive(true));
        resetNoButton.onClick.AddListener(() => confirmReset.SetActive(false));
        resetYesButton.onClick.AddListener(() => { SaveSystem.ResetProgress(); game.GoToMenu(); });
        creditsButton.onClick.AddListener(() => { creditsBackTo = current; Show(credits); });
        foreach (var b in backButtons) b.onClick.AddListener(Back);

        for (int i = 0; i < levelButtons.Length; i++)
        {
            int index = i;                 // each button needs its own copy of the number
            levelButtons[i].button.onClick.AddListener(() => ChooseLevel(index));
        }
        for (int i = 0; i < upgradeCards.Length; i++)
        {
            int index = i;
            upgradeCards[i].button.onClick.AddListener(() => BuyUpgrade(index));
        }
        for (int i = 0; i < dinoCards.Length; i++)
        {
            int index = i;
            dinoCards[i].button.onClick.AddListener(() => ChooseDino(index));
        }

        musicSlider.value = SaveSystem.Data.music;
        sfxSlider.value = SaveSystem.Data.sfx;
        musicSlider.onValueChanged.AddListener(v => { SaveSystem.Data.music = v; AudioManager.Instance.ApplyVolumes(); });
        sfxSlider.onValueChanged.AddListener(v => { SaveSystem.Data.sfx = v; AudioManager.Instance.ApplyVolumes(); });

        foreach (var screen in new[] { menu, levels, shop, dinos, missions, daily, settings, credits, hud, pause, result, ad, confirmReset, confirmExit }) screen.SetActive(false);
        StartCoroutine(Fade(1f, 0f, null));
    }

    // ---------- moving between screens ----------
    void Show(GameObject screen)
    {
        if (current != null) current.SetActive(false);
        current = screen;
        current.SetActive(true);
        Refresh();
        StartCoroutine(PopIn(current.transform));
    }

    // Opens a screen that has a Back button.
    void Open(GameObject screen)
    {
        backTo = current;
        Show(screen);
    }

    public void Back()
    {
        if (dailyScreen.wheel.Spinning) return;       // wait for the wheel
        if (ad.activeSelf) CloseAd();
        else if (confirmExit.activeSelf) confirmExit.SetActive(false);
        else if (current == menu) confirmExit.SetActive(true);
        else if (current == hud) game.Pause();
        else if (current == pause) game.Resume();
        else if (current == credits) Show(creditsBackTo);
        else if (current == levels || current == shop || current == dinos || current == missions || current == daily || current == settings)
        {
            confirmReset.SetActive(false);
            SaveSystem.Save();             // keeps the volume sliders
            Show(backTo);
        }
    }

    public void ShowMenu()
    {
        bestText.text = $"BEST  {SaveSystem.Data.bestHeight:0} m high   {SaveSystem.Data.bestDistance:0} m far";
        Show(menu);
    }

    public void ShowHud() => Show(hud);
    public void ShowPause() => Show(pause);

    public void FadeOut(Action then) => StartCoroutine(Fade(0f, 1f, then));

    IEnumerator Fade(float from, float to, Action then)
    {
        fader.blocksRaycasts = true;       // no double taps during a fade
        for (float t = 0f; t < FadeTime; t += UiTime.Delta)
        {
            fader.alpha = Mathf.Lerp(from, to, t / FadeTime);
            yield return null;
        }
        fader.alpha = to;
        fader.blocksRaycasts = to > 0f;
        then?.Invoke();
    }

    static IEnumerator PopIn(Transform screen)
    {
        for (float t = 0f; t < 0.18f; t += UiTime.Delta)
        {
            screen.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, t / 0.18f);
            yield return null;
        }
        screen.localScale = Vector3.one;
    }

    // ---------- shop and levels ----------
    public void Refresh()
    {
        var save = SaveSystem.Data;
        foreach (var t in coinTexts) t.text = save.coins.ToString("N0");
        for (int i = 0; i < levelButtons.Length; i++)
            levelButtons[i].Show(i + 1, i <= save.unlockedLevel, i == chosenLevel, save.stars[i], starFull, starEmpty);
        for (int i = 0; i < upgradeCards.Length; i++)
            upgradeCards[i].ShowUpgrade(catalog.upgrades[i], save.upgrades[i], save.coins);
        for (int i = 0; i < dinoCards.Length; i++)
            dinoCards[i].ShowDino(catalog.dinos[i], save.ownedDinos[i], save.currentDino == i, save.coins);

        var level = catalog.levels[chosenLevel];
        mapTitle.text = level.levelName;
        mapGoal.text = $"Goal {level.goalHeight:0} m     {level.coinsForStar} coins for a star";
        string boosters = Daily.BoosterText();
        mapHint.text = boosters == "" ? level.hint : $"<color=#2A9BA6>{boosters}</color>";
        mapDino.GetComponent<Image>().sprite = catalog.Dino.portrait;
        mapDino.position = levelButtons[chosenLevel].transform.position;
        mapDino.anchoredPosition += new Vector2(0f, 112f);

        bool reward = false;
        for (int i = 0; i < missionRows.Length; i++)
        {
            int index = Missions.Find(catalog.missions, i);
            missionRows[i].Show(catalog.missions, index);
            reward |= index >= 0 && Missions.Ready(catalog.missions[index]);
        }
        missionBadge.SetActive(reward);
        dailyBadge.SetActive(Daily.SpinReady || Daily.GiftReady);
        dailyScreen.Show();
    }

    void ChooseLevel(int i)
    {
        if (i > SaveSystem.Data.unlockedLevel) { AudioManager.Instance.Play(Sfx.Deny); return; }
        chosenLevel = i;
        Refresh();
    }

    void ClaimMission(MissionRow row)
    {
        Missions.Claim(row.Index, catalog.missions[row.Index]);
        AudioManager.Instance.Play(Sfx.Buy);
        Refresh();
    }

    void BuyUpgrade(int i)
    {
        int level = SaveSystem.Data.upgrades[i];
        bool bought = level < catalog.upgrades[i].maxLevel && SaveSystem.TrySpend(catalog.upgrades[i].CostAt(level));
        if (bought) SaveSystem.Data.upgrades[i]++;
        FinishPurchase(bought);
    }

    void ChooseDino(int i)
    {
        var save = SaveSystem.Data;
        bool ok = save.ownedDinos[i] || SaveSystem.TrySpend(catalog.dinos[i].cost);
        if (ok)
        {
            save.ownedDinos[i] = true;
            save.currentDino = i;
        }
        FinishPurchase(ok);
    }

    void FinishPurchase(bool ok)
    {
        AudioManager.Instance.Play(ok ? Sfx.Buy : Sfx.Deny);
        if (!ok) return;
        SaveSystem.Save();
        rexyVisual.Refresh();              // a new dino or rocket pack shows at once
        Refresh();
    }

    // ---------- result ----------
    public void ShowResult(RunResult r)
    {
        lastResult = r;
        resultTitle.text = !r.won ? "SO CLOSE!" : r.lastLevel ? "YOU BEAT THE GAME!" : "YOU DID IT!";
        string extras = (r.newBest ? "<color=#E2584A>NEW BEST!</color>   " : "")
            + (r.doubled ? "<color=#F0881E>2x COINS!</color>   " : "")
            + (r.weatherBonus > 0f ? $"<color=#46C8D2>Weather bonus +{r.weatherBonus * 100f:0}%</color>" : "");
        resultStats.text = $"Height {r.height:0} / {game.Level.goalHeight:0} m     Distance {r.distance:0} m" + (extras != "" ? "\n" + extras : "");
        starLabels[0].text = "Reach the goal";
        starLabels[1].text = $"{game.Level.coinsForStar} coins";
        starLabels[2].text = "No hits";
        nextButton.gameObject.SetActive(r.won && !r.lastLevel);
        adButton.gameObject.SetActive(r.total > 0);
        resultCoins.text = "+0";
        foreach (var s in resultStars) s.sprite = starEmpty;
        Show(result);
        StartCoroutine(CountUp(r));
    }

    IEnumerator CountUp(RunResult r)
    {
        bool[] earned = { r.won, r.coinStar, r.safeStar };
        for (int i = 0; i < resultStars.Length; i++)
        {
            if (!earned[i]) continue;
            yield return new WaitForSecondsRealtime(0.3f);
            resultStars[i].sprite = starFull;
            AudioManager.Instance.Play(Sfx.Star);
            StartCoroutine(PopIn(resultStars[i].transform));
        }
        for (float t = 0f; t < 0.7f; t += UiTime.Delta)
        {
            resultCoins.text = $"+{Mathf.RoundToInt(r.total * t / 0.7f)}";
            yield return null;
        }
        resultCoins.text = $"+{lastResult.total}";
    }

    // ---------- fake rewarded ad ----------
    // The player chooses to watch, can always close it, and is paid only after it finishes.
    public void WatchAd(Action reward) => adRoutine = StartCoroutine(FakeAd(reward));

    IEnumerator FakeAd(Action reward)
    {
        ad.SetActive(true);
        for (float left = adSeconds; left > 0f; left -= UiTime.Delta)
        {
            adTimer.text = $"Reward in {Mathf.CeilToInt(left)}";
            yield return null;
        }
        ad.SetActive(false);
        reward();
    }

    void DoubleCoins()
    {
        adButton.gameObject.SetActive(false);   // once per run
        SaveSystem.AddCoins(lastResult.total);
        lastResult.total *= 2;
        resultCoins.text = $"+{lastResult.total}";
        AudioManager.Instance.Play(Sfx.Buy);
        Refresh();
    }

    void CloseAd()
    {
        StopCoroutine(adRoutine);
        ad.SetActive(false);
    }
}
