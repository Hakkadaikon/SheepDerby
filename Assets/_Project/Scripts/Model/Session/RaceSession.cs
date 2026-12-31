using System;
using System.Collections.Generic;
using SheepDerby.Model.Balance;
using SheepDerby.Model.Race;

namespace SheepDerby.Model.Session;

/// <summary>1人分の操作の出どころ。手元の操作・CPU・（将来の）通信相手を同じに扱う。</summary>
public interface IInputSource
{
    /// <summary>tick の操作がまだ届いていなければ false。レースはそこで待つ。</summary>
    bool TryGet(int tick, Simulation simulation, out PlayerInput input);
}

/// <summary>レース1回。全員の操作がそろった分だけ進む。</summary>
public sealed class RaceSession(BalanceSet balance, RaceConfig config, IReadOnlyList<IInputSource> sources, int localPlayer)
{
    readonly PlayerInput[] inputs = new PlayerInput[sources.Count];

    public Simulation Simulation { get; } = new(balance, config);
    public RaceConfig Config => config;
    public RaceState State => Simulation.State;
    public IReadOnlyList<RaceEvent> Events => Simulation.Events;
    /// <summary>この画面で操作している走者の番号。</summary>
    public int LocalPlayer => localPlayer;
    /// <summary>直前の1フレームの全員の操作。記録や送信に使う。</summary>
    public ReadOnlySpan<PlayerInput> LastInputs => inputs;

    /// <summary>1フレーム進める。誰かの操作がまだ届いていなければ進めずに false。</summary>
    public bool TryStep()
    {
        for (var i = 0; i < inputs.Length; i++)
            if (!sources[i].TryGet(State.Tick, Simulation, out inputs[i])) return false;
        Simulation.Step(inputs);
        return true;
    }
}
