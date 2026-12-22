using System;
using UnityEngine;

public enum PrizeKind { Coins, Shield, Turbo, DoubleCoins }

// One slice of the lucky wheel.
[Serializable]
public struct SpinPrize
{
    public PrizeKind kind;
    public int amount;                     // coins, or how many runs the booster lasts
    public int weight;                     // a slice with weight 20 comes up twice as often as one with 10

    public string Text => kind switch
    {
        PrizeKind.Shield => "SHIELD START!",
        PrizeKind.Turbo => "TURBO START!",
        PrizeKind.DoubleCoins => "DOUBLE COINS NEXT RUN!",
        _ => $"+{amount} COINS!"
    };
}

// The rules for rewards that come back every day: one free spin, one extra spin for an ad,
// and a gift that grows for seven days in a row. Days are counted on the player's own clock.
public static class Daily
{
    static SaveData Save => SaveSystem.Data;
    static int Today => (DateTime.Today - new DateTime(2024, 1, 1)).Days;

    // "Later than", not "different from": turning the clock back never gives a second reward.
    public static bool SpinReady => Today > Save.lastSpinDay;
    public static bool AdSpinReady => !SpinReady && Today > Save.lastAdSpinDay;
    public static bool GiftReady => Today > Save.lastGiftDay;

    // How many gifts in a row the player has. Missing a day, or finishing the week, starts again at 0.
    public static int GiftsTaken(int days)
    {
        if (!GiftReady) return Save.giftStreak;
        return Today - Save.lastGiftDay == 1 && Save.giftStreak < days ? Save.giftStreak : 0;
    }

    public static int TakeGift(int[] gifts)
    {
        int day = GiftsTaken(gifts.Length);
        Save.giftStreak = day + 1;
        Save.lastGiftDay = Today;
        SaveSystem.AddCoins(gifts[day]);   // also saves
        return gifts[day];
    }

    // Uses up a spin, draws a slice and saves its prize. Returns the slice number.
    public static int Spin(SpinPrize[] prizes)
    {
        if (SpinReady) Save.lastSpinDay = Today;
        else Save.lastAdSpinDay = Today;
        int slice = Draw(prizes);
        var prize = prizes[slice];
        switch (prize.kind)
        {
            case PrizeKind.Coins: Save.coins += prize.amount; break;
            case PrizeKind.Shield: Save.shieldBoosts += prize.amount; break;
            case PrizeKind.Turbo: Save.turboBoosts += prize.amount; break;
            case PrizeKind.DoubleCoins: Save.doubleBoosts += prize.amount; break;
        }
        SaveSystem.Save();
        return slice;
    }

    // Weighted random: pick a point on a line as long as all the weights, then see whose part it is in.
    static int Draw(SpinPrize[] prizes)
    {
        int total = 0;
        foreach (var p in prizes) total += p.weight;
        int point = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < prizes.Length; i++)
        {
            if (point < prizes[i].weight) return i;
            point -= prizes[i].weight;
        }
        return 0;
    }

    // What is waiting for the next run, for the map screen. Empty if there is nothing.
    public static string BoosterText()
    {
        string text = (Save.shieldBoosts > 0 ? "  SHIELD" : "") + (Save.turboBoosts > 0 ? "  TURBO" : "") + (Save.doubleBoosts > 0 ? "  2x COINS" : "");
        return text == "" ? "" : "Next run:" + text;
    }
}