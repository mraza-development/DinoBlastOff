using UnityEditor;
using UnityEngine;

// Shortcuts for playtesting in the Editor. They change the save on this computer only.
public static class TestingTools
{
    [MenuItem("Dino Blast-Off/Testing/Unlock All Levels")]
    static void UnlockAllLevels()
    {
        SaveSystem.Data.unlockedLevel = SaveData.LevelCount - 1;
        SaveSystem.Save();
        Debug.Log("All levels unlocked. Reopen the map to see them.");
    }

    [MenuItem("Dino Blast-Off/Testing/Add 5000 Coins")]
    static void AddCoins() => SaveSystem.AddCoins(5000);

    // Pretends a day has passed: the spin and the next gift are ready again.
    [MenuItem("Dino Blast-Off/Testing/Next Day")]
    static void NextDay()
    {
        var save = SaveSystem.Data;
        save.lastSpinDay--;
        save.lastAdSpinDay--;
        save.lastGiftDay--;
        SaveSystem.Save();
    }

    // Checks the daily reward rules and the wheel's odds, then puts the save back as it was.
    [MenuItem("Dino Blast-Off/Testing/Check Daily Rules")]
    static void CheckDailyRules()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>(AssetBuilder.Root + "/Data/GameCatalog.asset");
        var save = SaveSystem.Data;
        string keep = JsonUtility.ToJson(save);
        int failed = 0;
        void Check(bool ok, string what) { if (!ok) { failed++; Debug.LogError("DAILY failed: " + what); } }
        try
        {
            save.lastSpinDay = save.lastAdSpinDay = save.lastGiftDay = save.giftStreak = 0;
            Check(Daily.SpinReady && !Daily.AdSpinReady, "a new player has the free spin first");
            Daily.Spin(catalog.spinPrizes);
            Check(!Daily.SpinReady && Daily.AdSpinReady, "after the free spin, one ad spin");
            Daily.Spin(catalog.spinPrizes);
            Check(!Daily.SpinReady && !Daily.AdSpinReady, "no third spin");
            for (int day = 0; day < 8; day++)
            {
                int before = save.coins;
                Check(Daily.GiftReady, "a gift is ready on day " + (day + 1));
                Daily.TakeGift(catalog.dailyGifts);
                Check(!Daily.GiftReady, "only one gift a day");
                Check(save.coins - before == catalog.dailyGifts[day % 7], "right coins on day " + (day + 1));
                NextDay();
            }
            Check(Daily.SpinReady, "the free spin comes back");
            save.giftStreak = 3;
            NextDay();
            Check(Daily.GiftsTaken(7) == 0, "missing a day starts the week again");
            save.lastSpinDay += 1000;
            Check(!Daily.SpinReady, "clock turned back gives no free spin");

            const int Spins = 2000;
            var count = new int[catalog.spinPrizes.Length];
            for (int i = 0; i < Spins; i++) count[Daily.Spin(catalog.spinPrizes)]++;
            for (int i = 0; i < count.Length; i++)
                Check(Mathf.Abs(count[i] * 100f / Spins - catalog.spinPrizes[i].weight) < 4f, $"slice {i} came up {count[i]} times in {Spins}");
            Debug.Log($"DAILY check finished, {failed} failed. Slices in {Spins} spins: {string.Join(", ", count)}");
        }
        finally
        {
            JsonUtility.FromJsonOverwrite(keep, save);
            SaveSystem.Save();
        }
    }

    // Play mode only: puts a whirlwind in Rexy's path, so it can be tested without waiting for one.
    [MenuItem("Dino Blast-Off/Testing/Spawn Whirlwind Ahead")]
    static void SpawnWhirlwind()
    {
        var rexy = Object.FindAnyObjectByType<RexyController>();
        var prefab = AssetDatabase.LoadAssetAtPath<Hazard>(AssetBuilder.Root + "/Prefabs/Whirlwind.prefab");
        var wind = Object.Instantiate(prefab, rexy.transform.position + new Vector3(18f, 0f, 0f), Quaternion.identity);
        wind.Init(rexy);
    }

    [MenuItem("Dino Blast-Off/Testing/Spawn Whirlwind Ahead", true)]
    static bool CanSpawnWhirlwind() => EditorApplication.isPlaying;

    // Play mode only: fires a hit-sized shake, then logs how far the Main Camera moved away
    // from the live Cinemachine camera. Zero would mean the Impulse is not reaching the camera.
    [MenuItem("Dino Blast-Off/Testing/Test Camera Shake")]
    static void TestShake()
    {
        var director = Object.FindAnyObjectByType<CameraDirector>();
        var live = (director.brain.ActiveVirtualCamera as Component).transform;
        var main = Camera.main.transform;
        float end = (float)EditorApplication.timeSinceStartup + 0.6f, biggest = 0f;
        director.Shake(Juice.Instance.hitShake);
        EditorApplication.CallbackFunction watch = null;
        watch = () =>
        {
            biggest = Mathf.Max(biggest, Vector3.Distance(main.position, live.position));
            if (EditorApplication.timeSinceStartup < end) return;
            EditorApplication.update -= watch;
            Debug.Log($"Camera shake test: biggest offset {biggest:0.00} m from {live.name}");
        };
        EditorApplication.update += watch;
    }

    [MenuItem("Dino Blast-Off/Testing/Test Camera Shake", true)]
    static bool CanTestShake() => EditorApplication.isPlaying;

    // Ticked: the weather call fails as if there were no internet. Takes effect when Play mode starts.
    const string OfflineMenu = "Dino Blast-Off/Testing/Pretend Offline";

    [MenuItem(OfflineMenu)]
    static void TogglePretendOffline()
    {
        bool on = PlayerPrefs.GetInt(OnlineWeather.PretendOfflineKey) == 0;
        PlayerPrefs.SetInt(OnlineWeather.PretendOfflineKey, on ? 1 : 0);
        PlayerPrefs.Save();
        Debug.Log(on ? "Pretend Offline is ON: restart Play mode to see the offline message." : "Pretend Offline is OFF.");
    }

    [MenuItem(OfflineMenu, true)]
    static bool ShowPretendOffline()
    {
        Menu.SetChecked(OfflineMenu, PlayerPrefs.GetInt(OnlineWeather.PretendOfflineKey) == 1);
        return true;
    }

    [MenuItem("Dino Blast-Off/Testing/Reset Save")]
    static void ResetSave()
    {
        if (!EditorUtility.DisplayDialog("Reset save", "Delete all progress on this computer?", "Reset", "Cancel")) return;
        SaveSystem.ResetProgress();
    }
}
