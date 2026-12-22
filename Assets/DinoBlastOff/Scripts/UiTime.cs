using UnityEngine;

// The clock for menu animations. It ignores Time.timeScale, so menus still move while the game is
// paused. While a video is recorded, Unity's unscaled time runs at the computer's real speed and
// not at the video's, so the fixed step of the recording is used instead.
public static class UiTime
{
    public static float Delta => Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
}