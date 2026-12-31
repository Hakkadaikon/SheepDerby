using UnityEngine;

namespace SheepDerby.View;

/// <summary>表示を進める時計。ふだんは実時間で、紹介動画を1コマずつ撮る間だけ、コマの長さで進む。</summary>
public static class FrameClock
{
    static bool Filming => Time.captureDeltaTime > 0;
    public static float Delta => Filming ? Time.deltaTime : Time.unscaledDeltaTime;
    public static float Now => Filming ? Time.time : Time.unscaledTime;
}
