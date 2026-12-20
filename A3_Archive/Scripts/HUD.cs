using UnityEngine;
using UnityEngine.UI;

// Fuel bar, combo dots, height / distance, best record and the hint at the bottom.
public class HUD : MonoBehaviour
{
    public RexyController rexy;
    public RectTransform fuelFill;         // pivot is on the left, so scaling X drains it
    public Image fuelFillImage;
    public Image[] comboDots;
    public Text heightText, bestText, statusText;

    public Color fuelColour = new Color(1f, 0.6f, 0.15f);
    public Color lowFuelColour = new Color(0.9f, 0.2f, 0.2f);
    public Color emptyDotColour = new Color(1f, 1f, 1f, 0.25f);
    [Range(0f, 1f)] public float lowFuel = 0.25f;

    void Start() =>
        bestText.text = $"Best {GameManager.BestHeight:0} m high, {GameManager.BestDistance:0} m far";

    void Update()
    {
        float fuel = rexy.Fuel / rexy.cfg.fuelMax;
        fuelFill.localScale = new Vector3(fuel, 1f, 1f);
        fuelFillImage.color = fuel < lowFuel ? lowFuelColour : fuelColour;

        for (int i = 0; i < comboDots.Length; i++)
            comboDots[i].color = i < rexy.ComboCount ? rexy.level.fruitColours[rexy.ComboColour] : emptyDotColour;

        heightText.text = $"{rexy.Height:0} / {rexy.level.goalHeight:0} m   Distance {rexy.Distance:0} m";
        statusText.text = Hint();
    }

    string Hint()
    {
        switch (rexy.Current)
        {
            case RexyController.State.Ready: return "TAP TO RUN";
            case RexyController.State.Running: return "TAP IN THE GREEN TO JUMP!";
            case RexyController.State.Flying:
                if (rexy.IsGliding) return "GLIDING... CATCH FRUIT!";
                return rexy.Fuel > 0f ? "HOLD TO BLAST" : "NO FUEL - HOLD TO GLIDE";
            default: return "";
        }
    }
}
