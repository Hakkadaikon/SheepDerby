using UnityEngine;

namespace SheepDerby.View;

static class Vec
{
    /// <summary>計算の座標は Unity と同じ向きなので、入れ物を替えるだけでよい。</summary>
    public static Vector3 ToUnity(this System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
