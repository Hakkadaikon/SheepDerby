using System;

namespace SheepDerby.Model.Race;

[Flags]
public enum Buttons : byte { None = 0, Accel = 1, Brake = 2, Drift = 4, Ram = 8, Item = 16, Back = 32 }

/// <summary>1人の1フレーム分の操作。送り合うのはこの2バイトだけで足りる。</summary>
/// <param name="Steer">-100（左いっぱい）〜100（右いっぱい）</param>
public readonly record struct PlayerInput(sbyte Steer, Buttons Buttons)
{
    public static PlayerInput From(float steer, Buttons buttons) => new((sbyte)MathF.Round(Math.Clamp(steer, -1, 1) * 100), buttons);
    public float Turn => Steer / 100f;
    public bool Has(Buttons b) => (Buttons & b) != 0;
}
