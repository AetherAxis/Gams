using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Gams.CsGame.Content;

namespace Gams.CsGame.UI;

/// <summary>
/// 游戏内百科浏览器（取代原 wiki 的查阅职能，不读取 wiki/ 目录）：
/// 左栏＝百科目录（货品 / 四艺谱系 / 自然生态 / 修炼与成长）＋搜索；右栏＝页面正文。
/// 页面内容全部由 GuideWidgets 从 content/*.yaml 正本（经 GameContent 门面）现场生成，
/// 再经 GuideMarkdown 转 BBCode 交给 RichTextLabel——wiki 退休后游戏内信息照常完整。
/// </summary>
public partial class GuideBrowser : Control
{
    private readonly Dictionary<string, Button> _buttons = new();
    private VBoxContainer _navList = null!;
    private LineEdit _search = null!;
    private Label _crumb = null!;
    private Label _header = null!;
    private ScrollContainer _scroll = null!;
    private RichTextLabel _content = null!;
    private string _currentRoute = "goods";
    private int _pageCount;

    private static readonly Color BgColor = new(0.055f, 0.070f, 0.086f);
    private static readonly Color PanelColor = new(0.078f, 0.098f, 0.122f);
    private static readonly Color GoldColor = new(0.91f, 0.78f, 0.48f);
    private static readonly Color DimColor = new(0.60f, 0.66f, 0.74f);
    private static readonly Color TextColor = new(0.86f, 0.89f, 0.93f);

    public override void _Ready()
    {
        _pageCount = GuideContent.Pages.Count;

        var bg = new ColorRect { Color = BgColor };
        AddChild(bg);
        bg.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var root = new HBoxContainer();
        root.AddThemeConstantOverride("separation", 0);
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        root.AddChild(BuildSidebar());
        root.AddChild(BuildContentPane());

        RebuildNav();
        ShowPage("goods");
    }

    private Control BuildSidebar()
    {
        var panel = new PanelContainer { CustomMinimumSize = new Vector2(330, 0) };
        var style = new StyleBoxFlat
        {
            BgColor = PanelColor,
            BorderWidthRight = 1,
            BorderColor = new Color(0.16f, 0.20f, 0.25f),
        };
        panel.AddThemeStyleboxOverride("panel", style);

        var margin = new MarginContainer();
        margin.AddThemeConstantOverride("margin_left", 14);
        margin.AddThemeConstantOverride("margin_right", 12);
        margin.AddThemeConstantOverride("margin_top", 14);
        margin.AddThemeConstantOverride("margin_bottom", 12);
        panel.AddChild(margin);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 8);
        margin.AddChild(vbox);

        var title = new Label { Text = "修仙录 · 游戏内百科" };
        title.AddThemeFontSizeOverride("font_size", 19);
        title.AddThemeColorOverride("font_color", GoldColor);
        vbox.AddChild(title);

        var sub = new Label { Text = $"content/*.yaml 正本 · {_pageCount} 页（不依赖 wiki）" };
        sub.AddThemeFontSizeOverride("font_size", 12);
        sub.AddThemeColorOverride("font_color", DimColor);
        vbox.AddChild(sub);

        _search = new LineEdit
        {
            PlaceholderText = "搜索页面标题或内容…",
            ClearButtonEnabled = true,
        };
        _search.TextChanged += _ => RebuildNav();
        vbox.AddChild(_search);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        vbox.AddChild(scroll);

