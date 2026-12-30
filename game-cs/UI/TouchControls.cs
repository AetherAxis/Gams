#nullable enable
using System;
using Godot;

namespace Gams.CsGame.UI;

/// <summary>
/// 玩家输入统一出口：桌面键盘（WASD/方向键/Shift/E/R）与手机触屏摇杆/按钮在此合流，
/// 世界视图只读这里的状态，不直接区分键鼠/触摸。
/// </summary>
public static class MobileInput
{
    /// <summary>当前是否启用触屏 UI（iOS/Android/触摸屏，或桌面调试参数 --touch）。</summary>
    public static bool TouchMode { get; set; }

    /// <summary>虚拟摇杆方向（x 右、y 下，模长 0..1）。</summary>
    public static Vector2 Move { get; set; }

    /// <summary>摇杆推到底（或设备键盘 Shift）＝疾行。</summary>
    public static bool Sprint { get; set; }

    /// <summary>交互键是否正被按住（长按不重复触发）。</summary>
    public static bool InteractHeld { get; private set; }

    /// <summary>本帧附近有可交互目标（虚拟按键高亮提示）。</summary>
    public static bool InteractAvailable { get; set; }

    public static bool OutfitPressed { get; private set; }

    private static bool _interactPressed;

    public static void SetInteract(bool held)
    {
        if (held && !InteractHeld) _interactPressed = true;
        InteractHeld = held;
    }

    public static bool ConsumeInteractPressed()
    {
        if (!_interactPressed) return false;
        _interactPressed = false;
        return true;
    }

    public static bool ConsumeOutfitPressed()
    {
        if (!OutfitPressed) return false;
        OutfitPressed = false;
        return true;
    }

    public static void Reset()
    {
        Move = Vector2.Zero;
        Sprint = false;
        InteractHeld = false;
        InteractAvailable = false;
        _interactPressed = false;
        OutfitPressed = false;
    }
}

/// <summary>
/// 手机端触屏操作层（左下虚拟摇杆＋右下交互/视角键）：
/// 纯 Control 自绘，_Input 直接处理 ScreenTouch/ScreenDrag 多点触控（不依赖鼠标模拟，
/// 左手摇杆与右手交互可同时按）；桌面端带 --touch 参数时用鼠标拖拽预览同一套布局。
/// </summary>
public partial class TouchControls : Control
{
    private const float JoystickRingRadius = 96f;
    private const float JoystickGrabRadius = 124f;
    private const float JoystickTravel = 54f;
    private const float ActionButtonRadius = 62f;
    private const float ViewButtonRadius = 36f;

    private readonly Action _toggleView;
    private bool _enabled = true;
    private int _moveTouch = -1;
    private int _actionTouch = -1;
    private bool _mouseMove;
    private bool _mouseAction;
    private float _rightInset;

    public TouchControls(Action toggleView)
    {
        _toggleView = toggleView;
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        Visible = enabled;
        if (!enabled) ReleaseAll();
    }

    public void SetRightInset(float pixels)
    {
        _rightInset = pixels;
        QueueRedraw();
    }

    private Vector2 MoveCenter => new(150f, Size.Y - 150f);
    private Vector2 ActionCenter => new(Size.X - _rightInset - 118f, Size.Y - 138f);
    private Vector2 ViewCenter => new(Size.X - _rightInset - 224f, Size.Y - 76f);

    /// <summary>触屏平台走 ScreenTouch；桌面预览（--touch）才接收鼠标。</summary>
    private static bool UseMouseFallback
    {
        get
        {
            var os = OS.GetName();
            return os != "iOS" && os != "Android";
        }
    }

    public override void _ExitTree()
    {
        ReleaseAll();
    }

    public override void _Process(double delta)
    {
        if (_enabled) QueueRedraw();
    }

