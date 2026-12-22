using System;
using UnityEngine;

// Everything that must survive closing the game.
[Serializable]
public class SaveData
{
    public const int LevelCount = 10;      // must match the number of levels in the catalog

    public int coins;
    public int[] upgrades = new int[4];    // level of each upgrade, same order as the catalog
    public int unlockedLevel;              // highest level index the player may play
    public int[] stars = new int[LevelCount];
    public float bestHeight, bestDistance;
    public bool[] ownedDinos = { true, false, false, false, false, false };
    public int[] stats = new int[9];       // mission counters, same order as the Stat enum
    public bool[] claimed = new bool[12];  // missions already paid
    public int currentDino;
    public float[] levelBest = new float[LevelCount];   // best height on each level

    // Daily rewards (see Daily.cs). Days are counted from 2024.
    public int lastSpinDay, lastAdSpinDay, lastGiftDay, giftStreak;
    public int shieldBoosts, turboBoosts, doubleBoosts;  // how many runs each booster still lasts
    public float music = 0.7f, sfx = 0.9f;
}

// Stores SaveData as JSON text in PlayerPrefs.
// Save() is called right after every change, because Android can kill the app without warning.
public static class SaveSystem
{
    const string Key = "DinoSave";
    static SaveData data;

    public static SaveData Data => data ??= Load();

    static SaveData Load()
    {
        string json = PlayerPrefs.GetString(Key, "");
        if (json == "") return new SaveData();
        var loaded = JsonUtility.FromJson<SaveData>(json);
        Array.Resize(ref loaded.ownedDinos, 6);   // saves from older versions had fewer dinosaurs
        if (loaded.stars.Length == 5) MoveToTenLevels(loaded);
        Array.Resize(ref loaded.stars, SaveData.LevelCount);
        Array.Resize(ref loaded.levelBest, SaveData.LevelCount);
        return loaded;
    }

    // Version 2 had 5 levels. Each one is now the first of a pair on the map (old level n became 2n-1),
    // so move its stars there and keep the player's place on the map.
    static void MoveToTenLevels(SaveData save)
    {
        var old = save.stars;
        save.stars = new int[SaveData.LevelCount];
        for (int i = 0; i < old.Length; i++) save.stars[i * 2] = old[i];
        save.unlockedLevel *= 2;
    }

    public static void Save()
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(Data));
        PlayerPrefs.Save();
    }

    public static void AddCoins(int amount)
    {
        Data.coins += amount;
        Save();
    }

    // Takes the coins only if the player can afford it.
    public static bool TrySpend(int cost)
    {
        if (Data.coins < cost) return false;
        Data.coins -= cost;
        Save();
        return true;
    }

    // Keeps the volume settings, clears the rest. The daily dates stay too, or a reset would give a free spin.
    public static void ResetProgress()
    {
        data = new SaveData
        {
            music = Data.music, sfx = Data.sfx,
            lastSpinDay = Data.lastSpinDay, lastAdSpinDay = Data.lastAdSpinDay, lastGiftDay = Data.lastGiftDay, giftStreak = Data.giftStreak
        };
        Save();
    }
}
