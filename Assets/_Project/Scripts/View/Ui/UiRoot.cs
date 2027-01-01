using System;
using R3;
using SheepDerby.ViewModel;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using VContainer;

namespace SheepDerby.View;

/// <summary>画面の土台。Canvas と全画面をコードで作り、AppFlowViewModel の状態に合わせて出し分ける。</summary>
public sealed class UiRoot : MonoBehaviour
{
    [SerializeField] internal UiArt art;
    /// <summary>使わないが参照は必要。文字の縁取りのシェーダーが、ビルドで不要と判断されて削られるのを防ぐ。</summary>
    [SerializeField] internal Material outlinedText;

    AppFlowViewModel flow;
    LocalInput input;
    RaceDriver driver;
    Hud hud;
    EventSystem events;
    MenuScreen title, rider, course, pause, result, cup, settingsPanel, howTo;
    MenuScreen[] screens = [];
    int changedFrame = -1;
    TouchPad touch;
    RaceViewModel race;
    bool playing;

    [Inject]
    public void Construct(AppFlowViewModel flow, RaceViewModel race, ResultViewModel results, RecordViewModel records, SettingsViewModel settings, CueViewModel cues, BalanceFiles balance, LocalInput input, RaceDriver driver, Sfx sfx, Voices voices)
    {
        (this.flow, this.input, this.driver, this.race) = (flow, input, driver, race);
        Action<UiSound> sound = sfx.Ui;
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        (scaler.uiScaleMode, scaler.referenceResolution, scaler.screenMatchMode, scaler.matchWidthOrHeight) = (CanvasScaler.ScaleMode.ScaleWithScreenSize, new(1920, 1080), CanvasScaler.ScreenMatchMode.Expand, 0); // 横に長いスマホでも、縦の 1080 が欠けないようにする
        gameObject.AddComponent<GraphicRaycaster>();
        events = new GameObject("EventSystem").AddComponent<EventSystem>();
        var module = events.gameObject.AddComponent<InputSystemUIInputModule>();
        module.AssignDefaultActions();
        (module.moveRepeatDelay, module.moveRepeatRate) = (0.35f, 0.09f);

        hud = new(transform, art, race, input, balance);
        touch = new(transform, input);
        title = new TitleScreen(transform, art, flow, sound);
        rider = new RiderScreen(transform, art, flow, settings, balance, cues, sound);
        course = new CourseScreen(transform, art, flow, settings, records, cues, sound);
        pause = new PauseScreen(transform, flow, sound);
        result = new ResultScreen(transform, art, flow, results, false, sound);
        cup = new ResultScreen(transform, art, flow, results, true, sound);
        settingsPanel = new SettingsPanel(transform, flow, settings, sound);
        howTo = new HowToPanel(transform, art, flow, balance, sound);
        screens = [settingsPanel, howTo, pause, result, cup, course, rider, title];
        flow.Screen.CombineLatest(flow.Panel, static (s, p) => (s, p)).Subscribe(this, static (x, self) => self.Show(x.s, x.p)).AddTo(this);
        flow.QuitCommand.Subscribe(static _ => Application.Quit()).AddTo(this);
        input.IsTouch.Subscribe(this, static (x, self) => self.touch.Visible = self.playing && x).AddTo(this);
        input.PausePressed.Subscribe(this, static (_, self) =>
        {
            if (self.changedFrame == Time.frameCount) return; // 同じ Esc で「戻る」と「一時停止」が両方働くのを防ぐ
            if (self.flow is { Panel.Value: AppPanel.None, Screen.Value: AppScreen.Race }) self.flow.PauseCommand.Execute(Unit.Default);
            else if (self.input.IsGamepad.Value && self.flow is { Panel.Value: AppPanel.None, Screen.Value: AppScreen.Pause }) self.flow.ResumeCommand.Execute(Unit.Default); // Esc は「戻る」として UI が受ける
        }).AddTo(this);
        cues.Begin(); // 声と画面がそろった
    }

    void Show(AppScreen screen, AppPanel panel)
    {
        changedFrame = Time.frameCount;
        events.sendNavigationEvents = false; // このフレームの決定・取り消しを次の画面に渡さない
        var free = panel is AppPanel.None;
        hud.Visible = screen is AppScreen.Race or AppScreen.Pause;
        playing = screen is AppScreen.Race && free;
        touch.Visible = playing && input.IsTouch.Value;
        title.Set(screen is AppScreen.Title, free);
        rider.Set(screen is AppScreen.Rider, free);
        course.Set(screen is AppScreen.Course, free);
        pause.Set(screen is AppScreen.Pause, free);
        result.Set(screen is AppScreen.Result, free);
        cup.Set(screen is AppScreen.Cup, free);
        settingsPanel.Set(panel is AppPanel.Settings, true);
        howTo.Set(panel is AppPanel.HowTo, true);
        input.Active = playing;
        if (playing) events.SetSelectedGameObject(null);
        Cursor.visible = !playing;
    }

    void Update()
    {
        if (flow is null) return;
        foreach (var x in screens) x.Tick(FrameClock.Delta);
        events.sendNavigationEvents = Time.frameCount > changedFrame;
        if (events.currentSelectedGameObject != null || flow is { Screen.Value: AppScreen.Race, Panel.Value: AppPanel.None }) return;
        foreach (var x in screens)
            if (x.IsActive) { x.Select(); break; }
    }

    void LateUpdate()
    {
        hud?.Tick(driver, FrameClock.Delta);
        touch?.Tick(race);
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && flow is { Screen.Value: AppScreen.Race } && !input.IsInjected && CaptureDriver.OutputDirectory is null) flow.PauseCommand.Execute(Unit.Default);
    }
}
