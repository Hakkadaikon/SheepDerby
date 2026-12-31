namespace SheepDerby.ViewModel;

/// <summary>画面に出す文字への直し方。</summary>
public static class Format
{
    /// <summary>フレーム数を 1:23.45 の形にする。</summary>
    public static string Time(int ticks)
    {
        if (ticks <= 0) return "-:--.--";
        var hundredths = (int)((long)ticks * 100 / 60);
        return $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";
    }

    /// <summary>記録との差。速ければ -。</summary>
    public static string Difference(int ticks) => (ticks < 0 ? "-" : "+") + $"{System.Math.Abs(ticks) / 60f:0.00}";
}
