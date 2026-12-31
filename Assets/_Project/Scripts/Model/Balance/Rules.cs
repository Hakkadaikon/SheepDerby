using System;

namespace SheepDerby.Model.Balance;

/// <summary>rules.csv の値。名前はここのプロパティ名と同じ。時間はフレーム（毎秒60）。</summary>
public sealed class Rules(Func<string, float> read)
{
    /// <summary>最高速 (m/s)</summary>
    public float TopSpeed { get; } = read(nameof(TopSpeed));
    public float PlayerRate { get; } = read(nameof(PlayerRate));
    /// <summary>加速の強さ</summary>
    public float Acceleration { get; } = read(nameof(Acceleration));
    /// <summary>踏まないときの減速</summary>
    public float Coast { get; } = read(nameof(Coast));
    /// <summary>ブレーキの減速 (m/s2)</summary>
    public float Brake { get; } = read(nameof(Brake));
    /// <summary>後ずさりの速さ</summary>
    public float ReverseSpeed { get; } = read(nameof(ReverseSpeed));
    /// <summary>曲がる速さ (rad/s)</summary>
    public float TurnRate { get; } = read(nameof(TurnRate));
    /// <summary>ハンドルが切れる速さ</summary>
    public float SteerSpeed { get; } = read(nameof(SteerSpeed));
    /// <summary>ドリフト中に必ず曲がる速さ (rad/s)</summary>
    public float DriftBase { get; } = read(nameof(DriftBase));
    /// <summary>ドリフト中にハンドルで変えられる幅</summary>
    public float DriftRange { get; } = read(nameof(DriftRange));
    /// <summary>ドリフトに入れる速さ</summary>
    public float DriftMinSpeed { get; } = read(nameof(DriftMinSpeed));
    /// <summary>ドリフト中の最高速の割合</summary>
    public float DriftSpeedRate { get; } = read(nameof(DriftSpeedRate));
    /// <summary>溜め1段目 (フレーム)</summary>
    public int DriftLevel1 { get; } = (int)read(nameof(DriftLevel1));
    /// <summary>溜め2段目</summary>
    public int DriftLevel2 { get; } = (int)read(nameof(DriftLevel2));
    /// <summary>溜め3段目</summary>
    public int DriftLevel3 { get; } = (int)read(nameof(DriftLevel3));
    /// <summary>溜め1段目の加速時間</summary>
    public int DriftBoost1 { get; } = (int)read(nameof(DriftBoost1));
    /// <summary>溜め2段目の加速時間</summary>
    public int DriftBoost2 { get; } = (int)read(nameof(DriftBoost2));
    /// <summary>溜め3段目の加速時間</summary>
    public int DriftBoost3 { get; } = (int)read(nameof(DriftBoost3));
    /// <summary>跳ねる強さ (m/s)</summary>
    public float HopSpeed { get; } = read(nameof(HopSpeed));
    /// <summary>重力 (m/s2)</summary>
    public float Gravity { get; } = read(nameof(Gravity));
    /// <summary>地面から離れる勢いの差 (m/s)</summary>
    public float JumpGap { get; } = read(nameof(JumpGap));
    /// <summary>加速中の最高速の割合</summary>
    public float BoostRate { get; } = read(nameof(BoostRate));
    /// <summary>加速中の追い足し (m/s2)</summary>
    public float BoostPush { get; } = read(nameof(BoostPush));
    /// <summary>草地での最高速の割合</summary>
    public float GrassRate { get; } = read(nameof(GrassRate));
    /// <summary>ぬかるみでの最高速の割合</summary>
    public float MudRate { get; } = read(nameof(MudRate));
    /// <summary>毛を刈られた間の最高速の割合</summary>
    public float ShornRate { get; } = read(nameof(ShornRate));
    /// <summary>驚いている間の最高速の割合</summary>
    public float StartleRate { get; } = read(nameof(StartleRate));
    /// <summary>道の外から柵までの幅 (m)</summary>
    public float Shoulder { get; } = read(nameof(Shoulder));
    /// <summary>柵に強く当たったときに残る速さ</summary>
    public float WallKeep { get; } = read(nameof(WallKeep));
    /// <summary>羊の当たりの半径 (m)</summary>
    public float Radius { get; } = read(nameof(Radius));
    /// <summary>体当たりで押し出す強さ</summary>
    public float BumpPush { get; } = read(nameof(BumpPush));
    /// <summary>押し出しの収まり方</summary>
    public float PushDrag { get; } = read(nameof(PushDrag));
    /// <summary>元気の最大</summary>
    public float StaminaMax { get; } = read(nameof(StaminaMax));
    /// <summary>元気の回復 (毎秒)</summary>
    public float StaminaRegen { get; } = read(nameof(StaminaRegen));
    /// <summary>頭突きで使う元気</summary>
    public float RamCost { get; } = read(nameof(RamCost));
    /// <summary>頭突きの時間</summary>
    public int RamFrames { get; } = (int)read(nameof(RamFrames));
    /// <summary>頭突きの後のすき</summary>
    public int RamCooldown { get; } = (int)read(nameof(RamCooldown));
    /// <summary>頭突き中の最高速の割合</summary>
    public float RamRate { get; } = read(nameof(RamRate));
    /// <summary>頭突きの届く距離 (m)</summary>
    public float RamReach { get; } = read(nameof(RamReach));
    /// <summary>頭突きで押し出す強さ</summary>
    public float RamPush { get; } = read(nameof(RamPush));
    /// <summary>転んでいる時間</summary>
    public int SpinFrames { get; } = (int)read(nameof(SpinFrames));
    /// <summary>転んだときに残る速さ</summary>
    public float SpinKeep { get; } = read(nameof(SpinKeep));
    /// <summary>毛が生えるまでの時間</summary>
    public int ShornFrames { get; } = (int)read(nameof(ShornFrames));
    /// <summary>よろけている時間</summary>
    public int StumbleFrames { get; } = (int)read(nameof(StumbleFrames));
    /// <summary>驚いている時間</summary>
    public int StartleFrames { get; } = (int)read(nameof(StartleFrames));
    /// <summary>やられた後の無敵時間</summary>
    public int InvulnFrames { get; } = (int)read(nameof(InvulnFrames));
    /// <summary>干し草の加速時間</summary>
    public int HayFrames { get; } = (int)read(nameof(HayFrames));
    /// <summary>黄金の毛の時間</summary>
    public int GoldenFrames { get; } = (int)read(nameof(GoldenFrames));
    /// <summary>黄金の毛の最高速の割合</summary>
    public float GoldenRate { get; } = read(nameof(GoldenRate));
    /// <summary>クローバーの加速時間</summary>
    public int CloverFrames { get; } = (int)read(nameof(CloverFrames));
    /// <summary>バリカンの速さ</summary>
    public float ClipperSpeed { get; } = read(nameof(ClipperSpeed));
    /// <summary>バリカンが飛ぶ時間</summary>
    public int ClipperLife { get; } = (int)read(nameof(ClipperLife));
    /// <summary>バリカンが追う曲がり (rad/s)</summary>
    public float ClipperTurn { get; } = read(nameof(ClipperTurn));
    /// <summary>干し草ロールが転がる速さ</summary>
    public float RollSpeed { get; } = read(nameof(RollSpeed));
    /// <summary>干し草ロールが残る時間</summary>
    public int RollLife { get; } = (int)read(nameof(RollLife));
    /// <summary>牧羊犬の速さ</summary>
    public float DogSpeed { get; } = read(nameof(DogSpeed));
    /// <summary>牧羊犬が走る時間</summary>
    public int DogLife { get; } = (int)read(nameof(DogLife));
    /// <summary>カウベルの届く距離 (m)</summary>
    public float BellRange { get; } = read(nameof(BellRange));
    /// <summary>アイテム箱が戻る時間</summary>
    public int BoxRespawn { get; } = (int)read(nameof(BoxRespawn));
    /// <summary>壊れた干し草が戻る時間</summary>
    public int BaleRespawn { get; } = (int)read(nameof(BaleRespawn));
    /// <summary>アイテムが決まるまでの時間</summary>
    public int RouletteFrames { get; } = (int)read(nameof(RouletteFrames));
    /// <summary>後ろに付いて引っ張られる距離 (m)</summary>
    public float SlipDistance { get; } = read(nameof(SlipDistance));
    /// <summary>引っ張られて加速するまでの時間</summary>
    public int SlipFrames { get; } = (int)read(nameof(SlipFrames));
    /// <summary>引っ張られた後の加速時間</summary>
    public int SlipBoost { get; } = (int)read(nameof(SlipBoost));
    /// <summary>合図までの時間</summary>
    public int CountdownFrames { get; } = (int)read(nameof(CountdownFrames));
    /// <summary>これより早く踏むと出遅れ</summary>
    public int StartDashEarly { get; } = (int)read(nameof(StartDashEarly));
    /// <summary>これより遅いと普通の出足</summary>
    public int StartDashLate { get; } = (int)read(nameof(StartDashLate));
    /// <summary>1着のあと打ち切るまでの時間</summary>
    public int FinishWait { get; } = (int)read(nameof(FinishWait));
}
