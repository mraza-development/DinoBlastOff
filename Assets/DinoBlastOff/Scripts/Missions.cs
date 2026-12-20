using System;
using UnityEngine;

// Things the game counts for missions. Height keeps the best value, the rest add up.
public enum Stat { Fruit, Coins, Combos, Perfects, Height, Wins, Rings, Powers, CleanWins }

[Serializable]
public struct Mission
{
    public string text;
    public Stat stat;
    public int target, reward;
}

// Counts progress and pays rewards. Three unclaimed missions are shown at a time.
public static class Missions
{
    public static void Add(Stat stat, int amount = 1) => SaveSystem.Data.stats[(int)stat] += amount;

    public static void Best(Stat stat, int value) =>
        SaveSystem.Data.stats[(int)stat] = Mathf.Max(SaveSystem.Data.stats[(int)stat], value);

    public static int Progress(Mission m) => Mathf.Min(m.target, SaveSystem.Data.stats[(int)m.stat]);

    public static bool Ready(Mission m) => Progress(m) >= m.target;

    public static void Claim(int index, Mission m)
    {
        SaveSystem.Data.claimed[index] = true;
        SaveSystem.AddCoins(m.reward);     // also saves
    }

    // The n-th mission that is not claimed yet, or -1.
    public static int Find(Mission[] all, int n)
    {
        for (int i = 0; i < all.Length; i++)
            if (!SaveSystem.Data.claimed[i] && n-- == 0) return i;
        return -1;
    }
}