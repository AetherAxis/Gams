#nullable enable
using System;
using System.Collections.Generic;
using Godot;
using Gams.CsGame.UI;

namespace Gams.CsGame.World;

/// <summary>
/// LPC 分层角色（Demo2D/LpcPlayer.gd 移植·v3）：五层（legs/body/torso/head/hair_bun）×
/// 动作帧表（idle/walk——v3 只移走路；攻击/施法/受伤留给战斗切片）。
/// 帧表 64×64·行序＝朝向 上(0)/左(1)/下(2)/右(3)·WASD/方向键移动·Shift 疾行·R 换装。
/// 换装四套（青衫/赤霞袍/玄霄袍/素衣）——贴图 res://assets/LPC/{prefix}_{sheet}.png。
/// </summary>
public partial class LpcPlayer : CharacterBody2D
{
    private const int FrameSize = 64;
    private const int RowUp = 0, RowLeft = 1, RowDown = 2, RowRight = 3;

    private sealed record OutfitLayer(string Prefix, Color Modulate);
    private sealed record Outfit(string Name, OutfitLayer Legs, OutfitLayer Body, OutfitLayer Torso, OutfitLayer Head, OutfitLayer Hair);

    private static readonly Outfit[] Outfits =
    {
        new("青衫",
            new("legs", new Color(0.84f, 0.9f, 1.0f)),
            new("body", Colors.White),
            new("torso", new Color(0.58f, 0.84f, 0.92f)),
            new("head", Colors.White),
            new("hair_bun", new Color(0.12f, 0.1f, 0.1f))),
        new("赤霞袍",
            new("legs", new Color(0.92f, 0.72f, 0.62f)),
            new("body", Colors.White),
            new("torso", new Color(1.0f, 0.52f, 0.46f)),
            new("head", Colors.White),
            new("hair_bun", new Color(0.42f, 0.18f, 0.12f))),
        new("玄霄袍",
            new("legs", new Color(0.42f, 0.45f, 0.56f)),
            new("body", Colors.White),
            new("torso", new Color(0.36f, 0.4f, 0.58f)),
            new("head", Colors.White),
            new("hair_bun", new Color(0.06f, 0.06f, 0.1f))),
        new("素衣",
            new("legs", new Color(0.95f, 0.95f, 0.92f)),
            new("body", Colors.White),
            new("torso", new Color(0.96f, 0.95f, 0.9f)),
            new("head", Colors.White),
            new("", Colors.White)),
    };

    private const float MoveSpeed = 220f;
    private const float SprintMultiplier = 1.8f;
    private const float WalkFps = 10f, IdleFps = 2f;

    private readonly Dictionary<string, Sprite2D> _layers = new();
    private readonly Dictionary<string, Texture2D> _texCache = new();

    private int _outfitIndex;
    private bool _walking;
    private int _row = RowDown;
    private int _frame;
    private float _accum;
    private int _frameCount = 2;
    private string _sheet = "idle";
    private bool _singleRow;

    public string OutfitName => Outfits[_outfitIndex].Name;

    public override void _Ready()
    {
        foreach (var (key, z) in new[] { ("legs", 0), ("body", 1), ("torso", 2), ("head", 3), ("hair", 4) })
        {
            var spr = new Sprite2D { ZIndex = z };
            AddChild(spr);
            _layers[key] = spr;
        }
        ApplyOutfit();
        EnterSheet("idle");
    }

    public override void _PhysicsProcess(double delta)
    {
        var d = (float)delta;
        var x = KeyAxis(Key.D, Key.Right, Key.A, Key.Left);
        var y = KeyAxis(Key.S, Key.Down, Key.W, Key.Up);
        var input = new Vector2(x, y);
        if (MobileInput.Move.LengthSquared() > 0.0001f) input = MobileInput.Move;
        if (input.LengthSquared() > 1f) input = input.Normalized();

        var outfitDown = Input.IsKeyPressed(Key.R) || MobileInput.ConsumeOutfitPressed();
        if (outfitDown && !_rHeld)
        {
            _rHeld = true;
            _outfitIndex = (_outfitIndex + 1) % Outfits.Length;
            ApplyOutfit();
            EnterSheet(_sheet);
        }
        if (!outfitDown) _rHeld = false;

        var walking = input != Vector2.Zero;
        if (walking)
        {
            SetRow(input);
            if (!_walking) { _walking = true; EnterSheet("walk"); }
        }
        else if (_walking) { _walking = false; EnterSheet("idle"); }

        var speed = MoveSpeed * ((Input.IsKeyPressed(Key.Shift) || MobileInput.Sprint) ? SprintMultiplier : 1f);
        Velocity = input * speed;
        MoveAndSlide();
        AdvanceAnim(d);
    }

    private static float KeyAxis(Key positive, Key positiveAlt, Key negative, Key negativeAlt)
        => (Input.IsKeyPressed(positive) || Input.IsKeyPressed(positiveAlt) ? 1 : 0)
           - (Input.IsKeyPressed(negative) || Input.IsKeyPressed(negativeAlt) ? 1 : 0);

    private bool _rHeld;

    private void SetRow(Vector2 v)
    {
        _row = MathF.Abs(v.X) >= MathF.Abs(v.Y)
            ? (v.X > 0 ? RowRight : RowLeft)
            : (v.Y > 0 ? RowDown : RowUp);
    }

    private void EnterSheet(string sheet)
    {
        _sheet = sheet;
        _frame = 0;
        _accum = 0;
        var outfit = Outfits[_outfitIndex];
        foreach (var (key, cfg) in new[] { ("legs", outfit.Legs), ("body", outfit.Body), ("torso", outfit.Torso), ("head", outfit.Head), ("hair", outfit.Hair) })
        {
            var spr = _layers[key];
            if (cfg.Prefix.Length == 0) { spr.Visible = false; continue; }
            var path = $"res://assets/LPC/{cfg.Prefix}_{sheet}.png";
            if (!_texCache.TryGetValue(path, out var tex))
            {
                tex = ResourceLoader.Exists(path) ? ResourceLoader.Load<Texture2D>(path) : null;
                _texCache[path] = tex!;
            }
            if (tex == null) { spr.Visible = false; continue; }
            spr.Visible = true;
            spr.Texture = tex;
            spr.Hframes = tex.GetWidth() / FrameSize;
            spr.Vframes = tex.GetHeight() / FrameSize;
            spr.Modulate = cfg.Modulate;
            _singleRow = spr.Vframes == 1;
            if (key == "legs") _frameCount = spr.Hframes;
        }
        UpdateFrame();
    }

    private void ApplyOutfit() { /* 染色在 EnterSheet 应用（v3 简化） */ }

    private void AdvanceAnim(float delta)
    {
        var fps = _walking ? WalkFps : IdleFps;
        _accum += delta * fps;
        while (_accum >= 1f)
        {
            _accum -= 1f;
            _frame++;
            if (_frame >= _frameCount) _frame = 0;
        }
        UpdateFrame();
    }

    private void UpdateFrame()
    {
        var y = _singleRow ? 0 : _row;
        foreach (var spr in _layers.Values)
            if (spr.Visible)
                spr.FrameCoords = new Vector2I(Math.Min(_frame, spr.Hframes - 1), Math.Min(y, spr.Vframes - 1));
    }
}
