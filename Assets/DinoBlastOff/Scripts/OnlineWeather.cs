using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

// The online feature: one REST call to the free Open-Meteo weather API (no account or key).
// It reads the real weather in Islamabad right now and turns it into a coin bonus.
// With no internet, a failed call or a slow reply, the menu says so and the game plays on with no bonus.
// The result is kept in static fields, so it survives the scene reload at the start of every run.
public class OnlineWeather : MonoBehaviour
{
    const string Url = "https://api.open-meteo.com/v1/forecast?latitude=33.69&longitude=73.05&current=temperature_2m,weather_code";
    const int TimeoutSeconds = 6;

    public enum Status { NotAsked, Checking, Online, Offline }

    public static Status State { get; private set; }
    public static float CoinBonus { get; private set; }     // 0.25 means 25% more coins

    public TMP_Text label;                 // on the main menu

    static string report = "";

    // The parts of the JSON reply we need. The names must match the JSON keys.
    [Serializable] class Reply { public Current current; }
    [Serializable] class Current { public float temperature_2m; public int weather_code; }

    // Editor only: Dino Blast-Off > Testing > Pretend Offline sends the call to an address that
    // can never exist, so the real failure path runs.
    public const string PretendOfflineKey = "TestPretendOffline";
    static bool PretendOffline => Application.isEditor && PlayerPrefs.GetInt(PretendOfflineKey) == 1;

    // Static fields keep their values between Play sessions when the Editor skips the domain
    // reload, so they are cleared when the game starts.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetForNewSession()
    {
        State = Status.NotAsked;
        CoinBonus = 0f;
        report = "";
    }

    void Start()
    {
        // Ask once per session. If the last try failed or was cut short, ask again each time the menu loads.
        if (State == Status.Online) Show();
        else StartCoroutine(Fetch());
    }

    IEnumerator Fetch()
    {
        State = Status.Checking;
        report = "Checking today's dino weather...";
        Show();

        using var request = UnityWebRequest.Get(PretendOffline ? "https://dino-weather.invalid/" : Url);
        request.timeout = TimeoutSeconds;
        yield return request.SendWebRequest();

        Reply reply = null;
        if (request.result == UnityWebRequest.Result.Success)
        {
            try { reply = JsonUtility.FromJson<Reply>(request.downloadHandler.text); }
            catch (ArgumentException) { }  // not JSON: treated the same as offline
        }

        if (reply?.current == null)
        {
            State = Status.Offline;
            CoinBonus = 0f;
            report = "OFFLINE - can't check the weather.\nNo bonus today, but you can still play!";
        }
        else
        {
            var (sky, bonus) = Describe(reply.current.weather_code);
            State = Status.Online;
            CoinBonus = bonus;
            report = $"LIVE: {sky}, {reply.current.temperature_2m:0}°C in Islamabad\n<color=#FFCE3A>+{bonus * 100f:0}% coins today!</color>";
        }
        Show();
    }

    void Show()
    {
        if (label != null) label.text = report;
    }

    // WMO weather codes, grouped. Wilder weather pays more: dinos love a storm.
    static (string sky, float bonus) Describe(int code) => code switch
    {
        <= 1 => ("Sunny", 0.10f),
        <= 3 => ("Cloudy", 0.10f),
        45 or 48 => ("Foggy", 0.20f),
        >= 51 and <= 67 => ("Rainy", 0.25f),
        >= 80 and <= 82 => ("Rainy", 0.25f),
        >= 71 and <= 77 => ("Snowy", 0.30f),
        85 or 86 => ("Snowy", 0.30f),
        >= 95 => ("Stormy", 0.50f),
        _ => ("Mixed", 0.10f)
    };
}
