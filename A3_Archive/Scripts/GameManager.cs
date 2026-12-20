using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Shows the result, saves the best records and restarts the run.
public class GameManager : MonoBehaviour
{
    const string BestHeightKey = "BestHeight";
    const string BestDistanceKey = "BestDistance";

    public RexyController rexy;
    public LevelConfig level;
    public Transform goalLine;
    public GameObject resultPanel;
    public Text resultTitle, resultBody;
    public Button restartButton;

    public static float BestHeight => PlayerPrefs.GetFloat(BestHeightKey, 0f);
    public static float BestDistance => PlayerPrefs.GetFloat(BestDistanceKey, 0f);

    void Awake()
    {
        resultPanel.SetActive(false);
        restartButton.onClick.AddListener(Restart);
        rexy.RunEnded += ShowResult;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) Restart();
    }

    // The goal line is short, so it travels along with Rexy.
    void LateUpdate()
    {
        Vector3 p = goalLine.position;
        p.x = rexy.transform.position.x;
        goalLine.position = p;
    }

    void ShowResult(bool won)
    {
        bool newBest = rexy.MaxHeight > BestHeight || rexy.Distance > BestDistance;
        PlayerPrefs.SetFloat(BestHeightKey, Mathf.Max(BestHeight, rexy.MaxHeight));
        PlayerPrefs.SetFloat(BestDistanceKey, Mathf.Max(BestDistance, rexy.Distance));
        PlayerPrefs.Save();

        resultTitle.text = won ? "YOU DID IT!" : "TRY AGAIN!";
        resultBody.text = $"Height {rexy.MaxHeight:0} / {level.goalHeight:0} m\n" +
                          $"Distance {rexy.Distance:0} m\n" +
                          $"Best {BestHeight:0} m high, {BestDistance:0} m far" +
                          (newBest ? "\nNEW BEST!" : "");
        resultPanel.SetActive(true);
        Juice.Instance.RunEnd(rexy.transform.position, won);
    }

    void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
}
