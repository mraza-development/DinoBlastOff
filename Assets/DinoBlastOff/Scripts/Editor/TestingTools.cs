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

    [MenuItem("Dino Blast-Off/Testing/Reset Save")]
    static void ResetSave()
    {
        if (!EditorUtility.DisplayDialog("Reset save", "Delete all progress on this computer?", "Reset", "Cancel")) return;
        SaveSystem.ResetProgress();
    }
}