        _navList = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _navList.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_navList);
        return panel;
    }

    private Control BuildContentPane()
    {
        var margin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        margin.AddThemeConstantOverride("margin_left", 26);
        margin.AddThemeConstantOverride("margin_right", 22);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 12);

        var vbox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        vbox.AddThemeConstantOverride("separation", 6);
        margin.AddChild(vbox);

        _crumb = new Label { Text = "" };
        _crumb.AddThemeFontSizeOverride("font_size", 12);
        _crumb.AddThemeColorOverride("font_color", DimColor);
        vbox.AddChild(_crumb);

        _header = new Label
        {
            Text = "货品目录",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _header.AddThemeFontSizeOverride("font_size", 26);
        _header.AddThemeColorOverride("font_color", GoldColor);
        vbox.AddChild(_header);

        var separator = new HSeparator();
        vbox.AddChild(separator);

        _scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        vbox.AddChild(_scroll);

        var contentMargin = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        contentMargin.AddThemeConstantOverride("margin_left", 4);
        contentMargin.AddThemeConstantOverride("margin_right", 16);
        contentMargin.AddThemeConstantOverride("margin_top", 6);
        contentMargin.AddThemeConstantOverride("margin_bottom", 20);
        _scroll.AddChild(contentMargin);

        _content = new RichTextLabel
        {
            BbcodeEnabled = true,
            FitContent = true,
            ScrollActive = false,
            SelectionEnabled = true,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _content.AddThemeFontSizeOverride("normal_font_size", 15);
        _content.AddThemeFontSizeOverride("bold_font_size", 15);
        _content.AddThemeFontSizeOverride("code_font_size", 14);
        _content.AddThemeConstantOverride("line_separation", 6);
        _content.AddThemeColorOverride("default_color", TextColor);
        _content.MetaClicked += OnMetaClicked;
        contentMargin.AddChild(_content);
        return margin;
    }

    private void RebuildNav()
    {
        foreach (var child in _navList.GetChildren()) child.QueueFree();
        _buttons.Clear();

        var query = _search.Text.Trim();
        foreach (var group in GuideContent.Groups)
        {
            var pages = query.Length == 0
                ? group.Pages
                : group.Pages.Where(p =>
                    p.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || p.Markdown.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (pages.Count == 0) continue;

            var groupLabel = new Label { Text = group.Title };
            groupLabel.AddThemeFontSizeOverride("font_size", 13);
            groupLabel.AddThemeColorOverride("font_color", GoldColor);
            _navList.AddChild(groupLabel);

            foreach (var page in pages)
            {
                var route = page.Route;
                var button = new Button
                {
                    Text = "   " + page.Title,
                    Flat = true,
                    Alignment = HorizontalAlignment.Left,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    ClipText = false,
                };
                button.AddThemeFontSizeOverride("font_size", 15);
                button.AddThemeColorOverride("font_color", TextColor);
                button.AddThemeColorOverride("font_hover_color", GoldColor);
                button.AddThemeColorOverride("font_pressed_color", GoldColor);
                button.Pressed += () => ShowPage(route);
                _navList.AddChild(button);
                _buttons[page.Route] = button;
            }
        }

        if (query.Length > 0 && _buttons.Count == 0)
        {
            var empty = new Label
            {
                Text = $"没有匹配「{query}」的页面",
                Modulate = new Color(1, 1, 1, 0.7f),
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            _navList.AddChild(empty);
        }
        UpdateHighlight();
    }

    private void UpdateHighlight()
    {
        foreach (var (route, button) in _buttons)
            button.Modulate = route == _currentRoute ? new Color(1f, 0.86f, 0.55f) : Colors.White;
    }

    /// <summary>显示一页（站内链接 / 侧栏点击入口）。</summary>
    public void ShowPage(string rawRoute)
    {
        var route = GuideContent.NormalizeRoute(rawRoute);
        var page = GuideContent.Find(route);
        if (page is null)
        {
            _crumb.Text = "未找到页面";
            _header.Text = route;
            _content.Clear();
            _content.AppendText($"[color=#e0b45c]没有这个百科页面：{Escape(route)}[/color]\n\n[color=#9aa7b8]可点击左侧目录返回。[/color]");
            return;
        }

        _currentRoute = page.Route;
        _crumb.Text = $"{page.Category} · 数据来自 content/*.yaml 正本";
        _header.Text = page.Title;
        _content.Clear();
        _content.AppendText(GuideMarkdown.ToBbcode(page.Markdown));
        _scroll.SetDeferred("scroll_vertical", 0);
        UpdateHighlight();
    }

    private void OnMetaClicked(Variant meta)
    {
        var target = meta.AsString();
        if (string.IsNullOrWhiteSpace(target)) return;
        if (target.StartsWith("http://", StringComparison.Ordinal) || target.StartsWith("https://", StringComparison.Ordinal))
        {
            OS.ShellOpen(target);
            return;
        }
        ShowPage(target);
    }

    private static string Escape(string s) => s.Replace("[", "[lb]").Replace("]", "[rb]");
}
