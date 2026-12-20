using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Everything on screen during a run: fuel, combo, coins, height meter and hints.
public class HUD : MonoBehaviour
{
    const float HintTime = 4f;             // the level hint stays this long after the jump

    public GameManager game;
    public RexyController rexy;
    public Spawner spawner;
    public RectTransform fuelFill;         // its right anchor is the fuel level, 0..1
    public Image fuelImage;
    public Image[] comboDots;
    public TMP_Text heightText, distanceText, coinText, hintText, levelText;
    public RectTransform heightMarker;     // climbs up the meter on the right

    public Color emptyDot = new Color(0f, 0f, 0f, 0.35f);
    [Range(0f, 1f)] public float lowFuel = 0.25f;

    float flyingTime;
    int shownHeight = -1, shownDistance = -1, shownCoins = -1;   // what the texts say now

    public Image markerImage;              // the chosen dinosaur

    void OnEnable()
    {
        levelText.text = $"{game.LevelIndex + 1}. {game.Level.levelName}";
        markerImage.sprite = game.catalog.Dino.portrait;
    }

    void Update()
    {
        float fuel = rexy.Fuel / rexy.FuelMax;
        fuelFill.anchorMax = new Vector2(fuel, 1f);
        // Low fuel flashes red.
        bool warning = fuel < lowFuel && Mathf.Repeat(Time.time, 0.4f) < 0.2f;
        fuelImage.color = warning ? Palette.Red : Palette.Orange;

        for (int i = 0; i < comboDots.Length; i++)
            comboDots[i].color = i < rexy.ComboCount ? spawner.fruitPrefabs[rexy.ComboColour].colour : emptyDot;

        // Profiler fix: building these strings every frame made 63 bytes of garbage a frame.
        // Now a new string is made only when the whole number on screen changes.
        int height = Mathf.RoundToInt(rexy.Height), distance = Mathf.RoundToInt(rexy.Distance);
        if (height != shownHeight) heightText.text = $"{shownHeight = height} m";
        if (distance != shownDistance) distanceText.text = $"{shownDistance = distance} m far";
        if (rexy.Coins != shownCoins) coinText.text = (shownCoins = rexy.Coins).ToString();
        float climb = Mathf.Clamp01(rexy.Height / game.Level.goalHeight);
        heightMarker.anchorMin = heightMarker.anchorMax = new Vector2(0.5f, climb);

        if (rexy.Current == RexyController.State.Flying) flyingTime += Time.deltaTime;
        hintText.text = Hint();
    }

    string Hint()
    {
        switch (rexy.Current)
        {
            case RexyController.State.Walking:
            case RexyController.State.Ready: return "TAP TO RUN";
            case RexyController.State.Running: return "TAP IN THE GREEN!";
            case RexyController.State.Flying:
                if (flyingTime < HintTime) return flyingTime < HintTime / 2f ? "HOLD TO BLAST" : game.Level.hint;
                return rexy.Fuel > 0f ? "" : rexy.IsGliding ? "GLIDING... CATCH FRUIT!" : "NO FUEL - HOLD TO GLIDE";
            default: return "";
        }
    }
}
