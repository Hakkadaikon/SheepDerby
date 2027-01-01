using System;

namespace SheepDerby.Model.Race;

[Flags]
public enum Buttons : byte { None = 0, Accel = 1, Brake = 2, Drift = 4, Ram = 8, Item = 16, Back = 32 }

/// <summary>1人の1フレーム分の操作。送り合うのはこの2バイトだけで足りる。</summary>
/// <param name="Steer">-100（左いっぱい）〜100（右いっぱい）</param>
public readonly record struct PlayerInput(sbyte Steer, Buttons Buttons)
{
    public static PlayerInput From(float steer, Buttons buttons) => new((sbyte)MathF.Round(Math.Clamp(steer, -1, 1) * 100), buttons);

    /// <summary>
    /// 画面に触れる操作から作る。指が足りないので、走るのは自動にする。
    /// 合図の前に走り始めると出遅れるため、その間だけは大きいボタン（ドリフト）を走るボタンとして使う。
    /// </summary>
    public static PlayerInput FromTouch(float steer, Buttons held, RacePhase phase) =>
        phase is RacePhase.Countdown ? From(steer, (held & Buttons.Drift) != 0 ? Buttons.Accel : Buttons.None)
        : From(steer, (held & Buttons.Brake) != 0 ? held : held | Buttons.Accel);

    /// <summary>指のずれ（-1〜1）をハンドルの向きにする。真ん中に少し遊びを置き、触れただけでは曲がらないようにする。</summary>
    public static float Slide(float slide)
    {
        const float play = 0.08f;
        var size = Math.Min(MathF.Abs(slide), 1);
        return size <= play ? 0 : (size - play) / (1 - play) * MathF.Sign(slide);
    }

    public float Turn => Steer / 100f;
    public bool Has(Buttons b) => (Buttons & b) != 0;
}
