using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Windows.UI;

namespace SpinoraNative;

public sealed partial class LyricsViewControl : UserControl
{
    public sealed class LyricLine
    {
        public long TimeMs { get; init; }
        public string Text { get; init; } = string.Empty;
        public string Translation { get; init; } = string.Empty;
        public string Pronunciation { get; init; } = string.Empty;
        public string PronLang { get; init; } = string.Empty;
    }

    private sealed class LyricSlot
    {
        public int Offset { get; init; } // -4 .. +4 (0 = fixed center active slot)
        public Button Button { get; init; } = null!;
        public StackPanel ContentStack { get; init; } = null!;
        public TextBlock Block { get; init; } = null!;
        public TextBlock? SweepBlock { get; init; }
        public InsetClip? SweepClip { get; set; }
        public TextBlock PronBlock { get; init; } = null!;
        public TextBlock TransBlock { get; init; } = null!;
        public Border BlurOverlay { get; init; } = null!;
        public Image? GlyphHdrImage { get; set; }
        public CanvasImageSource? GlyphHdrSource { get; set; }
        public CompositionPropertySet? BlurProps { get; set; }
        public long TargetMs { get; set; }
    }

    private readonly List<LyricLine> _lines = new();
    private readonly List<LyricSlot> _slots = new();
    private int _activeIndex = -1;
    private int _viewCenterIndex = -1;
    private long _lastPositionMs;
    private string _currentTrackKey = string.Empty;
    private bool _manualScrollPaused;
    private double _responsiveScale = 1.0;
    private double _userFontSizeScale = 1.0;
    private string _textAlignmentMode = "left";
    private long _lastGlyphGlowTick;

    private string _fontFamilyName = "Microsoft YaHei UI";
    private string _latinFontName = "Segoe UI Variable Display";
    private string _colorTheme = "auto";
    private string _scrollAnimMode = "spring";
    private string _activeAnimMode = "pop";
    private bool _ambientImmersionMode;
    private Grid? _contextOverlay;
    private LiquidGlassControl? _contextCard;
    private StackPanel? _contextItemsPanel;
    private bool _showTranslation = true;
    private bool _showPronunciation = true;
    private bool _pronEnglish;
    private bool _pronMandarin;
    private bool _pronCantonese;
    private bool _autoMachineTranslate = true;
    private bool _isMachineTranslated;
    private string _lastTitle = string.Empty;
    private string _lastArtist = string.Empty;
    private string _lastAlbum = string.Empty;
    private long _lastDurationMs;
    private bool _lastConvertToSimplified = true;
    private Color _dynamicAccentColor = Color.FromArgb(255, 196, 181, 253);
    private bool _isLightCover;
    private Color _adaptivePrimaryColor = Colors.White;
    private Color _adaptiveSecondaryColor = Color.FromArgb(235, 255, 255, 255);
    private Color _adaptiveDarkColor = Color.FromArgb(255, 24, 28, 42);
    private Color _adaptiveLightColor = Color.FromArgb(255, 224, 232, 248);

    public event Action<long>? SeekRequested;
    public event Action<bool>? ManualScrollStateChanged;

    public LyricsViewControl()
    {
        InitializeComponent();
        if (Content is FrameworkElement root)
        {
            LyricsViewport ??= root.FindName(nameof(LyricsViewport)) as Grid ?? root as Grid;
            LyricsUpperStack ??= root.FindName(nameof(LyricsUpperStack)) as StackPanel;
            LyricsActiveHost ??= root.FindName(nameof(LyricsActiveHost)) as Grid;
            LyricsLowerStack ??= root.FindName(nameof(LyricsLowerStack)) as StackPanel;
            EmptyLyricsText ??= root.FindName(nameof(EmptyLyricsText)) as TextBlock;
            _contextOverlay = root.FindName("LyricsContextOverlay") as Grid;
            _contextCard = root.FindName("LyricsContextCard") as LiquidGlassControl;
            _contextItemsPanel = root.FindName("LyricsContextItemsPanel") as StackPanel;
            if (_contextOverlay != null)
            {
                _contextOverlay.PointerPressed += (_, ev) =>
                {
                    if (_contextCard != null)
                    {
                        var pt = ev.GetCurrentPoint(_contextCard).Position;
                        bool inside = pt.X >= 0 && pt.Y >= 0 && pt.X <= _contextCard.ActualWidth && pt.Y <= _contextCard.ActualHeight;
                        if (!inside)
                        {
                            _contextOverlay.Visibility = Visibility.Collapsed;
                            ev.Handled = true;
                        }
                    }
                    else
                    {
                        _contextOverlay.Visibility = Visibility.Collapsed;
                        ev.Handled = true;
                    }
                };
            }
        }

        BuildFixedNineSlots();

        if (LyricsViewport != null)
        {
            LyricsViewport.PointerWheelChanged += LyricsViewport_PointerWheelChanged;
            LyricsViewport.RightTapped += LyricsViewport_RightTapped;
        }
    }

    private void BuildFixedNineSlots()
    {
        if (LyricsUpperStack == null || LyricsActiveHost == null || LyricsLowerStack == null) return;
        LyricsUpperStack.Children.Clear();
        LyricsActiveHost.Children.Clear();
        LyricsLowerStack.Children.Clear();
        _slots.Clear();

        for (int offset = -4; offset <= 4; offset++)
        {
            var tb = new TextBlock
            {
                Text = "",
                FontSize = 19,
                FontFamily = new FontFamily(_fontFamilyName),
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Colors.White),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Left,
            };

            var pronTb = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                FontFamily = new FontFamily(_fontFamilyName),
                FontWeight = FontWeights.Normal,
                Foreground = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Left,
                Margin = new Thickness(0, 2, 0, 0),
                Visibility = Visibility.Collapsed,
            };

            var transTb = new TextBlock
            {
                Text = "",
                FontSize = 13.5,
                FontFamily = new FontFamily(_fontFamilyName),
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Left,
                Margin = new Thickness(0, 2, 0, 0),
                Visibility = Visibility.Collapsed,
            };

