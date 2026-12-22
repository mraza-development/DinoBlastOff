using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public enum GameState { Menu, Playing, Paused, Won, Lost }

// What the result screen needs to know about a finished run.
public struct RunResult
{
    public bool won, coinStar, safeStar, newBest, lastLevel, doubled;
    public int stars, pickedCoins, heightCoins, winBonus, total;
    public float height, distance, weatherBonus;
}

// Owns the game state and the rules between runs: rewards, stars and unlocking.
// Every run starts by reloading the scene, so nothing is left over from the last one.
public class GameManager : MonoBehaviour
{
    const int StartInMenu = -1;
    const float ResultDelay = 1.3f;        // time to enjoy the landing or the confetti

    static int levelToStart = StartInMenu; // survives the scene reload

    public static GameState State { get; private set; }

    public GameCatalog catalog;
    public RexyController rexy;
    public Spawner spawner;
    public World world;
    public CameraDirector cam;
    public UIManager ui;

    public LevelConfig Level => catalog.levels[levelIndex];
    public int LevelIndex => levelIndex;

    int levelIndex;

    void Awake()
    {
        QualitySettings.vSyncCount = 1;    // smooth picture, and the laptop stays cool
        Application.targetFrameRate = 60;  // phones would use 30 otherwise
        Time.timeScale = 1f;               // a paused game may have been left
        State = GameState.Menu;
        levelIndex = levelToStart == StartInMenu ? SaveSystem.Data.unlockedLevel : levelToStart;
        world.Build(Level);
        world.ShowBest(0f);
        rexy.RunEnded += OnRunEnded;
    }

    void Start()
    {
        if (levelToStart == StartInMenu)
        {
            AudioManager.Instance.PlayMusic(AudioManager.Instance.menuMusic);
            ui.ShowMenu();
            return;
        }
        levelToStart = StartInMenu;
        State = GameState.Playing;
        rexy.BeginRun(Level);
        spawner.BeginRun(Level);
        Juice.Instance.SetRecord(world.ShowBest(SaveSystem.Data.levelBest[levelIndex]));
        cam.SnapToPlay();
        AudioManager.Instance.PlayMusic(Level.climaxMusic ? AudioManager.Instance.climaxMusic : AudioManager.Instance.gameMusic);
        ui.ShowHud();
    }

    void Update()
    {
        // Escape is also the Back button on Android.
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ui.Back();
    }

    // Android: pause by itself when a call comes in or the player leaves the app.
    void OnApplicationPause(bool paused)
    {
        if (paused && State == GameState.Playing) Pause();
    }

    public void PlayLevel(int index) => ui.FadeOut(() => Reload(index));
    public void Retry() => PlayLevel(levelIndex);
    public void NextLevel() => PlayLevel(Mathf.Min(levelIndex + 1, catalog.levels.Length - 1));
    public void GoToMenu() => ui.FadeOut(() => Reload(StartInMenu));

    static void Reload(int index)
    {
        levelToStart = index;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Closes the game. In the Editor it stops Play mode.
    public static void Quit()
    {
        SaveSystem.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Pause()
    {
        if (State != GameState.Playing) return;
        State = GameState.Paused;
        Time.timeScale = 0f;
        ui.ShowPause();
    }

    public void Resume()
    {
        State = GameState.Playing;
        Time.timeScale = 1f;
        ui.ShowHud();
    }

    void OnRunEnded(bool won)
    {
        State = won ? GameState.Won : GameState.Lost;
        Juice.Instance.RunEnd(rexy.transform.position, won);
        StartCoroutine(ShowResult(Reward(won)));
    }

    // Works out coins and stars, and saves straight away.
    RunResult Reward(bool won)
    {
        var save = SaveSystem.Data;
        var r = new RunResult
        {
            won = won,
            coinStar = won && rexy.Coins >= Level.coinsForStar,
            safeStar = won && rexy.Hits == 0,
            pickedCoins = rexy.Coins,
            heightCoins = Mathf.RoundToInt(rexy.MaxHeight * catalog.coinsPerMetre),
            winBonus = won ? Level.winBonus : 0,
            height = rexy.MaxHeight,
            distance = rexy.Distance,
            newBest = rexy.MaxHeight > save.bestHeight || rexy.Distance > save.bestDistance,
            lastLevel = levelIndex == catalog.levels.Length - 1
        };
        r.stars = (won ? 1 : 0) + (r.coinStar ? 1 : 0) + (r.safeStar ? 1 : 0);
        r.weatherBonus = OnlineWeather.CoinBonus;   // 0 when offline
        r.total = Mathf.RoundToInt((r.pickedCoins + r.heightCoins + r.winBonus) * catalog.Dino.coinMultiplier * (1f + r.weatherBonus));
        if (save.doubleBoosts > 0)
        {
            save.doubleBoosts--;
            r.doubled = true;
            r.total *= 2;
        }
        save.levelBest[levelIndex] = Mathf.Max(save.levelBest[levelIndex], r.height);
        Missions.Best(Stat.Height, Mathf.FloorToInt(r.height));
        if (won) Missions.Add(Stat.Wins);
        if (r.safeStar) Missions.Add(Stat.CleanWins);

        save.bestHeight = Mathf.Max(save.bestHeight, r.height);
        save.bestDistance = Mathf.Max(save.bestDistance, r.distance);
        save.stars[levelIndex] = Mathf.Max(save.stars[levelIndex], r.stars);
        if (won && !r.lastLevel) save.unlockedLevel = Mathf.Max(save.unlockedLevel, levelIndex + 1);
        SaveSystem.AddCoins(r.total);      // also saves everything above
        return r;
    }

    IEnumerator ShowResult(RunResult result)
    {
        yield return new WaitForSeconds(ResultDelay);
        AudioManager.Instance.StopMusic();
        if (!result.won) AudioManager.Instance.Play(Sfx.Lose);
        ui.ShowResult(result);
    }
}