    public override void _Input(InputEvent @event)
    {
        if (!_enabled) return;

        if (@event is InputEventScreenTouch touch)
        {
            if (touch.Pressed) Press(touch.Index, touch.Position);
            else Release(touch.Index);
            return;
        }
        if (@event is InputEventScreenDrag drag)
        {
            if (drag.Index == _moveTouch)
            {
                UpdateMove(drag.Position);
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (!UseMouseFallback) return;

        if (@event is InputEventMouseButton mouse && mouse.ButtonIndex == MouseButton.Left)
        {
            if (mouse.Pressed) Press(-10, mouse.Position);
            else
            {
                if (_mouseMove) Release(-10);
                if (_mouseAction) Release(_actionTouch);
            }
        }
        else if (@event is InputEventMouseMotion motion && _mouseMove)
        {
            UpdateMove(motion.Position);
            GetViewport().SetInputAsHandled();
        }
    }

    private void Press(int pointerId, Vector2 pos)
    {
        if (_moveTouch < 0 && pos.DistanceTo(MoveCenter) <= JoystickGrabRadius)
        {
            _moveTouch = pointerId;
            if (pointerId == -10) _mouseMove = true;
            UpdateMove(pos);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_actionTouch < 0 && pos.DistanceTo(ActionCenter) <= ActionButtonRadius + 16f)
        {
            _actionTouch = pointerId;
            if (pointerId == -10) _mouseAction = true;
            MobileInput.SetInteract(true);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (pos.DistanceTo(ViewCenter) <= ViewButtonRadius + 16f)
        {
            _toggleView?.Invoke();
            GetViewport().SetInputAsHandled();
        }
    }

    private void Release(int pointerId)
    {
        if (pointerId == _moveTouch)
        {
            _moveTouch = -1;
            _mouseMove = false;
            MobileInput.Move = Vector2.Zero;
            MobileInput.Sprint = false;
            GetViewport().SetInputAsHandled();
        }
        else if (pointerId == _actionTouch)
        {
            _actionTouch = -1;
            _mouseAction = false;
            MobileInput.SetInteract(false);
            GetViewport().SetInputAsHandled();
        }
    }

    private void ReleaseAll()
    {
        _moveTouch = -1;
        _actionTouch = -1;
        _mouseMove = false;
        _mouseAction = false;
        MobileInput.Move = Vector2.Zero;
        MobileInput.Sprint = false;
        MobileInput.SetInteract(false);
        MobileInput.ConsumeInteractPressed();
    }

    private void UpdateMove(Vector2 pos)
    {
        var v = (pos - MoveCenter) / JoystickTravel;
        if (v.Length() > 1f) v = v.Normalized();
        if (v.Length() < 0.12f) v = Vector2.Zero;
        MobileInput.Move = v;
        MobileInput.Sprint = v.Length() >= 0.92f;
    }

    public override void _Draw()
    {
        if (Size.X < 1f || Size.Y < 1f) return;
        var font = GameFont.Regular;

        // 摇杆底座
        var moveCenter = MoveCenter;
        DrawCircle(moveCenter, JoystickRingRadius, new Color(0.02f, 0.03f, 0.04f, 0.34f));
        DrawArc(moveCenter, JoystickRingRadius, 0f, MathF.Tau, 48, new Color(1f, 0.87f, 0.55f, 0.55f), 3f, true);
        DrawArc(moveCenter, JoystickTravel, 0f, MathF.Tau, 40, new Color(1f, 1f, 1f, 0.16f), 2f, true);
        var knob = moveCenter + MobileInput.Move * JoystickTravel;
        DrawCircle(knob, 34f, new Color(0.95f, 0.80f, 0.46f, 0.78f));
        DrawArc(knob, 34f, 0f, MathF.Tau, 32, new Color(1f, 0.95f, 0.78f, 0.9f), 2.5f, true);
        DrawString(font, new Vector2(moveCenter.X - 90f, moveCenter.Y - JoystickRingRadius - 12f),
            "移动 · 推到底疾行", HorizontalAlignment.Center, 180f, 14,
            new Color(1f, 0.93f, 0.72f, 0.78f));

        // 交互键（附近有目标时高亮）
        var actionCenter = ActionCenter;
        var ready = MobileInput.InteractAvailable;
        var pressed = MobileInput.InteractHeld;
        var fill = pressed
            ? new Color(0.95f, 0.72f, 0.30f, 0.92f)
            : ready
                ? new Color(0.88f, 0.66f, 0.26f, 0.82f)
                : new Color(0.10f, 0.13f, 0.16f, 0.58f);
        DrawCircle(actionCenter, ActionButtonRadius, fill);
        DrawArc(actionCenter, ActionButtonRadius, 0f, MathF.Tau, 40,
            ready ? new Color(1f, 0.92f, 0.66f, 0.95f) : new Color(1f, 1f, 1f, 0.35f), 3.5f, true);
        DrawString(font, new Vector2(actionCenter.X - 70f, actionCenter.Y + 9f),
            "交互", HorizontalAlignment.Center, 140f, 26,
            ready ? Colors.White : new Color(0.85f, 0.9f, 0.95f, 0.8f));

        // 视角切换键（2D/3D）
        var viewCenter = ViewCenter;
        DrawCircle(viewCenter, ViewButtonRadius, new Color(0.06f, 0.09f, 0.11f, 0.58f));
        DrawArc(viewCenter, ViewButtonRadius, 0f, MathF.Tau, 32, new Color(1f, 1f, 1f, 0.35f), 2.5f, true);
        DrawString(font, new Vector2(viewCenter.X - 40f, viewCenter.Y + 6f),
            "视角", HorizontalAlignment.Center, 80f, 17, new Color(0.95f, 0.93f, 0.85f, 0.9f));
    }
}
