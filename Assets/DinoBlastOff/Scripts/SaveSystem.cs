using System;
using UnityEngine;

// Everything that must survive closing the game.
[Serializable]
public class SaveData
{
    public int coins;
    public int[] upgrades = new int[4];    // level of each upgrade, same order as the catalog
    public int unlockedLevel;              // highest level index the player may play
    public int[] stars = new int[5];
    public float bestHeight, bestDistance;
    public bool[] ownedDinos = { true, false, false, false, false, false };
    public int[] stats = new int[9];       // mission counters, same order as the Stat enum
    public bool[] claimed = new bool[12];  // missions already paid
    public int currentDino;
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
        return loaded;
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

    // Keeps the volume settings, clears the rest.
    public static void ResetProgress()
    {
        data = new SaveData { music = Data.music, sfx = Data.sfx };
        Save();
    }
}