            var textStack = new StackPanel { Spacing = 0 };
            Image? glyphHdrImg = null;
            TextBlock? sweepTb = null;
            if (offset == 0)
            {
                var mainHost = new Grid();
                // Glow / Optical Rack-Focus sprite sits STRICTLY BEHIND the razor-sharp DirectWrite TextBlock (36px margin -> zero box!)
                glyphHdrImg = new Image
                {
                    Stretch = Stretch.None,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(-36, -36, -36, -36),
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed,
                };
                // Progressive left-to-right sweep overlay TextBlock (clipped cleanly by Composition InsetClip in "sweep" mode!)
                sweepTb = new TextBlock
                {
                    Text = "",
                    FontSize = 19,
                    FontFamily = new FontFamily(_fontFamilyName),
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Colors.White),
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Left,
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed,
                };
                ElementCompositionPreview.SetIsTranslationEnabled(glyphHdrImg, true);
                ElementCompositionPreview.SetIsTranslationEnabled(sweepTb, true);
                mainHost.Children.Add(glyphHdrImg);
                mainHost.Children.Add(tb);
                mainHost.Children.Add(sweepTb);
                textStack.Children.Add(mainHost);
            }
            else
            {
                textStack.Children.Add(tb);
            }
            textStack.Children.Add(pronTb);
            textStack.Children.Add(transTb);

            var rowGrid = new Grid();
            rowGrid.Children.Add(textStack);

            var blurOverlay = new Border
            {
                IsHitTestVisible = false,
                Background = new SolidColorBrush(Colors.Transparent),
                Visibility = Visibility.Collapsed,
            };
            rowGrid.Children.Add(blurOverlay);

            var btn = new Button
            {
                Content = rowGrid,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 3, 6, 3),
                MinHeight = 32,
                CornerRadius = new CornerRadius(10),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Opacity = 0,
                IsHitTestVisible = false,
            };
            // Ensure WinUI Button hover/pressed/focused visual states NEVER draw a faint pill box behind lyric text!
            btn.Resources["ButtonBackgroundPointerOver"] = new SolidColorBrush(Colors.Transparent);
            btn.Resources["ButtonBackgroundPressed"] = new SolidColorBrush(Colors.Transparent);
            btn.Resources["ButtonBorderBrushPointerOver"] = new SolidColorBrush(Colors.Transparent);
            btn.Resources["ButtonBorderBrushPressed"] = new SolidColorBrush(Colors.Transparent);

            // CRITICAL: Separate Composition Translation channels!
            // - `btn` handles Active-Line Presentation (`Scale`, `Opacity`, `Translation` micro-lift/sweep)
            // - `textStack` handles Staggered Scroll Choreography (`Translation.X`, `Translation.Y`) on main + pron + trans + glow together!
            ElementCompositionPreview.SetIsTranslationEnabled(btn, true);
            ElementCompositionPreview.SetIsTranslationEnabled(textStack, true);
            ElementCompositionPreview.SetIsTranslationEnabled(tb, true);

            var slot = new LyricSlot
            {
                Offset = offset,
                Button = btn,
                ContentStack = textStack,
                Block = tb,
                SweepBlock = sweepTb,
                PronBlock = pronTb,
                TransBlock = transTb,
                BlurOverlay = blurOverlay,
                GlyphHdrImage = glyphHdrImg,
            };
            // Do NOT attach CompositionBackdropBrush blur rectangles to any lyric slot —
            // rectangular BackdropBrush surfaces create faint visible boxes on dark/solid covers.
            // Depth hierarchy is achieved purely through clean typography weight, size, and opacity!

            btn.Click += (_, _) =>
            {
                if (slot.TargetMs > 0)
                {
                    _manualScrollPaused = false;
                    ManualScrollStateChanged?.Invoke(false);
                    SeekRequested?.Invoke(slot.TargetMs);
                }
            };
            btn.PointerEntered += (_, _) =>
            {
                if (slot.Offset != 0 && !string.IsNullOrEmpty(slot.Block.Text))
                {
                    var vis = ElementCompositionPreview.GetElementVisual(btn);
                    vis.Opacity = 0.92f;
                    slot.Block.FontWeight = FontWeights.Bold;
                }
            };
            btn.PointerExited += (_, _) =>
            {
                ApplySlotVisual(slot, animateTransition: false, stepDirection: 0);
            };

            _slots.Add(slot);
            if (offset < 0)
                LyricsUpperStack.Children.Add(btn);
            else if (offset == 0)
                LyricsActiveHost.Children.Add(btn);
            else
                LyricsLowerStack.Children.Add(btn);
        }
    }

    private void LyricsViewport_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (_lines.Count == 0) return;
        int delta = e.GetCurrentPoint(LyricsViewport).Properties.MouseWheelDelta;
        if (delta == 0) return;

        int step = delta > 0 ? -1 : 1;
        int baseIdx = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
        if (baseIdx < 0) baseIdx = 0;
        int nextCenter = Math.Clamp(baseIdx + step, 0, _lines.Count - 1);

        if (!_manualScrollPaused)
        {
            _manualScrollPaused = true;
            ManualScrollStateChanged?.Invoke(true);
        }

        if (nextCenter != _viewCenterIndex)
        {
            RenderFixedWindow(nextCenter, stepDirection: step);
        }
        e.Handled = true;
    }

    public void SnapBackToActive()
    {
        _manualScrollPaused = false;
        ManualScrollStateChanged?.Invoke(false);
        if (_activeIndex >= 0)
        {
            RenderFixedWindow(_activeIndex, stepDirection: 0);
        }
    }

    public string GetContextSnippet(int radius = 2)
    {
        if (_lines.Count == 0) return string.Empty;
        int center = _activeIndex >= 0 && _activeIndex < _lines.Count ? _activeIndex : 0;
        int start = Math.Max(0, center - radius);
        int end = Math.Min(_lines.Count - 1, center + radius);
        var slice = new List<string>();
        for (int i = start; i <= end; i++)
        {
            if (!string.IsNullOrWhiteSpace(_lines[i].Text)) slice.Add(_lines[i].Text);
        }
        return string.Join("\n", slice);
    }

    public string GetActiveLineText()
    {
        if (_activeIndex >= 0 && _activeIndex < _lines.Count)
            return _lines[_activeIndex].Text;
        return string.Empty;
    }

    public List<string> GetCleanLyricLines()
    {
        var list = new List<string>();
        foreach (var l in _lines)
        {
            string t = l.Text?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(t))
                list.Add(t);
        }
        return list;
    }

    public List<(string Text, bool IsActive)> GetFeaturedLyricEntries(int maxLines = 3)
    {
        var result = new List<(string Text, bool IsActive)>();
        if (_lines.Count == 0) return result;

        static bool IsCreditLine(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return true;
            string t = s.Trim();
            string[] prefixes = { "作词", "作曲", "编曲", "制作人", "混音", "母带", "录音", "监制", "出品", "OP:", "SP:", "Lyricist", "Composer", "Arranger", "Producer" };
            foreach (var p in prefixes)
            {
                if (t.StartsWith(p, StringComparison.OrdinalIgnoreCase) && (t.Contains(':') || t.Contains('：')))
                    return true;
            }
            return false;
        }

        // If actively synced on a real lyric line, build a 3-line window around _activeIndex
        if (_activeIndex >= 0 && _activeIndex < _lines.Count && !IsCreditLine(_lines[_activeIndex].Text))
        {
            int start = Math.Max(0, _activeIndex - 1);
            for (int i = start; i < _lines.Count && result.Count < maxLines; i++)
            {
                string txt = _lines[i].Text?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(txt) && !IsCreditLine(txt))
                {
                    result.Add((txt, i == _activeIndex));
                }
            }
            if (result.Count > 0) return result;
        }

        // Otherwise pick 3 representative featured lines from the heart of the song (~1/3 in)
        var clean = new List<string>();
        foreach (var l in _lines)
        {
            string txt = l.Text?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(txt) && !IsCreditLine(txt))
                clean.Add(txt);
        }
        if (clean.Count == 0) return result;

        int anchor = Math.Clamp(clean.Count / 3, 0, Math.Max(0, clean.Count - maxLines));
        for (int i = anchor; i < clean.Count && result.Count < maxLines; i++)
        {
            result.Add((clean[i], result.Count == 0));
        }
        return result;
    }

    private FontFamily BuildCompositeFontFamily()
        => new($"{_latinFontName}, {_fontFamilyName}");

    public void SetAmbientImmersionMode(bool immersive)
    {
        if (_ambientImmersionMode == immersive) return;
        _ambientImmersionMode = immersive;
        double spacing = immersive ? 16.0 : 12.0;
        if (LyricsUpperStack != null)
        {
            LyricsUpperStack.Spacing = spacing;
            LyricsUpperStack.Margin = new Thickness(0, 0, 0, spacing);
        }
        if (LyricsLowerStack != null)
        {
            LyricsLowerStack.Spacing = spacing;
            LyricsLowerStack.Margin = new Thickness(0, spacing, 0, 0);
        }
        if (_lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 1);
        }
    }

    public void ApplyStyleOptions(string fontFamily, string colorTheme, string scrollAnim, string activeAnim, string latinFontFamily = "")
    {
        bool animChanged = (!string.IsNullOrWhiteSpace(scrollAnim) && !string.Equals(_scrollAnimMode, scrollAnim, StringComparison.Ordinal))
                        || (!string.IsNullOrWhiteSpace(activeAnim) && !string.Equals(_activeAnimMode, activeAnim, StringComparison.Ordinal));

        if (!string.IsNullOrWhiteSpace(fontFamily)) _fontFamilyName = fontFamily;
        if (!string.IsNullOrWhiteSpace(latinFontFamily)) _latinFontName = latinFontFamily;
        if (!string.IsNullOrWhiteSpace(colorTheme)) _colorTheme = colorTheme == "white" ? "auto" : colorTheme;
        if (!string.IsNullOrWhiteSpace(scrollAnim)) _scrollAnimMode = scrollAnim;
        if (!string.IsNullOrWhiteSpace(activeAnim)) _activeAnimMode = activeAnim;

        var ff = BuildCompositeFontFamily();
        foreach (var slot in _slots)
        {
            slot.Block.FontFamily = ff;
            if (slot.SweepBlock != null) slot.SweepBlock.FontFamily = ff;
            slot.PronBlock.FontFamily = ff;
            slot.TransBlock.FontFamily = ff;
        }
        if (EmptyLyricsText != null)
        {
            EmptyLyricsText.FontFamily = ff;
        }
        if (_lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            // Play an immediate live demonstration scroll + active transition whenever user switches animation mode in Settings!
            RenderFixedWindow(Math.Max(0, center), stepDirection: animChanged ? 1 : 0);
        }
    }

    public void UpdateAdaptiveTextPalette(bool isLightCover, Color primary, Color secondary)
    {
        _isLightCover = isLightCover;
        _adaptivePrimaryColor = primary;
        _adaptiveSecondaryColor = secondary;
        if (EmptyLyricsText != null)
        {
            EmptyLyricsText.Foreground = new SolidColorBrush(ResolveInactiveColor());
        }
        if (_lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
        }
    }

    public void UpdateDynamicColorPair(Color darkColor, Color lightColor)
    {
        _adaptiveDarkColor = darkColor;
        _adaptiveLightColor = lightColor;
        if (_colorTheme == "dynamic" && _lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
        }
    }

    public void UpdateDynamicAccentColor(Color accent)
    {
        _dynamicAccentColor = Color.FromArgb(
            255,
            (byte)Math.Min(255, accent.R + 70),
            (byte)Math.Min(255, accent.G + 70),
            (byte)Math.Min(255, accent.B + 70));
        if (_colorTheme == "dynamic" && _lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
        }
    }

    private Color ResolveActiveColor() => _colorTheme switch
    {
        "dynamic" => _isLightCover ? _adaptiveDarkColor : _adaptiveLightColor,
        "ink_black" => Color.FromArgb(255, 16, 18, 24),
        "deep_navy" => Color.FromArgb(255, 30, 58, 138),
        "wine_red" => Color.FromArgb(255, 136, 19, 55),
        "forest_green" => Color.FromArgb(255, 20, 83, 45),
        "royal_purple" => Color.FromArgb(255, 76, 29, 149),
        "espresso" => Color.FromArgb(255, 69, 26, 3),
        _ => _isLightCover ? Color.FromArgb(255, 16, 18, 24) : Colors.White,
    };

    private Color ResolveInactiveColor() => _colorTheme switch
    {
        "dynamic" => _isLightCover
            ? Color.FromArgb(215, _adaptiveDarkColor.R, _adaptiveDarkColor.G, _adaptiveDarkColor.B)
            : Color.FromArgb(220, _adaptiveLightColor.R, _adaptiveLightColor.G, _adaptiveLightColor.B),
        "ink_black" => Color.FromArgb(215, 24, 28, 36),
        "deep_navy" => Color.FromArgb(215, 30, 58, 138),
        "wine_red" => Color.FromArgb(215, 136, 19, 55),
        "forest_green" => Color.FromArgb(215, 20, 83, 45),
        "royal_purple" => Color.FromArgb(215, 76, 29, 149),
        "espresso" => Color.FromArgb(215, 69, 26, 3),
        _ => _isLightCover ? Color.FromArgb(215, 24, 28, 36) : Color.FromArgb(235, 255, 255, 255),
    };

    public void SetResponsiveScale(double scale)
    {
        double clamped = Math.Clamp(scale, 0.75, 1.20);
        if (Math.Abs(clamped - _responsiveScale) < 0.02) return;
        _responsiveScale = clamped;
        if (_lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
        }
    }

    public void ApplyLayoutOptions(double fontSizeScale, string textAlignmentMode)
    {
        _userFontSizeScale = Math.Clamp(fontSizeScale, 0.75, 1.55);
        _textAlignmentMode = string.IsNullOrWhiteSpace(textAlignmentMode) ? "left" : textAlignmentMode.Trim().ToLowerInvariant();
        ApplyAlignmentToAllSlots();
        if (_lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
        }
    }

    private TextAlignment ResolveTextAlignment() => _textAlignmentMode switch
    {
        "center" => TextAlignment.Center,
        "right" => TextAlignment.Right,
        "justify" => TextAlignment.Justify,
        _ => TextAlignment.Left,
    };

    private HorizontalAlignment ResolveHorizontalContentAlignment() => _textAlignmentMode switch
    {
        "center" => HorizontalAlignment.Center,
        "right" => HorizontalAlignment.Right,
        _ => HorizontalAlignment.Left,
    };

    private void ApplyAlignmentToAllSlots()
    {
        var ta = ResolveTextAlignment();
        var ha = ResolveHorizontalContentAlignment();
        foreach (var slot in _slots)
        {
            slot.Block.TextAlignment = ta;
            if (slot.SweepBlock != null) slot.SweepBlock.TextAlignment = ta;
            slot.PronBlock.TextAlignment = ta;
            slot.TransBlock.TextAlignment = ta;
            slot.Button.HorizontalContentAlignment = _textAlignmentMode == "justify" ? HorizontalAlignment.Stretch : ha;
            if (slot.GlyphHdrImage != null)
            {
                slot.GlyphHdrImage.HorizontalAlignment = ha;
            }
        }
    }

    public void ApplyDisplayOptions(
        bool showTranslation,
        bool showPronunciation,
        bool pronEnglish,
        bool pronMandarin,
        bool pronCantonese,
        bool autoMachineTranslate)
    {
        _showTranslation = showTranslation;
        _showPronunciation = showPronunciation;
        _pronEnglish = pronEnglish;
        _pronMandarin = pronMandarin;
        _pronCantonese = pronCantonese;
        _autoMachineTranslate = autoMachineTranslate;

        if (_lines.Count > 0)
        {
            int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
        }
    }

    private bool ShouldShowPronunciation(LyricLine line)
    {
        if (string.IsNullOrWhiteSpace(line.Pronunciation))
            return false;

        return line.PronLang switch
        {
            // English IPA, Mandarin Pinyin, and Cantonese Jyutping work independently of the foreign-language romaji switch!
            "en" => _pronEnglish,
            "zh" => _pronMandarin,
            "yue" => _pronCantonese,
            "other" => false,
            _ => _showPronunciation,
        };
    }

    private void SaveDisplayOptionsToConfig()
    {
        try
        {
            string raw = NativeCore.ConsumeUtf8(NativeCore.spinora_l0_load_config_json());
            var node = JsonNode.Parse(string.IsNullOrWhiteSpace(raw) ? "{}" : raw) as JsonObject ?? new JsonObject();
            node["lyric_show_translation"] = _showTranslation;
            node["lyric_show_pronunciation"] = _showPronunciation;
            node["lyric_pron_english"] = _pronEnglish;
            node["lyric_pron_mandarin"] = _pronMandarin;
            node["lyric_pron_cantonese"] = _pronCantonese;
            node["lyric_auto_machine_translate"] = _autoMachineTranslate;
            NativeCore.spinora_l0_save_config_json(node.ToJsonString());
        }
        catch { }
    }

    private void LyricsViewport_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (LyricsViewport == null || _contextOverlay == null || _contextCard == null || _contextItemsPanel == null)
            return;

        _contextItemsPanel.Children.Clear();
        Color ink = _isLightCover ? Color.FromArgb(245, 18, 22, 30) : Colors.White;
        Color subInk = _isLightCover ? Color.FromArgb(190, 24, 28, 36) : Color.FromArgb(200, 255, 255, 255);

        ToggleSwitch MakeToggle(string header, bool initial, Action<bool> onChanged)
        {
            var ts = new ToggleSwitch
            {
                Header = new TextBlock
                {
                    Text = header,
                    FontSize = 12.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(ink),
                },
                IsOn = initial,
                OnContent = "开",
                OffContent = "关",
                Foreground = new SolidColorBrush(subInk),
                Margin = new Thickness(0, 0, 0, 2),
            };
            ts.Toggled += (_, _) => onChanged(ts.IsOn);
            return ts;
        }

        void RefreshCurrentView()
        {
            SaveDisplayOptionsToConfig();
            bool anyPronRequested = _showPronunciation || _pronEnglish || _pronMandarin || _pronCantonese;
            bool missingPronData = anyPronRequested && _lines.Count > 0 && _lines.All(l => string.IsNullOrWhiteSpace(l.Pronunciation));
            if (missingPronData && !string.IsNullOrWhiteSpace(_lastTitle))
            {
                _currentTrackKey = string.Empty;
                LoadForTrack(_lastTitle, _lastArtist, _lastConvertToSimplified, _lastAlbum, _lastDurationMs);
                return;
            }
            if (_lines.Count > 0)
            {
                int center = _manualScrollPaused ? _viewCenterIndex : _activeIndex;
                RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
            }
        }

        _contextItemsPanel.Children.Add(MakeToggle("显示翻译", _showTranslation, v => { _showTranslation = v; RefreshCurrentView(); }));
        _contextItemsPanel.Children.Add(MakeToggle("显示外语罗马音 / 发音", _showPronunciation, v => { _showPronunciation = v; RefreshCurrentView(); }));
        _contextItemsPanel.Children.Add(MakeToggle("英语音标", _pronEnglish, v => { _pronEnglish = v; RefreshCurrentView(); }));
        _contextItemsPanel.Children.Add(MakeToggle("中文拼音", _pronMandarin, v => { _pronMandarin = v; RefreshCurrentView(); }));
        _contextItemsPanel.Children.Add(MakeToggle("粤语拼音", _pronCantonese, v => { _pronCantonese = v; RefreshCurrentView(); }));
        _contextItemsPanel.Children.Add(MakeToggle("无译文时自动机翻补全", _autoMachineTranslate, v =>
        {
            _autoMachineTranslate = v;
            SaveDisplayOptionsToConfig();
            if (!string.IsNullOrWhiteSpace(_lastTitle))
            {
                _currentTrackKey = string.Empty;
                LoadForTrack(_lastTitle, _lastArtist, _lastConvertToSimplified, _lastAlbum, _lastDurationMs);
            }
        }));
        _contextItemsPanel.Children.Add(new TextBlock
        {
            Text = "机翻存在误差，可能出现翻译错误",
            FontSize = 11.5,
            Foreground = new SolidColorBrush(subInk),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 2, 0, 0),
        });

        _contextOverlay.Visibility = Visibility.Visible;
        _contextCard.UpdateLayout();

        var pos = e.GetPosition(LyricsViewport);
        double hostW = Math.Max(320, LyricsViewport.ActualWidth);
        double hostH = Math.Max(320, LyricsViewport.ActualHeight);
        double cardW = Math.Max(280, _contextCard.DesiredSize.Width > 20 ? _contextCard.DesiredSize.Width : 284);
        double cardH = Math.Max(320, _contextCard.DesiredSize.Height > 20 ? _contextCard.DesiredSize.Height : 380);
        double left = Math.Clamp(pos.X, 8, Math.Max(8, hostW - cardW - 12));
        double top = Math.Clamp(pos.Y, 8, Math.Max(8, hostH - cardH - 12));
        _contextCard.Margin = new Thickness(left, top, 0, 0);
        _contextCard.NotifyContentChanged();
        AtriumMotion.AnimatePopOpen(_contextCard, 0.2f, 0.0f);
        e.Handled = true;
    }

    public async void LoadForTrack(
        string title,
        string artist,
        bool convertToSimplified = true,
        string album = "",
        long durationMs = 0)
    {
        _lastTitle = title;
        _lastArtist = artist;
        _lastAlbum = album;
        _lastDurationMs = durationMs;
        _lastConvertToSimplified = convertToSimplified;

        string key = $"{title.Trim()}|{artist.Trim()}|{album.Trim()}|{durationMs / 2000}|{_autoMachineTranslate}";
        if (string.IsNullOrWhiteSpace(title) || key == _currentTrackKey) return;
        _currentTrackKey = key;

        _lines.Clear();
        _isMachineTranslated = false;
        _activeIndex = -1;
        _viewCenterIndex = -1;
        _lastPositionMs = 0;
        _manualScrollPaused = false;
        ManualScrollStateChanged?.Invoke(false);
        foreach (var slot in _slots)
        {
            slot.Block.Text = string.Empty;
            if (slot.SweepBlock != null)
            {
                slot.SweepBlock.Text = string.Empty;
                slot.SweepBlock.Visibility = Visibility.Collapsed;
            }
            slot.PronBlock.Text = string.Empty;
            slot.PronBlock.Visibility = Visibility.Collapsed;
            slot.TransBlock.Text = string.Empty;
            slot.TransBlock.Visibility = Visibility.Collapsed;
            slot.Button.Opacity = 0;
            slot.Button.IsHitTestVisible = false;
        }
        EmptyLyricsText.Text = "正在匹配歌词...";
        EmptyLyricsText.Visibility = Visibility.Visible;

        string json = await Task.Run(() =>
            NativeCore.ConsumeUtf8(NativeCore.spinora_l1_fetch_lyrics_v2_json(title, artist, album, durationMs, _autoMachineTranslate)));

        if (key != _currentTrackKey) return;

        try
        {
            using var doc = JsonDocument.Parse(json);
            _isMachineTranslated = doc.RootElement.TryGetProperty("is_machine_translated", out var mt) && mt.ValueKind == JsonValueKind.True;
            if (doc.RootElement.TryGetProperty("lines", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in arr.EnumerateArray())
                {
                    long timeMs = el.TryGetProperty("time_ms", out var tSnake) ? tSnake.GetInt64()
                                : (el.TryGetProperty("timeMs", out var tCamel) ? tCamel.GetInt64() : 0);
                    string text = el.TryGetProperty("text", out var tx) ? tx.GetString() ?? "" : "";
                    string translation = el.TryGetProperty("translation", out var tr) ? tr.GetString() ?? "" : "";
                    string pronunciation = el.TryGetProperty("pronunciation", out var pr) ? pr.GetString() ?? "" : "";
                    string pronLang = el.TryGetProperty("pron_lang", out var pl) ? pl.GetString() ?? "" : "";
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        _lines.Add(new LyricLine
                        {
                            TimeMs = timeMs,
                            Text = text,
                            Translation = translation,
                            Pronunciation = pronunciation,
                            PronLang = pronLang,
                        });
                    }
                }
            }
        }
        catch
        {
            EmptyLyricsText.Text = "歌词解析失败";
            return;
        }

        if (_lines.Count == 0)
        {
            EmptyLyricsText.Text = "纯音乐 / 暂无歌词";
            return;
        }

        EmptyLyricsText.Visibility = Visibility.Collapsed;
        _activeIndex = -1;
        if (_lastPositionMs > 0)
        {
            UpdatePosition(_lastPositionMs);
        }
        else
        {
            _activeIndex = 0;
            RenderFixedWindow(0, stepDirection: 0);
        }
    }

    public void UpdatePosition(long positionMs)
    {
        _lastPositionMs = positionMs;
        if (_lines.Count == 0) return;

        int nextIdx = -1;
        for (int i = 0; i < _lines.Count; i++)
        {
            if (_lines[i].TimeMs <= positionMs + 80)
            {
                nextIdx = i;
            }
            else
            {
                break;
            }
        }
        if (nextIdx < 0) nextIdx = 0;
        if (nextIdx == _activeIndex)
        {
            // Only animate subtle behind-glyph halo when user explicitly selects "glow" active animation
            if (_activeAnimMode == "glow" && !_manualScrollPaused && _activeIndex >= 0 && _activeIndex < _lines.Count)
            {
                long nowTick = System.Diagnostics.Stopwatch.GetTimestamp();
                if ((nowTick - _lastGlyphGlowTick) * 1000.0 / System.Diagnostics.Stopwatch.Frequency >= 64.0)
                {
                    _lastGlyphGlowTick = nowTick;
                    var centerSlot = _slots.FirstOrDefault(s => s.Offset == 0);
                    if (centerSlot != null && !string.IsNullOrWhiteSpace(centerSlot.Block.Text))
                    {
                        RenderPerGlyphHdrGlow(centerSlot, ResolveActiveColor());
                    }
                }
            }
            return;
        }

        int dir = _activeIndex >= 0 ? Math.Sign(nextIdx - _activeIndex) : 1;
        _activeIndex = nextIdx;
        if (!_manualScrollPaused)
        {
            RenderFixedWindow(nextIdx, stepDirection: dir);
        }
    }

    private void RenderFixedWindow(int centerIdx, int stepDirection)
    {
        _viewCenterIndex = centerIdx;
        for (int s = 0; s < _slots.Count; s++)
        {
            var slot = _slots[s];
            int lineIdx = centerIdx + slot.Offset;
            if (lineIdx >= 0 && lineIdx < _lines.Count)
            {
                var line = _lines[lineIdx];
                slot.Block.Text = line.Text;
                if (slot.SweepBlock != null) slot.SweepBlock.Text = line.Text;
                if (ShouldShowPronunciation(line))
                {
                    slot.PronBlock.Text = line.Pronunciation;
                    slot.PronBlock.Visibility = Visibility.Visible;
                }
                else
                {
                    slot.PronBlock.Text = string.Empty;
                    slot.PronBlock.Visibility = Visibility.Collapsed;
                }
                if (_showTranslation && !string.IsNullOrWhiteSpace(line.Translation))
                {
                    slot.TransBlock.Text = _isMachineTranslated && slot.Offset == 0
                        ? $"{line.Translation}  (机翻)"
                        : line.Translation;
                    slot.TransBlock.Visibility = Visibility.Visible;
                }
                else
                {
                    slot.TransBlock.Text = string.Empty;
                    slot.TransBlock.Visibility = Visibility.Collapsed;
                }
                slot.TargetMs = line.TimeMs;
                slot.Button.IsHitTestVisible = true;
            }
            else
            {
                slot.Block.Text = string.Empty;
                if (slot.SweepBlock != null) slot.SweepBlock.Text = string.Empty;
                slot.PronBlock.Text = string.Empty;
                slot.PronBlock.Visibility = Visibility.Collapsed;
                slot.TransBlock.Text = string.Empty;
                slot.TransBlock.Visibility = Visibility.Collapsed;
                slot.TargetMs = 0;
                slot.Button.IsHitTestVisible = false;
            }
            ApplySlotVisual(slot, animateTransition: true, stepDirection: stepDirection);
        }
    }

    /// <summary>
    /// Bakes an exact closed-form second-order `AtriumSpring` trajectory with an explicit pre-delay hold `[0 .. delayMs]`
    /// directly into a DWM 120/144/240Hz `ScalarKeyFrameAnimation`.
    /// Eliminates WinUI `SpringScalarAnimation.DelayTime`'s infamous 0-position flash & mid-delay backward jump!
    /// </summary>
    private static ScalarKeyFrameAnimation BakeDelayedSpringScalar(
        Compositor comp,
        float startVal,
        float finalVal,
        AtriumSpring spring,
        double delayMs,
        double springDurationMs)
    {
        double safeDelay = Math.Max(0.0, delayMs);
        double totalMs = safeDelay + Math.Max(120.0, springDurationMs);
        var kf = comp.CreateScalarKeyFrameAnimation();
        kf.Duration = TimeSpan.FromMilliseconds(totalMs);

        var linear = comp.CreateLinearEasingFunction();
        kf.InsertKeyFrame(0.0f, startVal, linear);

        float delayFrac = (float)(safeDelay / totalMs);
        if (delayFrac > 0.002f)
        {
            kf.InsertKeyFrame(delayFrac, startVal, linear);
        }

        const int segments = 14;
        float springSec = (float)(springDurationMs / 1000.0);
        float stepSec = springSec / segments;
        float x = startVal;
        float v = 0f;

        for (int i = 1; i <= segments; i++)
        {
            float x0 = x;
            float v0 = v;
            spring.Step(ref x, ref v, finalVal, stepSec);

            float dx = x - x0;
            CompositionEasingFunction easing;
            if (MathF.Abs(dx) > 1e-4f)
            {
                float y1 = Math.Clamp((v0 * stepSec / 3f) / dx, -0.6f, 1.6f);
                float y2 = Math.Clamp(1f - (v * stepSec / 3f) / dx, -0.6f, 1.6f);
                easing = comp.CreateCubicBezierEasingFunction(new Vector2(1f / 3f, y1), new Vector2(2f / 3f, y2));
            }
            else
            {
                easing = linear;
            }

            float normT = delayFrac + (1.0f - delayFrac) * ((float)i / segments);
            kf.InsertKeyFrame(Math.Clamp(normT, 0.001f, 0.999f), x, easing);
        }
        kf.InsertKeyFrame(1.0f, finalVal, linear);
        return kf;
    }

    private float EstimatePhysicalRowTravelDip(LyricSlot slot)
    {
        double measured = slot.Button.ActualHeight;
        if (measured < 28.0)
        {
            bool hasExtra = slot.TransBlock.Visibility == Visibility.Visible || slot.PronBlock.Visibility == Visibility.Visible;
            measured = (hasExtra ? 56.0 : 38.0) * _responsiveScale * _userFontSizeScale;
        }
        double spacing = _ambientImmersionMode ? 16.0 : 12.0;
        float travel = (float)Math.Clamp(measured + spacing, 44.0, 102.0);
        if (_ambientImmersionMode) travel *= 1.18f;
        return travel;
    }

    private void AnimateSlotTextSlide(LyricSlot slot, int stepDirection)
    {
        var contentVisual = ElementCompositionPreview.GetElementVisual(slot.ContentStack);
        if (stepDirection == 0 || string.IsNullOrEmpty(slot.Block.Text))
        {
            contentVisual.StopAnimation("Translation.Y");
            contentVisual.StopAnimation("Translation.X");
            contentVisual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        try
        {
            var comp = contentVisual.Compositor;
            int dist = Math.Abs(slot.Offset);
            // Directional wave index along scroll flow: top leads on upward scroll (`0..8`), bottom leads on reverse scroll (`8..0`)
            int flowOrder = stepDirection > 0 ? (slot.Offset + 4) : (4 - slot.Offset);
            float baseTravel = EstimatePhysicalRowTravelDip(slot);
            float dirSign = stepDirection > 0 ? 1f : -1f;

            if (_scrollAnimMode == "snappy")
            {
                // 极速直达: Zero-lag 145ms crisp studio monitor snap (zero bounce, zero stagger)
                float startY = dirSign * baseTravel * 0.72f;
                contentVisual.Properties.InsertVector3("Translation", new Vector3(0f, startY, 0f));
                var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.10f, 1.0f), new Vector2(0.20f, 1.0f));
                var kf = comp.CreateScalarKeyFrameAnimation();
                kf.Duration = TimeSpan.FromMilliseconds(145);
                kf.InsertKeyFrame(0.0f, startY);
                kf.InsertKeyFrame(1.0f, 0.0f, ease);
                contentVisual.StartAnimation("Translation.Y", kf);
            }
            else if (_scrollAnimMode == "spring")
            {
                // 苹果弹簧 (Apple Music / AMLL Signature Staggered Wave Spring):
                // Authentic directional wave propagation (34ms per row) + progressive amplitude & physical elastic rebound!
                float waveAmp = baseTravel * (0.98f + flowOrder * 0.045f);
                float startY = dirSign * waveAmp;
                double delayMs = flowOrder * 34.0;
                contentVisual.Properties.InsertVector3("Translation", new Vector3(0f, startY, 0f));

                var appleSpring = new AtriumSpring(Response: 0.44f, Damping: 0.68f);
                var kfY = BakeDelayedSpringScalar(comp, startY, 0f, appleSpring, delayMs, 560.0);
                contentVisual.StartAnimation("Translation.Y", kfY);
            }
            else if (_scrollAnimMode == "wave")
            {
                // 涟漪波浪: Pronounced S-curve fluid ripple with 42ms stagger + unmistakable ±18 DIP horizontal sinusoidal wave!
                float startY = dirSign * baseTravel * 1.18f;
                double delayMs = flowOrder * 42.0;
                float swayDir = (slot.Offset % 2 == 0 ? 1f : -1f);
                float startX = swayDir * (dist == 0 ? 11f : 18f);
                contentVisual.Properties.InsertVector3("Translation", new Vector3(startX, startY, 0f));

                var rippleSpring = new AtriumSpring(Response: 0.50f, Damping: 0.64f);
                var kfY = BakeDelayedSpringScalar(comp, startY, 0f, rippleSpring, delayMs, 640.0);
                contentVisual.StartAnimation("Translation.Y", kfY);

                double totalXMs = delayMs + 620.0;
                float dFrac = (float)(delayMs / totalXMs);
                var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.22f, 1.0f), new Vector2(0.36f, 1.0f));
                var linear = comp.CreateLinearEasingFunction();
                var kfX = comp.CreateScalarKeyFrameAnimation();
                kfX.Duration = TimeSpan.FromMilliseconds(totalXMs);
                kfX.InsertKeyFrame(0.0f, startX, linear);
                if (dFrac > 0.002f) kfX.InsertKeyFrame(dFrac, startX, linear);
                kfX.InsertKeyFrame(dFrac + (1f - dFrac) * 0.48f, -startX * 0.52f, ease);
                kfX.InsertKeyFrame(dFrac + (1f - dFrac) * 0.78f, startX * 0.16f, ease);
                kfX.InsertKeyFrame(1.0f, 0.0f, ease);
                contentVisual.StartAnimation("Translation.X", kfX);
            }
            else if (_scrollAnimMode == "cascade")
            {
                // 瀑布落差: Dramatic sequential domino relay (54ms per row!) with deep 1.38x travel & lively elastic landing
                float startY = dirSign * baseTravel * 1.38f;
                double delayMs = flowOrder * 54.0;
                contentVisual.Properties.InsertVector3("Translation", new Vector3(0f, startY, 0f));

                var cascadeSpring = new AtriumSpring(Response: 0.48f, Damping: 0.61f);
                var kfY = BakeDelayedSpringScalar(comp, startY, 0f, cascadeSpring, delayMs, 650.0);
                contentVisual.StartAnimation("Translation.Y", kfY);
            }
            else if (_scrollAnimMode == "float")
            {
                // 云端漂浮: Weightless zero-gravity radial drift (center-outward 30ms bloom, slow 820ms airy settle)
                float startY = dirSign * baseTravel * 1.28f;
                double delayMs = dist * 30.0;
                contentVisual.Properties.InsertVector3("Translation", new Vector3(0f, startY, 0f));

                var floatSpring = new AtriumSpring(Response: 0.74f, Damping: 0.86f);
                var kfY = BakeDelayedSpringScalar(comp, startY, 0f, floatSpring, delayMs, 820.0);
                contentVisual.StartAnimation("Translation.Y", kfY);
            }
            else // "silk" (丝绸缓动: Unified zero-overshoot luxury quintic glide — zero bounce, calm unison motion)
            {
                float startY = dirSign * baseTravel * 1.04f;
                contentVisual.Properties.InsertVector3("Translation", new Vector3(0f, startY, 0f));
                var silkEase = comp.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1.0f), new Vector2(0.22f, 1.0f));
                var kf = comp.CreateScalarKeyFrameAnimation();
                kf.Duration = TimeSpan.FromMilliseconds(560);
                kf.InsertKeyFrame(0.0f, startY);
                kf.InsertKeyFrame(1.0f, 0.0f, silkEase);
                contentVisual.StartAnimation("Translation.Y", kf);
            }
        }
        catch { }
    }

    private static void AttachBlurVisual(LyricSlot slot, Border overlay)
    {
        overlay.Loaded += (_, _) =>
        {
            if (slot.BlurProps != null) return;
            try
            {
                var hostVisual = ElementCompositionPreview.GetElementVisual(overlay);
                var compositor = hostVisual.Compositor;
                var blurEffect = new GaussianBlurEffect
                {
                    Name = "Blur",
                    BlurAmount = 0.0f,
                    BorderMode = EffectBorderMode.Soft,
                    Source = new CompositionEffectSourceParameter("backdrop"),
                };
                var factory = compositor.CreateEffectFactory(blurEffect, new[] { "Blur.BlurAmount" });
                var brush = factory.CreateBrush();
                brush.SetSourceParameter("backdrop", compositor.CreateBackdropBrush());

                var sprite = compositor.CreateSpriteVisual();
                sprite.Brush = brush;
                sprite.RelativeSizeAdjustment = Vector2.One;
                ElementCompositionPreview.SetElementChildVisual(overlay, sprite);
                slot.BlurProps = brush.Properties;
            }
            catch { }
        };
    }

    private void ApplySlotVisual(LyricSlot slot, bool animateTransition, int stepDirection = 0)
    {
        int dist = Math.Abs(slot.Offset);
        bool hasText = !string.IsNullOrEmpty(slot.Block.Text);
        bool cinemaFocusMode = _activeAnimMode == "focus";

        float targetScale;
        float targetOpacity;
        float targetBlur;
        double fontSize;
        Windows.UI.Text.FontWeight weight;

        if (dist == 0)
        {
            // Keep resting Scale at EXACT 1.0f so DirectWrite glyphs settle 100% pixel-snapped razor-sharp!
            targetScale = 1.0f;
            targetOpacity = hasText ? 1.0f : 0.0f;
            targetBlur = 0.0f;
            fontSize = _ambientImmersionMode ? 28.0 : 25.8;
            weight = FontWeights.ExtraBold;
        }
        else if (dist == 1)
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? (cinemaFocusMode ? 0.34f : 0.46f) : 0.0f;
            targetBlur = 0.0f;
            fontSize = _ambientImmersionMode ? 20.0 : 19.0;
            weight = FontWeights.SemiBold;
        }
        else if (dist == 2)
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? (cinemaFocusMode ? 0.19f : 0.28f) : 0.0f;
            targetBlur = 0.0f;
            fontSize = 17.6;
            weight = FontWeights.SemiBold;
        }
        else if (dist == 3)
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? (cinemaFocusMode ? 0.10f : 0.15f) : 0.0f;
            targetBlur = 0.0f;
            fontSize = 16.4;
            weight = FontWeights.Normal;
        }
        else
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? (cinemaFocusMode ? 0.05f : 0.07f) : 0.0f;
            targetBlur = 0.0f;
            fontSize = 15.4;
            weight = FontWeights.Normal;
        }

        double scaledMain = Math.Round(fontSize * _responsiveScale * _userFontSizeScale, 1);
        var mainColor = dist == 0 ? ResolveActiveColor() : ResolveInactiveColor();
        slot.Block.FontSize = scaledMain;
        slot.Block.FontWeight = weight;
        slot.Block.Foreground = new SolidColorBrush(mainColor);
        slot.Block.Opacity = 1.0;

        if (slot.SweepBlock != null)
        {
            slot.SweepBlock.FontSize = scaledMain;
            slot.SweepBlock.FontWeight = weight;
            slot.SweepBlock.Foreground = new SolidColorBrush(mainColor);
            if (_activeAnimMode != "sweep" || !animateTransition || !hasText)
            {
                slot.SweepBlock.Visibility = Visibility.Collapsed;
            }
        }

        slot.PronBlock.FontSize = Math.Round(scaledMain * 0.55, 1);
        slot.PronBlock.Foreground = new SolidColorBrush(Color.FromArgb(dist == 0 ? (byte)222 : (byte)165, mainColor.R, mainColor.G, mainColor.B));

        slot.TransBlock.FontSize = Math.Round(scaledMain * 0.67, 1);
        slot.TransBlock.Foreground = new SolidColorBrush(Color.FromArgb(dist == 0 ? (byte)238 : (byte)185, mainColor.R, mainColor.G, mainColor.B));

        if (slot.BlurProps != null)
        {
            slot.BlurProps.InsertScalar("Blur.BlurAmount", targetBlur);
        }

        var visual = ElementCompositionPreview.GetElementVisual(slot.Button);
        var blockVisual = ElementCompositionPreview.GetElementVisual(slot.Block);
        var compositor = visual.Compositor;
        float btnW = (float)(slot.Button.ActualWidth > 20 ? slot.Button.ActualWidth : (LyricsViewport?.ActualWidth ?? 420));
        float btnH = (float)(slot.Button.ActualHeight > 16 ? slot.Button.ActualHeight : 38.0);
        float centerX = _textAlignmentMode == "center" ? btnW * 0.5f
                      : (_textAlignmentMode == "right" ? btnW : 0f);
        visual.CenterPoint = new Vector3(centerX, btnH * 0.45f, 0f);
        blockVisual.CenterPoint = new Vector3(centerX, 18f, 0f);

        // Stop any continuous loop animations from prior active modes (e.g. "pulse" or "glow" breathing)
        visual.StopAnimation("Scale");
        visual.StopAnimation("Translation.X");
        visual.StopAnimation("Translation.Y");
        blockVisual.StopAnimation("Opacity");
        blockVisual.StopAnimation("Scale");
        blockVisual.Scale = Vector3.One;
        blockVisual.Opacity = 1.0f;

        // Configure behind-glyph Win2D optical sprite (`glow` halo, `focus` lens defocus, `pop` arrival flash, or Ambient halo)
        bool wantOpticalSprite = dist == 0 && hasText && slot.GlyphHdrImage != null
            && (_activeAnimMode == "glow" || _activeAnimMode == "focus" || _activeAnimMode == "pop" || _ambientImmersionMode);
        if (wantOpticalSprite && slot.GlyphHdrImage != null)
        {
            float blurRadius = _activeAnimMode == "focus" ? 10.5f : (_activeAnimMode == "glow" ? 8.5f : 6.2f);
            slot.GlyphHdrImage.Visibility = Visibility.Visible;
            RenderPerGlyphHdrGlow(slot, mainColor, blurRadius);
            var hdrVis = ElementCompositionPreview.GetElementVisual(slot.GlyphHdrImage);
            hdrVis.CenterPoint = new Vector3(centerX + 36f, 52f, 0f);
            hdrVis.StopAnimation("Opacity");
            hdrVis.StopAnimation("Scale");

            if (!animateTransition)
            {
                hdrVis.Scale = Vector3.One;
                hdrVis.Opacity = _activeAnimMode == "glow" ? 1.0f : (_ambientImmersionMode ? 0.45f : 0.0f);
            }
        }
        else if (slot.GlyphHdrImage != null)
        {
            slot.GlyphHdrImage.Visibility = Visibility.Collapsed;
        }

        if (!animateTransition)
        {
            visual.Scale = new Vector3(targetScale, targetScale, 1.0f);
            visual.Opacity = targetOpacity;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            AnimateSlotTextSlide(slot, 0);
            return;
        }

        // 1. Run staggered scroll wave on `slot.ContentStack` (carries main text + romaji + translation + halo together!)
        AnimateSlotTextSlide(slot, stepDirection);

        var smoothEase = compositor.CreateCubicBezierEasingFunction(new Vector2(0.18f, 1.0f), new Vector2(0.30f, 1.0f));
        var linear = compositor.CreateLinearEasingFunction();

        // 2. Outgoing previous-active line (`slot.Offset == -stepDirection`): smoothly recede in scale & brightness
        //    instead of snapping instantaneously from 26pt to 19pt!
        bool isOutgoingPrevActive = stepDirection != 0 && slot.Offset == -Math.Sign(stepDirection) && hasText;
        if (isOutgoingPrevActive)
        {
            var recedeScale = compositor.CreateVector3KeyFrameAnimation();
            recedeScale.Duration = TimeSpan.FromMilliseconds(380);
            recedeScale.InsertKeyFrame(0.0f, new Vector3(1.16f, 1.16f, 1.0f), linear);
            recedeScale.InsertKeyFrame(1.0f, Vector3.One, smoothEase);
            visual.StartAnimation("Scale", recedeScale);

            var recedeOp = compositor.CreateScalarKeyFrameAnimation();
            recedeOp.Duration = TimeSpan.FromMilliseconds(380);
            recedeOp.InsertKeyFrame(0.0f, 0.94f, linear);
            recedeOp.InsertKeyFrame(1.0f, targetOpacity, smoothEase);
            visual.StartAnimation("Opacity", recedeOp);
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        // 3. Center Active-Line Presentation Choreography (6 unmistakably distinct signature styles!)
        if (dist == 0 && hasText)
        {
            visual.Properties.InsertVector3("Translation", Vector3.Zero);

            if (_activeAnimMode == "pop")
            {
                // 弹性浮现: Bold Apple Music spring surge (0.83 -> ~1.06 overshoot -> razor-sharp 1.00) + upward lift + arrival flash!
                var popSpring = new AtriumSpring(Response: 0.42f, Damping: 0.56f);
                var scaleVec = compositor.CreateVector3KeyFrameAnimation();
                scaleVec.Duration = TimeSpan.FromMilliseconds(560);
                float x = 0.83f, v = 0f;
                scaleVec.InsertKeyFrame(0f, new Vector3(x, x, 1f), linear);
                for (int i = 1; i <= 14; i++)
                {
                    popSpring.Step(ref x, ref v, 1.0f, 0.56f / 14f);
                    scaleVec.InsertKeyFrame(i / 14f, new Vector3(x, x, 1f), smoothEase);
                }
                scaleVec.InsertKeyFrame(1f, Vector3.One, linear);
                visual.StartAnimation("Scale", scaleVec);

                var liftKf = BakeDelayedSpringScalar(compositor, 14.0f, 0.0f, new AtriumSpring(0.40f, 0.68f), 0.0, 520.0);
                visual.StartAnimation("Translation.Y", liftKf);

                var opKf = compositor.CreateScalarKeyFrameAnimation();
                opKf.Duration = TimeSpan.FromMilliseconds(320);
                opKf.InsertKeyFrame(0.0f, 0.32f, linear);
                opKf.InsertKeyFrame(1.0f, 1.0f, smoothEase);
                visual.StartAnimation("Opacity", opKf);

                if (slot.GlyphHdrImage != null)
                {
                    var hdrVis = ElementCompositionPreview.GetElementVisual(slot.GlyphHdrImage);
                    float endHalo = _ambientImmersionMode ? 0.45f : 0.0f;
                    var flash = compositor.CreateScalarKeyFrameAnimation();
                    flash.Duration = TimeSpan.FromMilliseconds(540);
                    flash.InsertKeyFrame(0.0f, 0.0f, linear);
                    flash.InsertKeyFrame(0.28f, 0.85f, smoothEase);
                    flash.InsertKeyFrame(1.0f, endHalo, smoothEase);
                    hdrVis.StartAnimation("Opacity", flash);
                }
            }
            else if (_activeAnimMode == "glow")
            {
                // 流光微晕: Luminous cover-accented HDR bloom surge + continuous organic breathing aura!
                var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
                scaleAnim.Duration = TimeSpan.FromMilliseconds(520);
                scaleAnim.InsertKeyFrame(0.0f, new Vector3(0.92f, 0.92f, 1.0f), linear);
                scaleAnim.InsertKeyFrame(0.55f, new Vector3(1.03f, 1.03f, 1.0f), smoothEase);
                scaleAnim.InsertKeyFrame(1.0f, Vector3.One, smoothEase);
                visual.StartAnimation("Scale", scaleAnim);

                var opKf = compositor.CreateScalarKeyFrameAnimation();
                opKf.Duration = TimeSpan.FromMilliseconds(460);
                opKf.InsertKeyFrame(0.0f, 0.35f, linear);
                opKf.InsertKeyFrame(1.0f, 1.0f, smoothEase);
                visual.StartAnimation("Opacity", opKf);

                if (slot.GlyphHdrImage != null)
                {
                    var hdrVis = ElementCompositionPreview.GetElementVisual(slot.GlyphHdrImage);
                    var breatheOp = compositor.CreateScalarKeyFrameAnimation();
                    breatheOp.Duration = TimeSpan.FromMilliseconds(1800);
                    breatheOp.IterationBehavior = AnimationIterationBehavior.Forever;
                    breatheOp.InsertKeyFrame(0.0f, 0.55f, smoothEase);
                    breatheOp.InsertKeyFrame(0.50f, 1.0f, smoothEase);
                    breatheOp.InsertKeyFrame(1.0f, 0.55f, smoothEase);
                    hdrVis.StartAnimation("Opacity", breatheOp);

                    var breatheScale = compositor.CreateVector3KeyFrameAnimation();
                    breatheScale.Duration = TimeSpan.FromMilliseconds(1800);
                    breatheScale.IterationBehavior = AnimationIterationBehavior.Forever;
                    breatheScale.InsertKeyFrame(0.0f, new Vector3(0.99f, 0.99f, 1f), smoothEase);
                    breatheScale.InsertKeyFrame(0.50f, new Vector3(1.045f, 1.045f, 1f), smoothEase);
                    breatheScale.InsertKeyFrame(1.0f, new Vector3(0.99f, 0.99f, 1f), smoothEase);
                    hdrVis.StartAnimation("Scale", breatheScale);
                }
            }
            else if (_activeAnimMode == "sweep")
            {
                // 流光扫入: Progressive left-to-right karaoke vocal light-fill + crisp horizontal glide!
                visual.Scale = Vector3.One;
                visual.Opacity = 1.0f;

                var sweepSlide = compositor.CreateScalarKeyFrameAnimation();
                sweepSlide.Duration = TimeSpan.FromMilliseconds(460);
                sweepSlide.InsertKeyFrame(0.0f, -26.0f, linear);
                sweepSlide.InsertKeyFrame(1.0f, 0.0f, smoothEase);
                visual.StartAnimation("Translation.X", sweepSlide);

                if (slot.SweepBlock != null)
                {
                    slot.SweepBlock.Visibility = Visibility.Visible;
                    var sweepVis = ElementCompositionPreview.GetElementVisual(slot.SweepBlock);
                    slot.SweepClip ??= compositor.CreateInsetClip();
                    sweepVis.Clip = slot.SweepClip;

                    // Dim base text to 0.28 while full-brightness SweepBlock progressively wipes from left to right!
                    var baseReveal = compositor.CreateScalarKeyFrameAnimation();
                    baseReveal.Duration = TimeSpan.FromMilliseconds(720);
                    baseReveal.InsertKeyFrame(0.0f, 0.26f, linear);
                    baseReveal.InsertKeyFrame(0.78f, 0.34f, linear);
                    baseReveal.InsertKeyFrame(1.0f, 1.0f, smoothEase);
                    blockVisual.StartAnimation("Opacity", baseReveal);

                    float clipSpan = Math.Max(220f, btnW);
                    slot.SweepClip.LeftInset = 0f;
                    slot.SweepClip.TopInset = -8f;
                    slot.SweepClip.BottomInset = -8f;

                    var wipeAnim = compositor.CreateScalarKeyFrameAnimation();
                    wipeAnim.Duration = TimeSpan.FromMilliseconds(680);
                    wipeAnim.InsertKeyFrame(0.0f, clipSpan, linear);
                    wipeAnim.InsertKeyFrame(1.0f, 0.0f, smoothEase);
                    slot.SweepClip.StartAnimation("RightInset", wipeAnim);
                }
            }
            else if (_activeAnimMode == "pulse")
            {
                // 节拍脉动: Energetic double-beat punch on arrival (`visual.Scale`) + continuous rhythmic musical heartbeat (`blockVisual.Scale`)!
                visual.Opacity = 1.0f;
                var arrivalPulse = compositor.CreateVector3KeyFrameAnimation();
                arrivalPulse.Duration = TimeSpan.FromMilliseconds(640);
                arrivalPulse.InsertKeyFrame(0.0f, new Vector3(0.85f, 0.85f, 1.0f), linear);
                arrivalPulse.InsertKeyFrame(0.28f, new Vector3(1.085f, 1.085f, 1.0f), smoothEase);
                arrivalPulse.InsertKeyFrame(0.52f, new Vector3(0.975f, 0.975f, 1.0f), smoothEase);
                arrivalPulse.InsertKeyFrame(0.76f, new Vector3(1.042f, 1.042f, 1.0f), smoothEase);
                arrivalPulse.InsertKeyFrame(1.0f, Vector3.One, smoothEase);
                visual.StartAnimation("Scale", arrivalPulse);

                var beatLoop = compositor.CreateVector3KeyFrameAnimation();
                beatLoop.Duration = TimeSpan.FromMilliseconds(960);
                beatLoop.DelayTime = TimeSpan.FromMilliseconds(640);
                beatLoop.IterationBehavior = AnimationIterationBehavior.Forever;
                beatLoop.InsertKeyFrame(0.0f, Vector3.One, linear);
                beatLoop.InsertKeyFrame(0.24f, new Vector3(1.028f, 1.028f, 1.0f), smoothEase);
                beatLoop.InsertKeyFrame(0.46f, new Vector3(0.994f, 0.994f, 1.0f), smoothEase);
                beatLoop.InsertKeyFrame(0.68f, new Vector3(1.016f, 1.016f, 1.0f), smoothEase);
                beatLoop.InsertKeyFrame(1.0f, Vector3.One, smoothEase);
                blockVisual.StartAnimation("Scale", beatLoop);
            }
            else if (_activeAnimMode == "focus")
            {
                // 电影景深: True Optical Lens Rack-Focus!
                // Defocused glyph blur sprite melts away (1.10 -> 1.00, Opacity 1 -> 0) as crisp DirectWrite glyphs snap into focus!
                visual.Opacity = 1.0f;
                var cinemaEase = compositor.CreateCubicBezierEasingFunction(new Vector2(0.12f, 0.98f), new Vector2(0.24f, 1.0f));

                var focusScale = compositor.CreateVector3KeyFrameAnimation();
                focusScale.Duration = TimeSpan.FromMilliseconds(480);
                focusScale.InsertKeyFrame(0.0f, new Vector3(0.86f, 0.86f, 1.0f), linear);
                focusScale.InsertKeyFrame(1.0f, Vector3.One, cinemaEase);
                visual.StartAnimation("Scale", focusScale);

                var sharpReveal = compositor.CreateScalarKeyFrameAnimation();
                sharpReveal.Duration = TimeSpan.FromMilliseconds(460);
                sharpReveal.InsertKeyFrame(0.0f, 0.06f, linear);
                sharpReveal.InsertKeyFrame(0.35f, 0.45f, cinemaEase);
                sharpReveal.InsertKeyFrame(1.0f, 1.0f, cinemaEase);
                blockVisual.StartAnimation("Opacity", sharpReveal);

                if (slot.GlyphHdrImage != null)
                {
                    var hdrVis = ElementCompositionPreview.GetElementVisual(slot.GlyphHdrImage);
                    float endHalo = _ambientImmersionMode ? 0.40f : 0.0f;
                    var defocusFade = compositor.CreateScalarKeyFrameAnimation();
                    defocusFade.Duration = TimeSpan.FromMilliseconds(500);
                    defocusFade.InsertKeyFrame(0.0f, 1.0f, linear);
                    defocusFade.InsertKeyFrame(0.45f, 0.72f, cinemaEase);
                    defocusFade.InsertKeyFrame(1.0f, endHalo, cinemaEase);
                    hdrVis.StartAnimation("Opacity", defocusFade);

                    var defocusScale = compositor.CreateVector3KeyFrameAnimation();
                    defocusScale.Duration = TimeSpan.FromMilliseconds(500);
                    defocusScale.InsertKeyFrame(0.0f, new Vector3(1.10f, 1.10f, 1f), linear);
                    defocusScale.InsertKeyFrame(1.0f, Vector3.One, cinemaEase);
                    hdrVis.StartAnimation("Scale", defocusScale);
                }
            }
            else // "calm" (静谧渐变: Serene zero-bounce slow dissolve + gentle 5 DIP breath)
            {
                visual.Scale = Vector3.One;
                var calmEase = compositor.CreateCubicBezierEasingFunction(new Vector2(0.25f, 0.1f), new Vector2(0.25f, 1.0f));
                var opKf = compositor.CreateScalarKeyFrameAnimation();
                opKf.Duration = TimeSpan.FromMilliseconds(660);
                opKf.InsertKeyFrame(0.0f, 0.16f, linear);
                opKf.InsertKeyFrame(1.0f, 1.0f, calmEase);
                visual.StartAnimation("Opacity", opKf);

                var gentleRise = compositor.CreateScalarKeyFrameAnimation();
                gentleRise.Duration = TimeSpan.FromMilliseconds(660);
                gentleRise.InsertKeyFrame(0.0f, 6.0f, linear);
                gentleRise.InsertKeyFrame(1.0f, 0.0f, calmEase);
                visual.StartAnimation("Translation.Y", gentleRise);
            }
            return;
        }

        // 4. All other inactive slots (`dist >= 1`)
        visual.Scale = Vector3.One;
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        var inactiveOp = compositor.CreateScalarKeyFrameAnimation();
        inactiveOp.Duration = TimeSpan.FromMilliseconds(340);
        inactiveOp.InsertKeyFrame(1.0f, targetOpacity, smoothEase);
        visual.StartAnimation("Opacity", inactiveOp);
    }

    /// <summary>
    /// Renders a subtle native-HiDPI behind-glyph optical halo ONLY in "glow" mode.
    /// Uses generous 36 DIP padding (> 3*sigma) so the blur NEVER clips into a rectangular box,
    /// while native DirectWrite TextBlock always renders razor-sharp foreground text on top.
    /// </summary>
    private void RenderPerGlyphHdrGlow(LyricSlot slot, Color mainColor, float blurSigma = 6.5f)
    {
        if (slot.GlyphHdrImage == null || ShareCardStudioEngine.IsExportingVideo) return;
        string text = slot.Block.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            slot.GlyphHdrImage.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            double availW = LyricsViewport != null && LyricsViewport.ActualWidth > 60
                ? Math.Max(180, LyricsViewport.ActualWidth - 24)
                : 460;
            const float padX = 36f;
            const float padY = 36f;
            float dpi = (float)(96.0 * Math.Max(1.0, XamlRoot?.RasterizationScale ?? 1.0));

            var device = CanvasDevice.GetSharedDevice();
            var hAlign = _textAlignmentMode switch
            {
                "center" => CanvasHorizontalAlignment.Center,
                "right" => CanvasHorizontalAlignment.Right,
                "justify" => CanvasHorizontalAlignment.Justified,
                _ => CanvasHorizontalAlignment.Left,
            };

            string resolvedFamily = _fontFamilyName;
            if (!string.IsNullOrWhiteSpace(_latinFontName) && !text.Any(c => c >= 0x2E80))
            {
                resolvedFamily = _latinFontName;
            }

            using var fmt = new CanvasTextFormat
            {
                FontFamily = resolvedFamily,
                FontSize = (float)Math.Max(12.0, slot.Block.FontSize),
                FontWeight = slot.Block.FontWeight,
                HorizontalAlignment = hAlign,
                VerticalAlignment = CanvasVerticalAlignment.Top,
                WordWrapping = CanvasWordWrapping.Wrap,
            };

            using var layout = new CanvasTextLayout(device, text, fmt, (float)availW, 420f);
            float dipW = Math.Clamp((float)Math.Ceiling(Math.Max(layout.LayoutBounds.Width, availW) + padX * 2f), 80f, 1600f);
            float dipH = Math.Clamp((float)Math.Ceiling(layout.LayoutBounds.Height + 6f + padY * 2f), 64f, 600f);

            using var glyphMaskRt = new CanvasRenderTarget(device, dipW, dipH, dpi);
            using (var gds = glyphMaskRt.CreateDrawingSession())
            {
                gds.Clear(Colors.Transparent);
                bool isFocusBlur = _activeAnimMode == "focus";
                Color glowTint;
                if (isFocusBlur)
                {
                    // Optical defocus sprite matches exact foreground glyph color so rack-focus crossfade is seamless!
                    glowTint = Color.FromArgb(235, mainColor.R, mainColor.G, mainColor.B);
                }
                else if (_isLightCover)
                {
                    glowTint = Color.FromArgb(95, mainColor.R, mainColor.G, mainColor.B);
                }
                else
                {
                    // Subtle blend of pearl-white + dynamic album accent for lush luminous aura
                    byte gr = (byte)Math.Clamp((int)(255 * 0.62 + _dynamicAccentColor.R * 0.38), 0, 255);
                    byte gg = (byte)Math.Clamp((int)(255 * 0.62 + _dynamicAccentColor.G * 0.38), 0, 255);
                    byte gb = (byte)Math.Clamp((int)(255 * 0.62 + _dynamicAccentColor.B * 0.38), 0, 255);
                    glowTint = Color.FromArgb(185, gr, gg, gb);
                }
                gds.DrawTextLayout(layout, padX, padY, glowTint);
            }

            if (slot.GlyphHdrSource == null
                || Math.Abs(slot.GlyphHdrSource.Size.Width - dipW) > 1.0
                || Math.Abs(slot.GlyphHdrSource.Size.Height - dipH) > 1.0
                || Math.Abs(slot.GlyphHdrSource.Dpi - dpi) > 0.5f)
            {
                slot.GlyphHdrSource = new CanvasImageSource(device, dipW, dipH, dpi);
                slot.GlyphHdrImage.Source = slot.GlyphHdrSource;
            }

            using var ds = slot.GlyphHdrSource.CreateDrawingSession(Colors.Transparent);
            using var softBloom = new GaussianBlurEffect
            {
                Source = glyphMaskRt,
                BlurAmount = _isLightCover && _activeAnimMode != "focus" ? Math.Min(4.2f, blurSigma) : blurSigma,
                BorderMode = EffectBorderMode.Soft,
                Optimization = EffectOptimization.Balanced,
            };
            ds.DrawImage(softBloom);
        }
        catch
        {
            if (slot.GlyphHdrImage != null) slot.GlyphHdrImage.Visibility = Visibility.Collapsed;
        }
    }
}
