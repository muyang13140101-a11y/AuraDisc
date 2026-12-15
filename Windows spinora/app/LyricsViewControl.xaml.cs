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
        public TextBlock Block { get; init; } = null!;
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
            if (offset == 0)
            {
                var mainHost = new Grid();
                // Glow sits STRICTLY BEHIND the razor-sharp native DirectWrite TextBlock (with generous 36px margin so blur NEVER clips into a box!)
                glyphHdrImg = new Image
                {
                    Stretch = Stretch.None,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(-36, -36, -36, -36),
                    IsHitTestVisible = false,
                    Visibility = Visibility.Collapsed,
                };
                mainHost.Children.Add(glyphHdrImg);
                mainHost.Children.Add(tb);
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
                MinHeight = 30,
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

            // CRITICAL: Enable Composition Translation on both Button & TextBlock so animations NEVER overwrite StackPanel's layout Visual.Offset!
            ElementCompositionPreview.SetIsTranslationEnabled(btn, true);
            ElementCompositionPreview.SetIsTranslationEnabled(tb, true);

            var slot = new LyricSlot
            {
                Offset = offset,
                Button = btn,
                Block = tb,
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

    public void ApplyStyleOptions(string fontFamily, string colorTheme, string scrollAnim, string activeAnim, string latinFontFamily = "")
    {
        if (!string.IsNullOrWhiteSpace(fontFamily)) _fontFamilyName = fontFamily;
        if (!string.IsNullOrWhiteSpace(latinFontFamily)) _latinFontName = latinFontFamily;
        if (!string.IsNullOrWhiteSpace(colorTheme)) _colorTheme = colorTheme == "white" ? "auto" : colorTheme;
        if (!string.IsNullOrWhiteSpace(scrollAnim)) _scrollAnimMode = scrollAnim;
        if (!string.IsNullOrWhiteSpace(activeAnim)) _activeAnimMode = activeAnim;

        var ff = BuildCompositeFontFamily();
        foreach (var slot in _slots)
        {
            slot.Block.FontFamily = ff;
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
            RenderFixedWindow(Math.Max(0, center), stepDirection: 0);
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

    private void AnimateSlotTextSlide(LyricSlot slot, int stepDirection)
    {
        if (stepDirection == 0 || string.IsNullOrEmpty(slot.Block.Text)) return;
        try
        {
            var textVisual = ElementCompositionPreview.GetElementVisual(slot.Block);
            var comp = textVisual.Compositor;
            int dist = Math.Abs(slot.Offset);
            int orderFromTop = slot.Offset + 4; // 0..8
            float startY = stepDirection > 0 ? 24f : -24f;

            if (_scrollAnimMode == "snappy")
            {
                // 极速直达: zero-delay crisp exponential settle (140ms)
                var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1.0f), new Vector2(0.30f, 1.0f));
                var kf = comp.CreateScalarKeyFrameAnimation();
                kf.Duration = TimeSpan.FromMilliseconds(140);
                kf.InsertKeyFrame(0.0f, startY * 0.65f);
                kf.InsertKeyFrame(1.0f, 0.0f, ease);
                textVisual.StartAnimation("Translation.Y", kf);
            }
            else if (_scrollAnimMode == "spring")
            {
                // 苹果弹簧 (AMLL / Apple Music Staggered Spring Physics)
                var spring = comp.CreateSpringScalarAnimation();
                spring.InitialValue = startY * (1.0f + dist * 0.08f);
                spring.FinalValue = 0f;
                spring.DampingRatio = 0.72f;
                spring.Period = TimeSpan.FromMilliseconds(118);
                spring.DelayTime = TimeSpan.FromMilliseconds(dist * 26);
                textVisual.StartAnimation("Translation.Y", spring);
            }
            else if (_scrollAnimMode == "wave")
            {
                // 涟漪波浪: AMLL ripple wave with staggered vertical crest + subtle horizontal sway
                var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.20f, 1.0f), new Vector2(0.32f, 1.0f));
                var kfY = comp.CreateScalarKeyFrameAnimation();
                kfY.Duration = TimeSpan.FromMilliseconds(460);
                kfY.DelayTime = TimeSpan.FromMilliseconds(dist * 38);
                kfY.InsertKeyFrame(0.0f, startY * 1.25f);
                kfY.InsertKeyFrame(0.62f, -startY * 0.14f, ease);
                kfY.InsertKeyFrame(1.0f, 0.0f, ease);
                textVisual.StartAnimation("Translation.Y", kfY);

                var kfX = comp.CreateScalarKeyFrameAnimation();
                kfX.Duration = TimeSpan.FromMilliseconds(460);
                kfX.DelayTime = TimeSpan.FromMilliseconds(dist * 38);
                float sway = (slot.Offset % 2 == 0 ? 1f : -1f) * (dist == 0 ? 4f : 7f);
                kfX.InsertKeyFrame(0.0f, sway);
                kfX.InsertKeyFrame(0.55f, -sway * 0.35f, ease);
                kfX.InsertKeyFrame(1.0f, 0.0f, ease);
                textVisual.StartAnimation("Translation.X", kfX);
            }
            else if (_scrollAnimMode == "cascade")
            {
                // 瀑布落差: top-to-bottom sequential relay cascade with elastic landing
                var spring = comp.CreateSpringScalarAnimation();
                spring.InitialValue = startY * 1.35f;
                spring.FinalValue = 0f;
                spring.DampingRatio = 0.78f;
                spring.Period = TimeSpan.FromMilliseconds(130);
                int cascadeIdx = stepDirection > 0 ? orderFromTop : (8 - orderFromTop);
                spring.DelayTime = TimeSpan.FromMilliseconds(cascadeIdx * 32);
                textVisual.StartAnimation("Translation.Y", spring);
            }
            else if (_scrollAnimMode == "float")
            {
                // 云端漂浮: weightless low-stiffness float with long serene settle
                var spring = comp.CreateSpringScalarAnimation();
                spring.InitialValue = startY * 1.45f;
                spring.FinalValue = 0f;
                spring.DampingRatio = 0.88f;
                spring.Period = TimeSpan.FromMilliseconds(185);
                spring.DelayTime = TimeSpan.FromMilliseconds(dist * 22);
                textVisual.StartAnimation("Translation.Y", spring);
            }
            else // "silk" (丝绸缓动: Apple Music critically-damped silk glide)
            {
                var ease = comp.CreateCubicBezierEasingFunction(new Vector2(0.16f, 1.0f), new Vector2(0.30f, 1.0f));
                var kf = comp.CreateScalarKeyFrameAnimation();
                kf.Duration = TimeSpan.FromMilliseconds(460);
                kf.DelayTime = TimeSpan.FromMilliseconds(dist * 16);
                kf.InsertKeyFrame(0.0f, startY * 1.1f);
                kf.InsertKeyFrame(1.0f, 0.0f, ease);
                textVisual.StartAnimation("Translation.Y", kf);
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

        float targetScale;
        float targetOpacity;
        float targetBlur;
        double fontSize;
        Windows.UI.Text.FontWeight weight;

        if (dist == 0)
        {
            // Keep resting Scale at EXACT 1.0f so DirectWrite glyphs remain 100% pixel-snapped razor-sharp (Apple Music clarity)!
            targetScale = 1.0f;
            targetOpacity = hasText ? 1.0f : 0.0f;
            targetBlur = 0.0f;
            fontSize = 24.5;
            weight = FontWeights.Bold;
        }
        else if (dist == 1)
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? 0.62f : 0.0f;
            targetBlur = 0.0f;
            fontSize = 19.5;
            weight = FontWeights.SemiBold;
        }
        else if (dist == 2)
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? 0.38f : 0.0f;
            targetBlur = 0.0f;
            fontSize = 18.0;
            weight = FontWeights.SemiBold;
        }
        else if (dist == 3)
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? 0.20f : 0.0f;
            targetBlur = 0.0f;
            fontSize = 16.8;
            weight = FontWeights.Normal;
        }
        else
        {
            targetScale = 1.0f;
            targetOpacity = hasText ? 0.09f : 0.0f;
            targetBlur = 0.0f;
            fontSize = 15.8;
            weight = FontWeights.Normal;
        }

        double scaledMain = Math.Round(fontSize * _responsiveScale * _userFontSizeScale, 1);
        var mainColor = dist == 0 ? ResolveActiveColor() : ResolveInactiveColor();
        slot.Block.FontSize = scaledMain;
        slot.Block.FontWeight = weight;
        slot.Block.Foreground = new SolidColorBrush(mainColor);
        // ALWAYS keep native DirectWrite TextBlock visible at full clarity!
        slot.Block.Opacity = 1.0;

        slot.PronBlock.FontSize = Math.Round(scaledMain * 0.56, 1);
        slot.PronBlock.Foreground = new SolidColorBrush(Color.FromArgb(dist == 0 ? (byte)215 : (byte)175, mainColor.R, mainColor.G, mainColor.B));

        slot.TransBlock.FontSize = Math.Round(scaledMain * 0.68, 1);
        slot.TransBlock.Foreground = new SolidColorBrush(Color.FromArgb(dist == 0 ? (byte)232 : (byte)195, mainColor.R, mainColor.G, mainColor.B));

        // Only render optional behind-glyph soft halo when user explicitly selects "glow" mode;
        // native DirectWrite TextBlock always stays on top at 100% sharpness with ZERO rectangular box!
        if (dist == 0 && _activeAnimMode == "glow" && hasText && slot.GlyphHdrImage != null)
        {
            slot.GlyphHdrImage.Visibility = Visibility.Visible;
            RenderPerGlyphHdrGlow(slot, mainColor);
        }
        else if (slot.GlyphHdrImage != null)
        {
            slot.GlyphHdrImage.Visibility = Visibility.Collapsed;
        }

        if (slot.BlurProps != null)
        {
            slot.BlurProps.InsertScalar("Blur.BlurAmount", targetBlur);
        }

        var visual = ElementCompositionPreview.GetElementVisual(slot.Button);
        var compositor = visual.Compositor;
        float centerX = _textAlignmentMode == "center" ? (float)(slot.Button.ActualWidth * 0.5)
                      : (_textAlignmentMode == "right" ? (float)slot.Button.ActualWidth : 0f);
        visual.CenterPoint = new Vector3(centerX, 18f, 0f);

        if (!animateTransition)
        {
            visual.Scale = new Vector3(targetScale, targetScale, 1.0f);
            visual.Opacity = targetOpacity;
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
            return;
        }

        AnimateSlotTextSlide(slot, stepDirection);

        var smoothEase = compositor.CreateCubicBezierEasingFunction(new Vector2(0.18f, 1.0f), new Vector2(0.32f, 1.0f));
        if (dist == 0 && _activeAnimMode == "pop" && hasText)
        {
            // 弹性浮现: Apple Music spring pop (0.94 -> elastic overshoot -> crisp 1.00) + subtle upward lift
            var scaleAnim = compositor.CreateSpringVector3Animation();
            scaleAnim.Target = "Scale";
            scaleAnim.InitialValue = new Vector3(0.94f, 0.94f, 1.0f);
            scaleAnim.FinalValue = new Vector3(1.0f, 1.0f, 1.0f);
            scaleAnim.DampingRatio = 0.62f;
            scaleAnim.Period = TimeSpan.FromMilliseconds(105);
            visual.StartAnimation("Scale", scaleAnim);

            var liftAnim = compositor.CreateSpringScalarAnimation();
            liftAnim.InitialValue = 7.0f;
            liftAnim.FinalValue = 0.0f;
            liftAnim.DampingRatio = 0.72f;
            liftAnim.Period = TimeSpan.FromMilliseconds(115);
            visual.StartAnimation("Translation.Y", liftAnim);
        }
        else if (dist == 0 && _activeAnimMode == "pulse" && hasText)
        {
            // 节拍脉动: dual-beat rhythmic heartbeat scale settling cleanly at 1.00
            var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
            scaleAnim.Duration = TimeSpan.FromMilliseconds(560);
            scaleAnim.InsertKeyFrame(0.0f, new Vector3(0.95f, 0.95f, 1.0f));
            scaleAnim.InsertKeyFrame(0.30f, new Vector3(1.055f, 1.055f, 1.0f), smoothEase);
            scaleAnim.InsertKeyFrame(0.55f, new Vector3(0.985f, 0.985f, 1.0f), smoothEase);
            scaleAnim.InsertKeyFrame(0.78f, new Vector3(1.022f, 1.022f, 1.0f), smoothEase);
            scaleAnim.InsertKeyFrame(1.0f, new Vector3(1.0f, 1.0f, 1.0f), smoothEase);
            visual.StartAnimation("Scale", scaleAnim);
        }
        else if (dist == 0 && _activeAnimMode == "focus" && hasText)
        {
            // 电影景深: fast cinema autofocus snap from soft depth plane into razor focus
            var cinemaEase = compositor.CreateCubicBezierEasingFunction(new Vector2(0.12f, 0.98f), new Vector2(0.24f, 1.0f));
            var scaleAnim = compositor.CreateVector3KeyFrameAnimation();
            scaleAnim.Duration = TimeSpan.FromMilliseconds(380);
            scaleAnim.InsertKeyFrame(0.0f, new Vector3(0.91f, 0.91f, 1.0f));
            scaleAnim.InsertKeyFrame(1.0f, new Vector3(1.0f, 1.0f, 1.0f), cinemaEase);
            visual.StartAnimation("Scale", scaleAnim);
        }
        else
        {
            visual.Scale = new Vector3(1.0f, 1.0f, 1.0f);
        }

        if (dist == 0 && _activeAnimMode == "sweep" && hasText)
        {
            // 流光扫入: horizontal light-beam glide-in with crisp settle (using Translation.X!)
            var sweepSlide = compositor.CreateScalarKeyFrameAnimation();
            sweepSlide.Duration = TimeSpan.FromMilliseconds(420);
            sweepSlide.InsertKeyFrame(0.0f, -20.0f);
            sweepSlide.InsertKeyFrame(1.0f, 0.0f, smoothEase);
            visual.StartAnimation("Translation.X", sweepSlide);
        }
        else if (dist == 0)
        {
            visual.Properties.InsertVector3("Translation", Vector3.Zero);
        }

        var opacityAnim = compositor.CreateScalarKeyFrameAnimation();
        if (dist == 0 && _activeAnimMode == "glow" && hasText)
        {
            opacityAnim.Duration = TimeSpan.FromMilliseconds(560);
            opacityAnim.InsertKeyFrame(0.0f, 0.55f);
            opacityAnim.InsertKeyFrame(0.45f, 1.0f, smoothEase);
            opacityAnim.InsertKeyFrame(1.0f, 1.0f, smoothEase);
        }
        else if (dist == 0 && _activeAnimMode == "sweep" && hasText)
        {
            opacityAnim.Duration = TimeSpan.FromMilliseconds(420);
            opacityAnim.InsertKeyFrame(0.0f, 0.25f);
            opacityAnim.InsertKeyFrame(1.0f, 1.0f, smoothEase);
        }
        else if (dist == 0 && _activeAnimMode == "focus" && hasText)
        {
            opacityAnim.Duration = TimeSpan.FromMilliseconds(380);
            opacityAnim.InsertKeyFrame(0.0f, 0.35f);
            opacityAnim.InsertKeyFrame(1.0f, 1.0f, smoothEase);
        }
        else if (dist == 0 && _activeAnimMode == "calm" && hasText)
        {
            opacityAnim.Duration = TimeSpan.FromMilliseconds(480);
            opacityAnim.InsertKeyFrame(0.0f, 0.45f);
            opacityAnim.InsertKeyFrame(1.0f, 1.0f, smoothEase);
        }
        else
        {
            opacityAnim.Duration = TimeSpan.FromMilliseconds(280);
            opacityAnim.InsertKeyFrame(1.0f, targetOpacity, smoothEase);
        }
        visual.StartAnimation("Opacity", opacityAnim);
    }

    /// <summary>
    /// Renders a subtle native-HiDPI behind-glyph optical halo ONLY in "glow" mode.
    /// Uses generous 36 DIP padding (> 3*sigma) so the blur NEVER clips into a rectangular box,
    /// while native DirectWrite TextBlock always renders razor-sharp foreground text on top.
    /// </summary>
    private void RenderPerGlyphHdrGlow(LyricSlot slot, Color mainColor)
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
                Color glowTint = _isLightCover
                    ? Color.FromArgb(64, mainColor.R, mainColor.G, mainColor.B)
                    : Color.FromArgb(145, 255, 255, 255);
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
                BlurAmount = _isLightCover ? 3.2f : 6.0f,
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
