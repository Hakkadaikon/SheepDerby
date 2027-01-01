using System;
using R3;
using SheepDerby.Model.Race;
using SheepDerby.Model.Session;
using UnityEngine;
using UnityEngine.InputSystem;
using PlayerInput = SheepDerby.Model.Race.PlayerInput;

namespace SheepDerby.View;

/// <summary>
/// 手元のキーボードとゲームパッドと、画面のボタン。画面の更新と計算の1フレームはずれるので、
/// 間に押されたボタンは溜めておき、次の計算に必ず渡す。
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class LocalInput : MonoBehaviour, IInputSource
{
    /// <summary>操作の割り当て。遊び方の画面にもこの順で出す。</summary>
    public static readonly (Buttons Button, string Name, string Keys, string Pad, string[] Paths)[] Map =
    [
        (Buttons.Accel, "走る", "W / ↑", "A / RT", ["<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/buttonSouth", "<Gamepad>/rightTrigger"]),
        (Buttons.Brake, "止まる・後ずさり", "S / ↓", "B / LT", ["<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/buttonEast", "<Gamepad>/leftTrigger"]),
        (Buttons.Drift, "跳ねる・ドリフト", "Space", "RB", ["<Keyboard>/space", "<Gamepad>/rightShoulder"]),
        (Buttons.Ram, "頭突き", "J / 左Shift", "X", ["<Keyboard>/j", "<Keyboard>/leftShift", "<Gamepad>/buttonWest"]),
        (Buttons.Item, "アイテムを使う", "K / E", "Y / LB", ["<Keyboard>/k", "<Keyboard>/e", "<Gamepad>/buttonNorth", "<Gamepad>/leftShoulder"]),
        (Buttons.Back, "後ろを見る", "L / Q", "右スティック押し込み", ["<Keyboard>/l", "<Keyboard>/q", "<Gamepad>/rightStickPress"]),
    ];

    readonly InputAction[] actions = new InputAction[Map.Length];
    readonly Subject<Unit> pausePressed = new();
    InputAction left, right, stick, pause;
    Buttons held, latched, blocked, touched;
    float steer;
    bool active;
    RacePhase lastPhase;
    PlayerInput? injected;

    public ReactiveProperty<bool> IsGamepad { get; } = new(false);
    /// <summary>画面に触れて遊んでいる。キーかゲームパッドに触ると戻る。</summary>
    public ReactiveProperty<bool> IsTouch { get; } = new(Application.isMobilePlatform);
    public Observable<Unit> PausePressed => pausePressed;
    public bool LookBack => ((held | touched) & Buttons.Back) != 0;

    /// <summary>画面のハンドル。-1〜1。</summary>
    public float TouchSteer { get; set; }
    /// <summary>画面のボタン。計算の合間に押して離しても拾う。</summary>
    public void Touch(Buttons button, bool down)
    {
        if (!down) { touched &= ~button; return; }
        touched |= button;
        if (active) latched |= button;
    }
    public void Pause() => pausePressed.OnNext(Unit.Default);

    /// <summary>レース中だけ true。切り替え直後は、押しっぱなしの決定ボタンを操作として扱わない。</summary>
    public bool Active
    {
        get => active;
        set
        {
            if (active == value) return;
            active = value;
            (latched, held, steer, touched, TouchSteer) = (0, 0, 0, 0, 0);
            blocked = Buttons.Drift | Buttons.Ram | Buttons.Item; // 走るボタンは、押したままでもすぐ効かせる
        }
    }

    void Awake()
    {
        for (var i = 0; i < Map.Length; i++) actions[i] = Button(Map[i].Name, Map[i].Paths);
        left = Button("Left", "<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left");
        right = Button("Right", "<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right");
        pause = Button("Pause", "<Keyboard>/escape", "<Gamepad>/start");
        stick = new InputAction("Stick", InputActionType.Value, "<Gamepad>/leftStick/x", processors: "axisDeadzone(min=0.15,max=0.92)");
        stick.Enable();

        static InputAction Button(string name, params string[] paths)
        {
            var x = new InputAction(name, InputActionType.Button);
            foreach (var path in paths) x.AddBinding(path);
            x.Enable();
            return x;
        }
    }

    void OnDestroy()
    {
        foreach (var x in actions) x?.Dispose();
        foreach (var x in (ReadOnlySpan<InputAction>)[left, right, stick, pause]) x?.Dispose();
    }

    void Update()
    {
        DetectDevice();
        if (pause.WasPressedThisFrame()) pausePressed.OnNext(Unit.Default);
        if (!active) return;
        var now = Buttons.None;
        for (var i = 0; i < actions.Length; i++)
        {
            var button = Map[i].Button;
            if (actions[i].IsPressed()) now |= button;
            else if (!actions[i].WasPressedThisFrame()) { blocked &= ~button; continue; }
            if ((blocked & button) == 0) latched |= button; // 1フレームの間に押して離しても拾う
        }
        held = now & ~blocked;
        var keys = (right.IsPressed() ? 1f : 0) - (left.IsPressed() ? 1f : 0);
        var analog = stick.ReadValue<float>();
        steer = Mathf.Abs(keys) > Mathf.Abs(analog) ? keys : analog;
    }

    void DetectDevice()
    {
        if (Gamepad.current is { } pad && (Mathf.Abs(pad.leftStick.ReadValue().x) > 0.4f || pad.buttonSouth.isPressed || pad.buttonEast.isPressed || pad.startButton.isPressed || pad.rightTrigger.isPressed || pad.dpad.ReadValue() != Vector2.zero)) (IsGamepad.Value, IsTouch.Value) = (true, false);
        else if (Keyboard.current is { anyKey: { wasPressedThisFrame: true } }) (IsGamepad.Value, IsTouch.Value) = (false, false);
        else if (Touchscreen.current is { } screen && screen.primaryTouch.press.wasPressedThisFrame) (IsGamepad.Value, IsTouch.Value) = (false, true);
    }

    /// <summary>自動確認用。実際の入力の代わりに使う。null で元に戻る。</summary>
    internal PlayerInput? Injected { set => injected = value; }
    /// <summary>自動確認用の自動操縦。</summary>
    internal IInputSource Autopilot { get; set; }
    internal bool IsInjected => injected is not null || Autopilot is not null;

    public bool TryGet(int tick, Simulation simulation, out PlayerInput input)
    {
        if (Autopilot is not null) return Autopilot.TryGet(tick, simulation, out input);
        var phase = simulation.State.Phase;
        if (lastPhase is RacePhase.Countdown && phase is not RacePhase.Countdown) touched &= ~Buttons.Drift; // 合図まで「走る」だった指で、跳ねないようにする
        lastPhase = phase;
        input = injected ?? (IsTouch.Value ? PlayerInput.FromTouch(TouchSteer, touched | latched, phase) : PlayerInput.From(steer, held | latched));
        latched = 0;
        return true;
    }
}
