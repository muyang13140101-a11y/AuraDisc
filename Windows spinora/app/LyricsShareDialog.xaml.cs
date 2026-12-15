using Microsoft.Graphics.Canvas;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI;

namespace SpinoraNative;

public sealed partial class LyricsShareDialog : ContentDialog
{
    private sealed record MenuOption(
        int Index,
        string Label,
        string? Subtitle = null,
        Color? SwatchColor = null,
        string? FontPreview = null);

    private readonly string _title;
    private readonly string _artist;
    private readonly string _album;
    private readonly string _originalLyrics;
    private readonly byte[]? _artworkBytes;
    private readonly AlbumColorPalette _palette;
    private readonly Color[] _curatedSwatches;
    private readonly List<string> _allLyricLines;
    private readonly double _positionSec;
    private readonly double _durationSec;
    private readonly DispatcherTimer _liveTimer;

    private MotionCoverStreamSession? _motionSession;
    private CanvasBitmap? _cachedCoverBmp;
    private WriteableBitmap? _previewBitmap;
    private int _previewBmpW;
    private int _previewBmpH;
    private bool _isRenderingPreview;
    private bool _isExporting;
    private bool _isUnloaded;
    private bool _disposeAfterExport;
    private double _animTimeSec;
    private string? _openMenuKey;

    private int _presetIdx = 0;
    private int _ratioIdx = 2;   // Default 3:4 Editorial Poster
    private int _themeIdx = 6;   // Default 日版唱片碟 (Tokyo OBI)
    private readonly ThemeParams _themeParams = new();
    private int _fxIdx = 1;      // Default 星芒流星雨
    private readonly OpticalFxParams _fxParams = new();
    private int _alignIdx = 0;   // 0 = 左齐排
    private int _sizeIdx = 7;    // Default 小三 / 标准
    private double _customFontScale = 1.0;
    private int _fontIdx = 0;
    private int _colorIdx = 0;   // 0 = 自适应
    private int _coverSrcIdx = 1; // Auto-switches to 0 (动态封面) if motion resource exists, else stays 1 (静态封面)
    private bool _userPickedCoverSrc;
    private int _surfaceIdx = 3;  // 3 = 亚麻纹
    private int _mp4DurSec = 10;  // Selectable 6 / 10 / 15s!
    private int _qrModeIdx = 0;   // 0 = 关闭 (default Off)
    private bool _hierarchicalFocus = true;
    private bool _showTimecode = true;
    private bool _showSwatches = false; // Default Off

    private bool _linePickerMode = true;
    private bool _suppressTextSync;
    private List<string> _sourceLyricLines = new();
    private readonly SortedSet<int> _selectedLineIndices = new();
    private readonly List<(Button Btn, Border Badge, TextBlock CheckMark, TextBlock LineText)> _lineRowControls = new();

    private static readonly (string Label, string Sub, int ExportW, int ExportH, int VideoW, int VideoH, int PrevW, int PrevH)[] RatioSpecs =
    {
        ("16:9", "3840×2160", 3840, 2160, 1920, 1080, 768, 432),
        ("9:16", "2160×3840", 2160, 3840, 1080, 1920, 432, 768),
        ("3:4",  "2400×3200", 2400, 3200, 1080, 1440, 540, 720),
        ("1:1",  "3000×3000", 3000, 3000, 1440, 1440, 640, 640),
        ("21:9", "3840×1646", 3840, 1646, 1920, 824, 812, 348),
    };

    private static readonly (string Label, string Sub)[] PresetSpecs =
    {
        ("日版碟", "3:4 · 唱片碟 + 亚麻纹"),
        ("网格页", "3:4 · 网格页 + 纯棉纸"),
        ("流光幕", "9:16 · 流光幕 + 极光幕"),
        ("玻璃牌", "16:9 · 玻璃牌 + 水波影"),
        ("刊物页", "3:4 · 刊物页 + 胶片光"),
        ("暗房片", "1:1 · 接触片 + 银盐粒"),
        ("小票单", "9:16 · 小票单 + 报纸点"),
        ("亚麻盒", "1:1 · 亚麻盒 + 碎金箔"),
    };

    private static readonly (string Label, string Sub)[] AlignSpecs =
    {
        ("左齐排", "齐左排版"),
        ("居中排", "中轴居中"),
        ("右齐排", "齐右留白"),
        ("两端齐", "齐行版心"),
        ("缩进排", "错落缩进"),
        ("阶梯排", "诗行阶梯"),
    };

    private static readonly (string Label, double Scale)[] SizeSpecs =
    {
        ("初号", 1.72),
        ("小初", 1.54),
        ("一号", 1.38),
        ("小一", 1.26),
        ("二号", 1.16),
        ("小二", 1.08),
        ("三号", 1.02),
        ("小三", 0.96),
        ("四号", 0.90),
        ("小四", 0.82),
        ("五号", 0.74),
        ("小五", 0.66),
    };

    private (string Label, string Family)[] _fontSpecs = Array.Empty<(string, string)>();

    private static readonly (string Label, string Sub)[] CoverSrcSpecs =
    {
        ("动态封面", "动态视频封面"),
        ("静态封面", "高清静态原画"),
        ("纯字排版", "无封面纯字"),
    };

    private static readonly (string Label, string Sub)[] QrModeSpecs =
    {
        ("关闭", "不显示二维码"),
        ("Spotify", "Spotify 扫码"),
        ("Apple", "Apple Music"),
        ("网易云", "网易云音乐"),
        ("QQ音乐", "QQ 音乐"),
    };

    private static readonly (string Label, ShareCardStudioEngine.LivePhotoExportFormat Format)[] LivePhotoFormatSpecs =
    {
        ("iOS 实况 (MOV)", ShareCardStudioEngine.LivePhotoExportFormat.IosMov),
        ("安卓实况 (JPG)", ShareCardStudioEngine.LivePhotoExportFormat.AndroidJpg),
    };

    private static (string Label, string Family)[] BuildDynamicFontSpecs(bool preferCjk)
    {
        var cjkCurated = new (string Label, string Family)[]
        {
            ("微软雅黑", "Microsoft YaHei UI"),
            ("等线", "DengXian"),
            ("宋体", "SimSun"),
            ("楷体", "KaiTi"),
            ("仿宋", "FangSong"),
            ("黑体", "SimHei"),
            ("幼圆", "YouYuan"),
            ("隶书", "LiSu"),
            ("华文中宋", "STZhongsong"),
            ("华文仿宋", "STFangsong"),
            ("华文楷体", "STKaiti"),
            ("华文行楷", "STXingkai"),
        };
        var latinCurated = new (string Label, string Family)[]
        {
            ("Segoe UI", "Segoe UI Variable Display"),
            ("Georgia", "Georgia"),
            ("Bahnschrift", "Bahnschrift"),
            ("Palatino", "Palatino Linotype"),
            ("Garamond", "Garamond"),
            ("Cambria", "Cambria"),
            ("Verdana", "Verdana"),
            ("Calibri", "Calibri"),
            ("Consolas", "Consolas"),
            ("Times New Roman", "Times New Roman"),
        };

        var list = new List<(string Label, string Family)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string[] installedEn = Array.Empty<string>();
        string[] installedZh = Array.Empty<string>();
        try
        {
            installedEn = Microsoft.Graphics.Canvas.Text.CanvasTextFormat.GetSystemFontFamilies(new[] { "en-US" });
            installedZh = Microsoft.Graphics.Canvas.Text.CanvasTextFormat.GetSystemFontFamilies(new[] { "zh-CN" });
        }
        catch { }
        var installedSet = new HashSet<string>(installedEn, StringComparer.OrdinalIgnoreCase);
        foreach (var z in installedZh) installedSet.Add(z);

        void AppendGroup((string Label, string Family)[] group)
        {
            foreach (var g in group)
            {
                if (installedSet.Count == 0 || installedSet.Contains(g.Family) || installedSet.Contains(g.Label))
                {
                    if (seen.Add(g.Family)) list.Add(g);
                }
            }
        }

        void AppendInstalled(string[] pool, bool wantCjk)
        {
            foreach (string raw in pool)
            {
                string name = raw.Trim();
                if (string.IsNullOrEmpty(name) || name.StartsWith("@")) continue;
                string up = name.ToUpperInvariant();
                if (up.Contains("EMOJI") || up.Contains("SYMBOL") || up.Contains("ICON") || up.Contains("WINGDING") || up.Contains("WEBDING") || up.Contains("MARLETT") || up.Contains("HOLOLENS"))
                    continue;
                bool hasCjk = name.Any(c => c >= 0x4E00 && c <= 0x9FFF);
                bool looksCjk = hasCjk || up.Contains("PINGFANG") || up.Contains("SOURCE HAN") || up.Contains("NOTO SANS SC")
                    || up.Contains("NOTO SERIF SC") || up.Contains("MISANS") || up.Contains("HARMONYOS") || up.Contains("ALIBABA") || up.Contains("LXGW");
                if (wantCjk != looksCjk) continue;
                if (seen.Add(name)) list.Add((name, name));
            }
        }

        if (preferCjk)
        {
            AppendGroup(cjkCurated);
            AppendInstalled(installedZh, wantCjk: true);
            AppendGroup(latinCurated);
            AppendInstalled(installedEn, wantCjk: false);
        }
        else
        {
            AppendGroup(latinCurated);
            AppendInstalled(installedEn, wantCjk: false);
            AppendGroup(cjkCurated);
            AppendInstalled(installedZh, wantCjk: true);
        }

        return list.Count > 0 ? list.ToArray() : cjkCurated;
    }

    public LyricsShareDialog(
        string title,
        string artist,
        string lyricsPreview,
        byte[]? artworkBytes = null,
        AlbumColorPalette? palette = null,
        List<string>? allLyricLines = null,
        string album = "",
        string? motionStreamUrl = null,
        bool motionIsHls = false,
        double positionSec = 88.4,
        double durationSec = 226.0)
    {
        _title = string.IsNullOrWhiteSpace(title) ? "AuraDisc" : title;
        _artist = string.IsNullOrWhiteSpace(artist) ? "未知歌手" : artist;
        _album = album ?? "";
        _originalLyrics = string.IsNullOrWhiteSpace(lyricsPreview) ? "在音乐流动的缝隙里，与此刻重逢" : lyricsPreview.Trim();
        _artworkBytes = artworkBytes;
        _palette = palette ?? ColorExtractor.DefaultPalette;
        _curatedSwatches = ShareCardStudioEngine.ExtractCuratedSwatches(artworkBytes, _palette);
        _allLyricLines = allLyricLines ?? new List<string>();
        _positionSec = positionSec > 0 ? positionSec : 88.4;
        _durationSec = durationSec > 5 ? durationSec : 226.0;
        bool isCjkSong = (_originalLyrics + _title).Any(c => c >= 0x4E00 && c <= 0x9FFF);
        _fontSpecs = BuildDynamicFontSpecs(preferCjk: isCjkSong);
        _coverSrcIdx = !string.IsNullOrWhiteSpace(motionStreamUrl) ? 0 : 1;

        InitializeComponent();

        if (Content is FrameworkElement root)
        {
            BindControlsAndEvents(root);
        }

        InitializeLinePickerState();
        SwitchLyricsEditorMode(true);
        ApplyPreset(0);

        Loaded += (_, _) =>
        {
            if (Content is LiquidGlassControl shell && XamlRoot != null)
            {
                var sz = XamlRoot.Size;
                if (sz.Width > 400 && sz.Height > 300)
                {
                    shell.Width = Math.Clamp(sz.Width * 0.90, 1080, 1480);
                    shell.Height = Math.Clamp(sz.Height * 0.86, 640, 890);
                }
            }
            _lyricLinePickerHost?.NotifyContentChanged();
        };

        _ = InitializeCoverAndMotionStreamAsync(motionStreamUrl, motionIsHls);

        _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) }; // 30fps live studio preview
        _liveTimer.Tick += (_, _) =>
        {
            _animTimeSec += 0.033;
            RenderLivePreviewNow();
        };
        _liveTimer.Start();

        Unloaded += (_, _) =>
        {
            _isUnloaded = true;
            _liveTimer.Stop();
            if (_isExporting)
            {
                // Keep motion session & cover bitmap alive until background export finishes!
                _disposeAfterExport = true;
                return;
            }
            _motionSession?.Dispose();
            _motionSession = null;
            _cachedCoverBmp?.Dispose();
            _cachedCoverBmp = null;
        };
    }

    private Button? _btnModeLinePicker;
    private Button? _btnModeManualEdit;
    private TextBlock? _txtSelectedLineCount;
    private LiquidGlassControl? _lyricLinePickerHost;
    private LiquidGlassControl? _manualEditGlassHost;
    private StackPanel? _lyricLinesListPanel;
    private Button? _btnDur6s;
    private Button? _btnDur10s;
    private Button? _btnDur15s;
    private Button? _btnToggleAvoidCover;
    private Button? _btnToggleSkipCoverMat;
    private bool _skipCoverMaterial;
    private Button? _btnToggleHierarchy;
    private Button? _btnToggleTimecode;
    private Button? _btnToggleSwatches;
    private Button? _btnCycleQr;

    private void BindControlsAndEvents(FrameworkElement root)
    {
        if (root.FindName("BtnCloseStudio") is Button bClose) bClose.Click += (_, _) => Hide();

        _btnModeLinePicker = root.FindName("BtnModeLinePicker") as Button;
        _btnModeManualEdit = root.FindName("BtnModeManualEdit") as Button;
        _txtSelectedLineCount = root.FindName("TxtSelectedLineCount") as TextBlock;
        _lyricLinePickerHost = root.FindName("LyricLinePickerHost") as LiquidGlassControl;
        _manualEditGlassHost = root.FindName("ManualEditGlassHost") as LiquidGlassControl;
        _lyricLinesListPanel = root.FindName("LyricLinesListPanel") as StackPanel;

        _btnDur6s = root.FindName("BtnDur6s") as Button;
        _btnDur10s = root.FindName("BtnDur10s") as Button;
        _btnDur15s = root.FindName("BtnDur15s") as Button;
        _btnToggleAvoidCover = root.FindName("BtnToggleAvoidCover") as Button;
        _btnToggleSkipCoverMat = root.FindName("BtnToggleSkipCoverMat") as Button;
        _btnToggleHierarchy = root.FindName("BtnToggleHierarchy") as Button;
        _btnToggleTimecode = root.FindName("BtnToggleTimecode") as Button;
        _btnToggleSwatches = root.FindName("BtnToggleSwatches") as Button;
        _btnCycleQr = root.FindName("BtnCycleQr") as Button;

        if (_btnDur6s != null) _btnDur6s.Click += (_, _) => SetMp4Duration(6);
        if (_btnDur10s != null) _btnDur10s.Click += (_, _) => SetMp4Duration(10);
        if (_btnDur15s != null) _btnDur15s.Click += (_, _) => SetMp4Duration(15);

        if (_btnToggleAvoidCover != null)
        {
            _btnToggleAvoidCover.Click += (_, _) =>
            {
                _fxParams.AvoidCover = !_fxParams.AvoidCover;
                UpdateControlsAndPreview();
            };
        }
        if (_btnToggleSkipCoverMat != null)
        {
            _btnToggleSkipCoverMat.Click += (_, _) =>
            {
                _skipCoverMaterial = !_skipCoverMaterial;
                UpdateControlsAndPreview();
            };
        }

        if (_btnToggleHierarchy != null)
        {
            _btnToggleHierarchy.Click += (_, _) =>
            {
                _hierarchicalFocus = !_hierarchicalFocus;
                UpdateControlsAndPreview();
            };
        }
        if (_btnToggleTimecode != null)
        {
            _btnToggleTimecode.Click += (_, _) =>
            {
                _showTimecode = !_showTimecode;
                UpdateControlsAndPreview();
            };
        }
        if (_btnToggleSwatches != null)
        {
            _btnToggleSwatches.Click += (_, _) =>
            {
                _showSwatches = !_showSwatches;
                UpdateControlsAndPreview();
            };
        }

        if (DropdownOverlayHost != null)
        {
            DropdownOverlayHost.PointerPressed += (_, e) =>
            {
                bool insideMain = false;
                if (DropdownMenuCard != null)
                {
                    var pt = e.GetCurrentPoint(DropdownMenuCard).Position;
                    insideMain = pt.X >= 0 && pt.Y >= 0 && pt.X <= DropdownMenuCard.ActualWidth && pt.Y <= DropdownMenuCard.ActualHeight;
                }
                bool insideSub = false;
                if (FxSubPageCard is { Visibility: Visibility.Visible })
                {
                    var pt2 = e.GetCurrentPoint(FxSubPageCard).Position;
                    insideSub = pt2.X >= 0 && pt2.Y >= 0 && pt2.X <= FxSubPageCard.ActualWidth && pt2.Y <= FxSubPageCard.ActualHeight;
                }
                if (!insideMain && !insideSub)
                {
                    CloseDropdown();
                    e.Handled = true;
                }
            };
        }

        WireDropdownButton(root, "BtnDropPreset", "preset", DropWrapPreset, BuildPresetOptions, () => _presetIdx, ApplyPreset, 112);
        WireDropdownButton(root, "BtnDropRatio", "ratio", DropWrapRatio, BuildRatioOptions, () => _ratioIdx, idx =>
        {
            _presetIdx = -1;
            _ratioIdx = idx;
            UpdateControlsAndPreview();
        }, 88);
        WireDropdownButton(root, "BtnDropTheme", "theme", DropWrapTheme, BuildThemeOptions, () => _themeIdx, idx =>
        {
            _presetIdx = -1;
            _themeIdx = idx;
            _surfaceIdx = idx switch
            {
                0 or 1 => 0,
                6 or 11 => 3,
                8 => 2,
                12 => 6,
                13 or 17 => 5,
                14 or 22 => 7,
                18 or 21 => 8,
                19 => 9,
                23 => 11,
                _ => 1,
            };
            UpdateControlsAndPreview();
            RefreshThemeSubPageCascade();
        }, 112, closeOnPick: false);
        WireDropdownButton(root, "BtnDropFx", "fx", DropWrapFx, BuildFxOptions, () => _fxIdx, idx =>
        {
            _presetIdx = -1;
            _fxIdx = idx;
            UpdateControlsAndPreview();
            RefreshFxSubPageCascade();
        }, 112, closeOnPick: false);
        WireDropdownButton(root, "BtnDropAlign", "align", DropWrapAlign, BuildAlignOptions, () => _alignIdx, idx =>
        {
            _alignIdx = idx;
            UpdateControlsAndPreview();
        }, 100);
        WireDropdownButton(root, "BtnDropSize", "size", DropWrapSize, BuildSizeOptions, () => _sizeIdx, idx =>
        {
            _sizeIdx = idx;
            _customFontScale = SizeSpecs[Math.Clamp(idx, 0, SizeSpecs.Length - 1)].Scale;
            UpdateControlsAndPreview();
            RefreshSizeSubPageCascade();
        }, 92, closeOnPick: false);
        WireDropdownButton(root, "BtnDropFont", "font", DropWrapFont, BuildFontOptions, () => _fontIdx, idx =>
        {
            _fontIdx = idx;
            UpdateControlsAndPreview();
        }, 148);
        WireDropdownButton(root, "BtnDropColor", "color", DropWrapColor, BuildColorOptions, () => _colorIdx, idx =>
        {
            _colorIdx = idx;
            UpdateControlsAndPreview();
        }, 104);
        WireDropdownButton(root, "BtnDropCoverSrc", "coversrc", DropWrapCoverSrc, BuildCoverSrcOptions, () => _coverSrcIdx, idx =>
        {
            _userPickedCoverSrc = true;
            _coverSrcIdx = idx;
            UpdateControlsAndPreview();
        }, 116);
        WireDropdownButton(root, "BtnDropSurface", "surface", DropWrapSurface, BuildSurfaceOptions, () => _surfaceIdx, idx =>
        {
            _surfaceIdx = idx;
            UpdateControlsAndPreview();
        }, 104);
        WireDropdownButton(root, "BtnCycleQr", "qr", root.FindName("DropWrapQr") as LiquidGlassControl, BuildQrOptions, () => _qrModeIdx, idx =>
        {
            _qrModeIdx = idx;
            UpdateControlsAndPreview();
        }, 108);

        if (_btnModeLinePicker != null) _btnModeLinePicker.Click += (_, _) => SwitchLyricsEditorMode(true);
        if (_btnModeManualEdit != null) _btnModeManualEdit.Click += (_, _) => SwitchLyricsEditorMode(false);

        if (SelectedLyricsBox != null)
        {
            SelectedLyricsBox.TextChanged += (_, _) =>
            {
                if (_suppressTextSync) return;
                RenderLivePreviewNow();
            };
        }

        if (root.FindName("BtnPickHighlightLyrics") is Button bPick) bPick.Click += (_, _) => PickHighlightLyrics();
        if (root.FindName("BtnSelectAllLines") is Button bAll) bAll.Click += (_, _) => SelectAllLyricLines();
        if (root.FindName("BtnResetLyrics") is Button bReset) bReset.Click += (_, _) => ClearOrResetLyricLines();

        if (root.FindName(nameof(BtnCopyLyricsText)) is Button bCopyTxt)
        {
            bCopyTxt.Click += (_, _) =>
            {
                var pkg = new DataPackage();
                pkg.SetText($"{SelectedLyricsBox?.Text}\n—— {_title} · {_artist}");
                Clipboard.SetContent(pkg);
                if (ExportStatusText != null) ExportStatusText.Text = "已复制所选歌词文本";
            };
        }
        if (root.FindName("BtnCopyCardImage") is Button bCopyImg) bCopyImg.Click += async (_, _) => await CopyCardPngToClipboardAsync();
        if (root.FindName(nameof(BtnExport4kCard)) is Button bExpPng) bExpPng.Click += async (_, _) => await Export4kCardAsync();
        if (root.FindName(nameof(BtnExportLiveMp4)) is Button bExpMp4) bExpMp4.Click += async (_, _) => await ExportLiveVideoMp4Async();
        if (root.FindName("BtnExportLivePhoto") is Button bExpLp)
        {
            bExpLp.Click += (_, _) =>
            {
                var lpAnchor = root.FindName("DropWrapLivePhoto") as FrameworkElement ?? bExpLp;
                if (_openMenuKey == "livephoto_fmt" && DropdownOverlayHost?.Visibility == Visibility.Visible)
                {
                    CloseDropdown();
                    return;
                }
                var opts = LivePhotoFormatSpecs.Select((s, i) => new MenuOption(i, s.Label)).ToList();
                OpenDropdownMenu("livephoto_fmt", lpAnchor, opts, -1, idx =>
                {
                    CloseDropdown();
                    var fmt = LivePhotoFormatSpecs[Math.Clamp(idx, 0, LivePhotoFormatSpecs.Length - 1)].Format;
                    _ = ExportLivePhotoAsync(fmt);
                }, 148);
            };
        }
    }

    private void SetMp4Duration(int sec)
    {
        _mp4DurSec = sec;
        UpdateControlsAndPreview();
    }

    private async Task InitializeCoverAndMotionStreamAsync(string? streamUrl, bool isHls)
    {
        try
        {
            var device = CanvasDevice.GetSharedDevice();
            _cachedCoverBmp = await LoadWin2dCoverAsync(device);
        }
        catch { }

        if (DispatcherQueue != null)
        {
            _motionSession = new MotionCoverStreamSession(DispatcherQueue, _title, _artist, _album, streamUrl, isHls);
            _motionSession.MotionAvailabilityChanged += () =>
            {
                if (!_userPickedCoverSrc && _motionSession?.HasMotionResource == true && _coverSrcIdx == 1)
                {
                    _coverSrcIdx = 0; // Auto-enable 动态封面 when motion cover is detected!
                    UpdateControlsAndPreview();
                }
            };
            _motionSession.FrameUpdated += () =>
            {
                if (!_userPickedCoverSrc && _coverSrcIdx == 1 && _motionSession?.HasLiveFrame == true)
                {
                    _coverSrcIdx = 0;
                    UpdateControlsAndPreview();
                }
                UpdateMotionBadgeText();
            };
        }
        UpdateMotionBadgeText();
        RenderLivePreviewNow();
    }

    private void UpdateMotionBadgeText()
    {
        // Top-left resolution badge removed per UI cleanup.
    }

    private (string Label, Color? CustomValue, Color TextPreview)[] GetColorSpecs()
    {
        Color swatchAccent = _curatedSwatches.Length > 1 ? _curatedSwatches[1] : _palette.Accent;
        return new (string, Color?, Color)[]
        {
            ("自适应", null, Colors.White),
            ("宣纸白", Color.FromArgb(255, 248, 246, 240), Color.FromArgb(255, 248, 246, 240)),
            ("炭黑墨", Color.FromArgb(255, 24, 26, 30), Color.FromArgb(255, 168, 174, 186)),
            ("香槟金", Color.FromArgb(255, 232, 204, 146), Color.FromArgb(255, 232, 204, 146)),
            ("专辑色", swatchAccent, swatchAccent),
            ("银盐灰", Color.FromArgb(255, 206, 208, 214), Color.FromArgb(255, 206, 208, 214)),
            ("朱砂红", Color.FromArgb(255, 218, 82, 78), Color.FromArgb(255, 238, 102, 98)),
            ("黛蓝墨", Color.FromArgb(255, 114, 158, 224), Color.FromArgb(255, 134, 178, 244)),
            ("Mint", Color.FromArgb(255, 112, 216, 176), Color.FromArgb(255, 112, 216, 176)),
        };
    }

    private void WireDropdownButton(
        FrameworkElement root,
        string btnName,
        string menuKey,
        LiquidGlassControl? anchorWrap,
        Func<List<MenuOption>> optionsFactory,
        Func<int> getActiveIdx,
        Action<int> onSelect,
        double minWidth = 132,
        bool closeOnPick = true)
    {
        if (root.FindName(btnName) is not Button btn || anchorWrap == null) return;
        btn.Click += (_, _) =>
        {
            if (_openMenuKey == menuKey && DropdownOverlayHost?.Visibility == Visibility.Visible)
            {
                CloseDropdown();
                return;
            }
            OpenDropdownMenu(menuKey, anchorWrap, optionsFactory(), getActiveIdx(), idx =>
            {
                onSelect(idx);
                if (closeOnPick)
                {
                    CloseDropdown();
                }
                else
                {
                    // Refresh highlight in main list when keeping menu open for cascaded FX sub-panel
                    if (DropdownMenuItemsPanel != null)
                    {
                        for (int i = 0; i < DropdownMenuItemsPanel.Children.Count; i++)
                        {
                            if (DropdownMenuItemsPanel.Children[i] is Button b)
                            {
                                b.Background = new SolidColorBrush(i == idx ? Color.FromArgb(72, 255, 255, 255) : Colors.Transparent);
                            }
                        }
                    }
                }
            }, minWidth);
        };
    }

    private List<MenuOption> BuildPresetOptions() =>
        PresetSpecs.Select((p, i) => new MenuOption(i, p.Label, p.Sub)).ToList();

    private List<MenuOption> BuildRatioOptions() =>
        RatioSpecs.Select((r, i) => new MenuOption(i, r.Label, r.Sub)).ToList();

    private List<MenuOption> BuildThemeOptions() =>
        ShareCardStudioEngine.LyricThemes.Select((t, i) => new MenuOption(i, t.Label, $"{t.Series} · {t.Sub}")).ToList();

    private List<MenuOption> BuildFxOptions() =>
        ShareCardStudioEngine.OpticalFxSpecs.Select((f, i) => new MenuOption(i, f.Label, f.Sub)).ToList();

    private List<MenuOption> BuildAlignOptions() =>
        AlignSpecs.Select((a, i) => new MenuOption(i, a.Label, a.Sub)).ToList();

    private List<MenuOption> BuildSizeOptions() =>
        SizeSpecs.Select((s, i) => new MenuOption(i, s.Label)).ToList();

    private List<MenuOption> BuildFontOptions() =>
        _fontSpecs.Select((f, i) => new MenuOption(i, f.Label, null, null, f.Family)).ToList();

    private List<MenuOption> BuildColorOptions() =>
        GetColorSpecs().Select((c, i) => new MenuOption(i, c.Label, null, c.TextPreview)).ToList();

    private List<MenuOption> BuildQrOptions() =>
        QrModeSpecs.Select((q, i) => new MenuOption(i, q.Label)).ToList();

    private List<MenuOption> BuildCoverSrcOptions() =>
        CoverSrcSpecs.Select((c, i) => new MenuOption(i, c.Label, c.Sub)).ToList();

    private List<MenuOption> BuildSurfaceOptions() =>
        ShareCardStudioEngine.SurfaceSpecs.Select((s, i) => new MenuOption(i, s.Label, s.Sub)).ToList();

    public void OpenAlignDropdownForVerify()
    {
        if (DropWrapAlign != null)
        {
            OpenDropdownMenu("align", DropWrapAlign, BuildAlignOptions(), _alignIdx, idx => { _alignIdx = idx; UpdateControlsAndPreview(); CloseDropdown(); });
        }
    }

    public void ApplyPresetForVerify(int presetIdx) => ApplyPreset(presetIdx);

    private void ApplyPreset(int presetIdx)
    {
        _presetIdx = Math.Clamp(presetIdx, 0, PresetSpecs.Length - 1);
        _colorIdx = 0;
        switch (_presetIdx)
        {
            case 0: // 日版碟
                _ratioIdx = 2; _themeIdx = 6; _fxIdx = 1; _alignIdx = 0; _sizeIdx = 7; _customFontScale = 0.96; _fontIdx = 0; _surfaceIdx = 3;
                break;
            case 1: // 网格页
                _ratioIdx = 2; _themeIdx = 3; _fxIdx = 0; _alignIdx = 0; _sizeIdx = 6; _customFontScale = 1.02; _fontIdx = 0; _surfaceIdx = 1;
                break;
            case 2: // 流光幕
                _ratioIdx = 1; _themeIdx = 0; _fxIdx = 9; _alignIdx = 0; _sizeIdx = 5; _customFontScale = 1.08; _fontIdx = 0; _surfaceIdx = 0;
                break;
            case 3: // 玻璃牌
                _ratioIdx = 0; _themeIdx = 1; _fxIdx = 12; _alignIdx = 0; _sizeIdx = 7; _customFontScale = 0.96; _fontIdx = 0; _surfaceIdx = 7;
                break;
            case 4: // 刊物页
                _ratioIdx = 2; _themeIdx = 4; _fxIdx = 10; _alignIdx = 0; _sizeIdx = 7; _customFontScale = 0.96; _fontIdx = Math.Min(1, _fontSpecs.Length - 1); _surfaceIdx = 1;
                break;
            case 5: // 暗房片
                _ratioIdx = 3; _themeIdx = 8; _fxIdx = 10; _alignIdx = 0; _sizeIdx = 7; _customFontScale = 0.96; _fontIdx = Math.Min(2, _fontSpecs.Length - 1); _surfaceIdx = 2;
                break;
            case 6: // 小票单
                _ratioIdx = 1; _themeIdx = 9; _fxIdx = 8; _alignIdx = 0; _sizeIdx = 9; _customFontScale = 0.82; _fontIdx = 0; _surfaceIdx = 9;
                break;
            case 7: // 亚麻盒
                _ratioIdx = 3; _themeIdx = 11; _fxIdx = 13; _alignIdx = 1; _sizeIdx = 7; _customFontScale = 0.96; _fontIdx = Math.Min(1, _fontSpecs.Length - 1); _surfaceIdx = 3;
                break;
        }
        UpdateControlsAndPreview();
    }

    private string? ResolveActiveQrUrl()
    {
        if (_qrModeIdx <= 0) return null;
        string q = Uri.EscapeDataString($"{_title} {_artist}".Trim());
        return _qrModeIdx switch
        {
            1 => $"https://open.spotify.com/search/{q}",
            2 => $"https://music.apple.com/search?term={q}",
            3 => $"https://music.163.com/#/search/m/?s={q}",
            _ => $"https://y.qq.com/n/ryqq/search?w={q}",
        };
    }

    private void UpdateControlsAndPreview()
    {
        var colors = GetColorSpecs();
        _ratioIdx = Math.Clamp(_ratioIdx, 0, RatioSpecs.Length - 1);
        _themeIdx = Math.Clamp(_themeIdx, 0, ShareCardStudioEngine.LyricThemes.Length - 1);
        _fxIdx = Math.Clamp(_fxIdx, 0, ShareCardStudioEngine.OpticalFxSpecs.Length - 1);
        _alignIdx = Math.Clamp(_alignIdx, 0, AlignSpecs.Length - 1);
        _sizeIdx = Math.Clamp(_sizeIdx, 0, SizeSpecs.Length - 1);
        _fontIdx = Math.Clamp(_fontIdx, 0, Math.Max(0, _fontSpecs.Length - 1));
        _colorIdx = Math.Clamp(_colorIdx, 0, colors.Length - 1);
        _coverSrcIdx = Math.Clamp(_coverSrcIdx, 0, 2);
        _surfaceIdx = Math.Clamp(_surfaceIdx, 0, ShareCardStudioEngine.SurfaceSpecs.Length - 1);

        if (TxtDropPreset != null)
            TxtDropPreset.Text = (_presetIdx >= 0 && _presetIdx < PresetSpecs.Length) ? PresetSpecs[_presetIdx].Label : "自定义";
        if (TxtDropRatio != null) TxtDropRatio.Text = RatioSpecs[_ratioIdx].Label;
        if (TxtDropTheme != null)
        {
            string rawTheme = ShareCardStudioEngine.LyricThemes[_themeIdx].Label;
            int dotPos = rawTheme.IndexOf('·');
            TxtDropTheme.Text = dotPos >= 0 ? rawTheme[(dotPos + 1)..].Trim() : rawTheme;
        }
        if (TxtDropFx != null) TxtDropFx.Text = ShareCardStudioEngine.OpticalFxSpecs[_fxIdx].Label;
        if (TxtDropAlign != null) TxtDropAlign.Text = AlignSpecs[_alignIdx].Label;
        if (TxtDropSize != null)
            TxtDropSize.Text = _sizeIdx >= 0 && _sizeIdx < SizeSpecs.Length ? SizeSpecs[_sizeIdx].Label : $"{Math.Round(_customFontScale * 100)}%";
        if (TxtDropFont != null && _fontSpecs.Length > 0)
        {
            TxtDropFont.Text = _fontSpecs[_fontIdx].Label;
            try { TxtDropFont.FontFamily = new FontFamily(_fontSpecs[_fontIdx].Family); } catch { }
        }
        if (TxtDropColor != null)
        {
            TxtDropColor.Text = colors[_colorIdx].Label;
            TxtDropColor.Foreground = new SolidColorBrush(colors[_colorIdx].TextPreview);
        }

        if (TxtDropCoverSrc != null)
        {
            TxtDropCoverSrc.Text = _coverSrcIdx switch
            {
                1 => "静态封面",
                2 => "纯字排版",
                _ => "动态封面",
            };
        }
        if (TxtDropSurface != null)
        {
            TxtDropSurface.Text = ShareCardStudioEngine.SurfaceSpecs[_surfaceIdx].Label;
        }

        UpdatePillToggleVisual(_btnToggleAvoidCover, _fxParams.AvoidCover);
        UpdatePillToggleVisual(_btnToggleSkipCoverMat, _skipCoverMaterial);
        UpdatePillToggleVisual(_btnToggleHierarchy, _hierarchicalFocus);
        UpdatePillToggleVisual(_btnToggleTimecode, _showTimecode);
        UpdatePillToggleVisual(_btnToggleSwatches, _showSwatches);
        if (Content is FrameworkElement qrRoot && qrRoot.FindName("TxtDropQr") is TextBlock txtQr)
        {
            txtQr.Text = _qrModeIdx switch
            {
                1 => "Spotify",
                2 => "Apple",
                3 => "网易云",
                4 => "QQ音乐",
                _ => "二维码关",
            };
        }
        if (_btnCycleQr != null)
        {
            UpdatePillToggleVisual(_btnCycleQr, _qrModeIdx > 0);
        }

        UpdateDurationPill(_btnDur6s, _mp4DurSec == 6);
        UpdateDurationPill(_btnDur10s, _mp4DurSec == 10);
        UpdateDurationPill(_btnDur15s, _mp4DurSec == 15);
        if (TxtExportMp4Btn != null) TxtExportMp4Btn.Text = "导出 MP4";

        var rSpec = RatioSpecs[_ratioIdx];
        if (LivePreviewHost != null)
        {
            LivePreviewHost.Width = rSpec.PrevW;
            LivePreviewHost.Height = rSpec.PrevH;
        }

        UpdateMotionBadgeText();
        RenderLivePreviewNow();
    }

    private static void UpdatePillToggleVisual(Button? b, bool on)
    {
        if (b == null) return;
        b.Background = new SolidColorBrush(on ? Color.FromArgb(62, 255, 255, 255) : Color.FromArgb(22, 255, 255, 255));
        b.Foreground = new SolidColorBrush(on ? Colors.White : Color.FromArgb(196, 255, 255, 255));
        b.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private static void UpdateDurationPill(Button? b, bool active)
    {
        if (b == null) return;
        b.Background = new SolidColorBrush(active ? Color.FromArgb(72, 255, 255, 255) : Colors.Transparent);
        b.Foreground = new SolidColorBrush(active ? Colors.White : Color.FromArgb(196, 255, 255, 255));
        b.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private LyricCardRenderOptions BuildRenderOptions()
    {
        string text = SelectedLyricsBox?.Text ?? "";
        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        if (lines.Count == 0) lines.Add("在音乐流动的缝隙里，与此刻重逢");

        double startSec = _positionSec;
        double endSec = Math.Min(_durationSec, startSec + Math.Max(8.0, lines.Count * 4.5));
        string tc = $"{(int)startSec / 60:00}:{(int)startSec % 60:00}.{(int)((startSec % 1) * 10)} — {(int)endSec / 60:00}:{(int)endSec % 60:00}.0";

        return new LyricCardRenderOptions
        {
            Title = _title,
            Artist = _artist,
            Album = _album,
            LyricLines = lines,
            ThemeIndex = _themeIdx,
            ThemeParams = _themeParams.Clone(),
            FxIndex = _fxIdx,
            FxParams = _fxParams.Clone(),
            AlignIndex = _alignIdx,
            SizeIndex = _sizeIdx,
            CustomFontScale = _customFontScale,
            FontFamily = _fontSpecs.Length > 0 ? _fontSpecs[Math.Clamp(_fontIdx, 0, _fontSpecs.Length - 1)].Family : "Microsoft YaHei UI",
            CustomTextColor = GetColorSpecs()[_colorIdx].CustomValue,
            CoverMode = (ShareCoverSourceMode)_coverSrcIdx,
            SurfaceFinish = (ShareSurfaceFinish)_surfaceIdx,
            SkipCoverMaterial = _skipCoverMaterial,
            HierarchicalFocus = _hierarchicalFocus,
            ShowTimecode = _showTimecode,
            ShowPaletteStrip = _showSwatches,
            QrUrl = ResolveActiveQrUrl(),
            TimecodeLabel = tc,
            ProgressFraction = _durationSec > 1 ? Math.Clamp(_positionSec / _durationSec, 0.08, 0.92) : 0.38,
            Palette = _palette,
            CuratedSwatches = _curatedSwatches,
        };
    }

    private void RenderLivePreviewNow()
    {
        if (_isRenderingPreview || _isExporting || LivePreviewImage == null) return;
        _isRenderingPreview = true;
        try
        {
            var rSpec = RatioSpecs[_ratioIdx];
            int pw = rSpec.PrevW;
            int ph = rSpec.PrevH;

            if (_previewBitmap == null || _previewBmpW != pw || _previewBmpH != ph)
            {
                _previewBitmap = new WriteableBitmap(pw, ph);
                _previewBmpW = pw;
                _previewBmpH = ph;
                LivePreviewImage.Source = _previewBitmap;
            }

            var device = CanvasDevice.GetSharedDevice();
            var opt = BuildRenderOptions();
            using var target = new CanvasRenderTarget(device, pw, ph, 96f);
            using (var ds = target.CreateDrawingSession())
            {
                ShareCardStudioEngine.RenderLyricCard(
                    device, ds, pw, ph,
                    _animTimeSec, _mp4DurSec,
                    _cachedCoverBmp, _motionSession?.GetLiveCanvasImage(),
                    opt, isPreview: true);
            }

            byte[] bgra = target.GetPixelBytes();
            using var stream = _previewBitmap.PixelBuffer.AsStream();
            stream.Seek(0, SeekOrigin.Begin);
            stream.Write(bgra, 0, bgra.Length);
            _previewBitmap.Invalidate();
        }
        catch { }
        finally
        {
            _isRenderingPreview = false;
        }
    }

    private async Task<CanvasBitmap?> LoadWin2dCoverAsync(CanvasDevice device)
    {
        if (_artworkBytes == null || _artworkBytes.Length <= 64) return null;
        using var mem = new InMemoryRandomAccessStream();
        await mem.WriteAsync(_artworkBytes.AsBuffer());
        mem.Seek(0);
        return await CanvasBitmap.LoadAsync(device, mem);
    }

    private async Task CopyCardPngToClipboardAsync()
    {
        if (ExportStatusText != null) ExportStatusText.Text = "正在渲染超清卡片并复制到剪贴板...";
        _motionSession?.SetExportPaused(true);
        try
        {
            var rSpec = RatioSpecs[_ratioIdx];
            int w = rSpec.VideoW, h = rSpec.VideoH;
            var device = CanvasDevice.GetSharedDevice();
            var opt = BuildRenderOptions();
            using var target = new CanvasRenderTarget(device, w, h, 96f);
            using (var ds = target.CreateDrawingSession())
            {
                using var stillBmp = _motionSession?.CreateExportLoopFrameBitmap(device, _animTimeSec, _mp4DurSec);
                ShareCardStudioEngine.RenderLyricCard(
                    device, ds, w, h, _animTimeSec, _mp4DurSec,
                    _cachedCoverBmp, (ICanvasImage?)stillBmp ?? _motionSession?.GetLiveCanvasImage(), opt, isPreview: false);
            }
            var ras = new InMemoryRandomAccessStream();
            await target.SaveAsync(ras, CanvasBitmapFileFormat.Png);
            ras.Seek(0);
            var pkg = new DataPackage();
            pkg.SetBitmap(RandomAccessStreamReference.CreateFromStream(ras));
            Clipboard.SetContent(pkg);
            if (ExportStatusText != null) ExportStatusText.Text = $"已复制高清歌词卡 ({w}×{h}) 到系统剪贴板";
        }
        catch (Exception ex)
        {
            if (ExportStatusText != null) ExportStatusText.Text = $"复制失败：{ex.Message}";
        }
        finally
        {
            _motionSession?.SetExportPaused(false);
        }
    }

    private async Task Export4kCardAsync()
    {
        if (_isExporting) return;
        _isExporting = true;
        try
        {
            var rSpec = RatioSpecs[_ratioIdx];
            int outW = rSpec.ExportW, outH = rSpec.ExportH;
            string ratioTag = rSpec.Label.Split(' ')[0].Replace(':', 'x');
            string safeTitle = SanitizeFileName(_title);
            string suggested = $"AuraDisc_Lyric4K_{safeTitle}_{ratioTag}_{DateTime.Now:yyyyMMdd_HHmmss}.png";

            string? outPath = await ShareCardStudioEngine.PickSaveFilePathAsync(
                suggested, "PNG 无损图片", ".png", Windows.Storage.Pickers.PickerLocationId.PicturesLibrary);
            if (string.IsNullOrWhiteSpace(outPath))
            {
                if (ExportStatusText != null) ExportStatusText.Text = "已取消导出。";
                return;
            }

            if (ExportStatusText != null) ExportStatusText.Text = "正在渲染 4K 印刷级无损 PNG 海报...";
            _motionSession?.SetExportPaused(true);
            var device = CanvasDevice.GetSharedDevice();
            using var coverBmp = await LoadWin2dCoverAsync(device);
            var opt = BuildRenderOptions();

            using var target = new CanvasRenderTarget(device, outW, outH, 96f);
            using (var ds = target.CreateDrawingSession())
            {
                using var stillBmp = _motionSession?.CreateExportLoopFrameBitmap(device, _animTimeSec, _mp4DurSec);
                ShareCardStudioEngine.RenderLyricCard(
                    device, ds, outW, outH, _animTimeSec, _mp4DurSec,
                    coverBmp, (ICanvasImage?)stillBmp, opt, isPreview: false);
            }
            using var fs = File.Open(outPath, FileMode.Create, FileAccess.ReadWrite);
            await target.SaveAsync(fs.AsRandomAccessStream(), CanvasBitmapFileFormat.Png);
            if (ExportStatusText != null) ExportStatusText.Text = $"已导出 4K 海报：{outPath}";
        }
        catch (Exception ex)
        {
            if (ExportStatusText != null) ExportStatusText.Text = $"导出失败：{ex.Message}";
        }
        finally
        {
            _motionSession?.SetExportPaused(false);
            _isExporting = false;
        }
    }

    private async Task ExportLiveVideoMp4Async()
    {
        if (_isExporting) return;
        if (!BackgroundExportService.TryBegin("正在准备导出歌词视频..."))
        {
            if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = "当前已有后台导出任务进行中，请稍候...";
            return;
        }
        _isExporting = true;
        MotionCoverStreamSession? capturedMotion = null;
        try
        {
            var rSpec = RatioSpecs[_ratioIdx];
            int outW = rSpec.VideoW, outH = rSpec.VideoH;
            int dur = _mp4DurSec;
            var opt = BuildRenderOptions();
            string safeTitle = SanitizeFileName(_title);
            string suggested = $"AuraDisc_LyricLive_{safeTitle}_{dur}s_60fps_{DateTime.Now:yyyyMMdd_HHmmss}.mp4";

            string? chosenPath = await ShareCardStudioEngine.PickSaveFilePathAsync(
                suggested, "MP4 高清视频", ".mp4", Windows.Storage.Pickers.PickerLocationId.VideosLibrary);
            if (string.IsNullOrWhiteSpace(chosenPath))
            {
                BackgroundExportService.CancelBeforeStart();
                if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = "已取消导出。";
                return;
            }

            var device = CanvasDevice.GetSharedDevice();
            using var coverBmp = await LoadWin2dCoverAsync(device);

            capturedMotion = opt.CoverMode == ShareCoverSourceMode.MotionStreamPreferred ? _motionSession : null;
            string outPath = await ShareCardStudioEngine.ExportPhaseLockedMp4Async(
                outW, outH, dur, $"AuraDisc_LyricLive_{safeTitle}",
                coverBmp, capturedMotion,
                (dev, ds, t, loopDur, frameImg) =>
                {
                    ICanvasImage? liveImg = opt.CoverMode == ShareCoverSourceMode.MotionStreamPreferred ? frameImg : null;
                    ShareCardStudioEngine.RenderLyricCard(dev, ds, outW, outH, t, loopDur, frameImg as CanvasBitmap, liveImg, opt, isPreview: false);
                },
                msg =>
                {
                    BackgroundExportService.ReportProgress(msg);
                    if (!_isUnloaded)
                    {
                        DispatcherQueue?.TryEnqueue(() =>
                        {
                            if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = msg;
                        });
                    }
                },
                explicitOutPath: chosenPath);

            BackgroundExportService.CompleteSuccess($"已导出 {dur}s 歌词视频 · 点击定位文件", outPath);
            if (!_isUnloaded)
            {
                DispatcherQueue?.TryEnqueue(() =>
                {
                    if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = $"已导出 {dur}s · 60fps 实况 MP4：{outPath}";
                });
            }
        }
        catch (Exception ex)
        {
            BackgroundExportService.CompleteError($"MP4 导出失败：{ex.Message}");
            if (!_isUnloaded)
            {
                DispatcherQueue?.TryEnqueue(() =>
                {
                    if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = $"MP4 导出失败：{ex.Message}";
                });
            }
        }
        finally
        {
            _isExporting = false;
            if (_disposeAfterExport)
            {
                _motionSession?.Dispose();
                _motionSession = null;
                _cachedCoverBmp?.Dispose();
                _cachedCoverBmp = null;
            }
            else
            {
                _motionSession?.SetExportPaused(false);
            }
        }
    }

    private async Task ExportLivePhotoAsync(ShareCardStudioEngine.LivePhotoExportFormat format)
    {
        if (_isExporting) return;
        string fmtLabel = format == ShareCardStudioEngine.LivePhotoExportFormat.IosMov ? "iOS 实况 (MOV)" : "安卓实况 (JPG)";
        if (!BackgroundExportService.TryBegin($"正在准备导出 {fmtLabel}..."))
        {
            if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = "当前已有后台导出任务进行中，请稍候...";
            return;
        }
        _isExporting = true;
        try
        {
            var rSpec = RatioSpecs[_ratioIdx];
            int outW = rSpec.VideoW, outH = rSpec.VideoH;
            int dur = _mp4DurSec;
            var opt = BuildRenderOptions();
            string safeTitle = SanitizeFileName(_title);
            string ext = format == ShareCardStudioEngine.LivePhotoExportFormat.IosMov ? ".mov" : ".jpg";
            string suggested = $"AuraDisc_LyricLivePhoto_{safeTitle}_{DateTime.Now:yyyyMMdd_HHmmss}{ext}";

            string? chosenPath = await ShareCardStudioEngine.PickSaveFilePathAsync(
                suggested, fmtLabel, ext, Windows.Storage.Pickers.PickerLocationId.PicturesLibrary);
            if (string.IsNullOrWhiteSpace(chosenPath))
            {
                BackgroundExportService.CancelBeforeStart();
                if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = "已取消导出。";
                return;
            }

            var device = CanvasDevice.GetSharedDevice();
            using var coverBmp = await LoadWin2dCoverAsync(device);
            MotionCoverStreamSession? activeMotion = opt.CoverMode == ShareCoverSourceMode.MotionStreamPreferred ? _motionSession : null;

            string outPath = await ShareCardStudioEngine.ExportLivePhotoByFormatAsync(
                format,
                outW, outH, outW, outH, _animTimeSec, dur, $"AuraDisc_LyricLP_{safeTitle}", chosenPath,
                coverBmp, activeMotion,
                (dev, ds, t, loopDur, frameImg) =>
                {
                    ICanvasImage? liveImg = opt.CoverMode == ShareCoverSourceMode.MotionStreamPreferred ? frameImg : null;
                    ShareCardStudioEngine.RenderLyricCard(dev, ds, outW, outH, t, loopDur, frameImg as CanvasBitmap, liveImg, opt, isPreview: false);
                },
                (dev, ds, t, loopDur, frameImg) =>
                {
                    ICanvasImage? liveImg = opt.CoverMode == ShareCoverSourceMode.MotionStreamPreferred ? frameImg : null;
                    ShareCardStudioEngine.RenderLyricCard(dev, ds, outW, outH, t, loopDur, frameImg as CanvasBitmap, liveImg, opt, isPreview: false);
                },
                msg =>
                {
                    BackgroundExportService.ReportProgress(msg);
                    if (!_isUnloaded)
                    {
                        DispatcherQueue?.TryEnqueue(() =>
                        {
                            if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = msg;
                        });
                    }
                });

            BackgroundExportService.CompleteSuccess($"{fmtLabel} 已导出 · 点击定位文件", outPath);
            if (!_isUnloaded)
            {
                DispatcherQueue?.TryEnqueue(() =>
                {
                    if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = $"已导出 {fmtLabel}：{outPath}";
                });
            }
        }
        catch (Exception ex)
        {
            BackgroundExportService.CompleteError($"{fmtLabel} 导出失败：{ex.Message}");
            if (!_isUnloaded)
            {
                DispatcherQueue?.TryEnqueue(() =>
                {
                    if (!_isUnloaded && ExportStatusText != null) ExportStatusText.Text = $"{fmtLabel} 导出失败：{ex.Message}";
                });
            }
        }
        finally
        {
            _isExporting = false;
            if (_disposeAfterExport)
            {
                _motionSession?.Dispose();
                _motionSession = null;
                _cachedCoverBmp?.Dispose();
                _cachedCoverBmp = null;
            }
            else
            {
                _motionSession?.SetExportPaused(false);
            }
        }
    }

    private static string SanitizeFileName(string raw)
    {
        string s = string.Concat((raw ?? "AuraDisc").Select(c => System.IO.Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim();
        return string.IsNullOrWhiteSpace(s) ? "Spinora" : (s.Length > 28 ? s[..28] : s);
    }

    // =========================================================================
    // LYRIC LINE PICKER & LIQUID GLASS POPOVER MENU
    // =========================================================================

    private void InitializeLinePickerState()
    {
        var rawLines = _allLyricLines.Count > 0
            ? _allLyricLines
            : _originalLyrics.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

        _sourceLyricLines = rawLines
            .Select(l => l.Trim())
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .ToList();

        if (_sourceLyricLines.Count == 0)
        {
            _sourceLyricLines.Add("在音乐流动的缝隙里，与此刻重逢");
        }

        _selectedLineIndices.Clear();
        var origSet = new HashSet<string>(
            _originalLyrics.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < _sourceLyricLines.Count; i++)
        {
            if (origSet.Contains(_sourceLyricLines[i])) _selectedLineIndices.Add(i);
        }
        if (_selectedLineIndices.Count == 0)
        {
            int take = Math.Min(3, _sourceLyricLines.Count);
            for (int i = 0; i < take; i++) _selectedLineIndices.Add(i);
        }

        BuildLyricLinePickerRows();
        SyncSelectedLinesToTextBox();
    }

    private void BuildLyricLinePickerRows()
    {
        if (_lyricLinesListPanel == null) return;
        _lyricLinesListPanel.Children.Clear();
        _lineRowControls.Clear();

        for (int i = 0; i < _sourceLyricLines.Count; i++)
        {
            int idx = i;
            var checkMark = new TextBlock
            {
                Text = "✓",
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            var badge = new Border
            {
                Width = 17,
                Height = 17,
                CornerRadius = new CornerRadius(8.5),
                BorderThickness = new Thickness(1.2),
                VerticalAlignment = VerticalAlignment.Center,
                Child = checkMark,
            };
            var lineText = new TextBlock
            {
                Text = _sourceLyricLines[idx],
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var rowGrid = new Grid { ColumnSpacing = 9 };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(badge, 0);
            Grid.SetColumn(lineText, 1);
            rowGrid.Children.Add(badge);
            rowGrid.Children.Add(lineText);

            var btn = new Button
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(10, 6, 10, 6),
                CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(1),
                Content = rowGrid,
            };
            btn.Click += (_, _) =>
            {
                if (!_selectedLineIndices.Remove(idx)) _selectedLineIndices.Add(idx);
                UpdateLineRowVisual(idx);
                SyncSelectedLinesToTextBox();
            };

            _lineRowControls.Add((btn, badge, checkMark, lineText));
            _lyricLinesListPanel.Children.Add(btn);
            UpdateLineRowVisual(idx);
        }
    }

    private void UpdateLineRowVisual(int idx)
    {
        if (idx < 0 || idx >= _lineRowControls.Count) return;
        bool sel = _selectedLineIndices.Contains(idx);
        var (btn, badge, checkMark, lineText) = _lineRowControls[idx];

        btn.Background = new SolidColorBrush(sel ? Color.FromArgb(52, 255, 255, 255) : Color.FromArgb(16, 255, 255, 255));
        btn.BorderBrush = new SolidColorBrush(sel ? Color.FromArgb(196, 255, 255, 255) : Color.FromArgb(34, 255, 255, 255));
        badge.Background = new SolidColorBrush(sel ? Color.FromArgb(72, 255, 255, 255) : Color.FromArgb(14, 255, 255, 255));
        badge.BorderBrush = new SolidColorBrush(sel ? Color.FromArgb(245, 255, 255, 255) : Color.FromArgb(95, 255, 255, 255));
        checkMark.Opacity = sel ? 1.0 : 0.0;
        lineText.Foreground = new SolidColorBrush(sel ? Colors.White : Color.FromArgb(204, 255, 255, 255));
        lineText.FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private void UpdateAllLineRowVisuals()
    {
        for (int i = 0; i < _lineRowControls.Count; i++) UpdateLineRowVisual(i);
    }

    private void SyncSelectedLinesToTextBox()
    {
        if (_txtSelectedLineCount != null) _txtSelectedLineCount.Text = $"已选 {_selectedLineIndices.Count} 句";
        string joined = _selectedLineIndices.Count > 0
            ? string.Join('\n', _selectedLineIndices.Select(i => _sourceLyricLines[i]))
            : string.Empty;

        if (SelectedLyricsBox != null)
        {
            _suppressTextSync = true;
            try { SelectedLyricsBox.Text = joined; }
            finally { _suppressTextSync = false; }
        }
        RenderLivePreviewNow();
    }

    private void SwitchLyricsEditorMode(bool linePicker)
    {
        _linePickerMode = linePicker;
        if (_lyricLinePickerHost != null) _lyricLinePickerHost.Visibility = linePicker ? Visibility.Visible : Visibility.Collapsed;
        if (_manualEditGlassHost != null) _manualEditGlassHost.Visibility = linePicker ? Visibility.Collapsed : Visibility.Visible;

        var activeBg = new SolidColorBrush(Color.FromArgb(56, 255, 255, 255));
        var idleBg = new SolidColorBrush(Colors.Transparent);
        var activeFg = new SolidColorBrush(Colors.White);
        var idleFg = new SolidColorBrush(Color.FromArgb(204, 255, 255, 255));

        if (_btnModeLinePicker != null)
        {
            _btnModeLinePicker.Background = linePicker ? activeBg : idleBg;
            _btnModeLinePicker.Foreground = linePicker ? activeFg : idleFg;
            _btnModeLinePicker.FontWeight = linePicker ? FontWeights.SemiBold : FontWeights.Normal;
        }
        if (_btnModeManualEdit != null)
        {
            _btnModeManualEdit.Background = !linePicker ? activeBg : idleBg;
            _btnModeManualEdit.Foreground = !linePicker ? activeFg : idleFg;
            _btnModeManualEdit.FontWeight = !linePicker ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private int _highlightCycleIdx;

    private static bool IsCreditOrMetaLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line)) return true;
        string s = line.Trim();
        if (s.Length <= 1) return true;
        string[] prefixes =
        {
            "作词", "作曲", "编曲", "制作", "混音", "母带", "录音", "吉他", "贝斯", "键盘",
            "和声", "监制", "出品", "统筹", "发行", "词：", "曲：", "词:", "曲:", "OP", "SP",
            "第一小提琴", "第二小提琴", "中提琴", "大提琴", "二胡", "制作协力"
        };
        foreach (string p in prefixes)
        {
            if (s.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private void PickHighlightLyrics()
    {
        if (_sourceLyricLines.Count == 0) return;

        // Count normalized line occurrences to detect chorus/hook repetitions
        var freq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in _sourceLyricLines)
        {
            string k = l.Trim();
            if (!IsCreditOrMetaLine(k)) freq[k] = freq.GetValueOrDefault(k) + 1;
        }

        int n = _sourceLyricLines.Count;
        int take = Math.Min(3, n);
        var scored = new List<(int Start, double Score)>();

        for (int i = 0; i <= n - take; i++)
        {
            double score = 0;
            bool hasMeta = false;
            for (int j = 0; j < take; j++)
            {
                string line = _sourceLyricLines[i + j].Trim();
                if (IsCreditOrMetaLine(line))
                {
                    hasMeta = true;
                    score -= 40;
                    continue;
                }
                int count = freq.GetValueOrDefault(line, 1);
                score += (count >= 2 ? 25.0 * Math.Min(count, 4) : 4.0);
                // Ideal expressive length (6..28 chars for CJK, 14..56 for Latin)
                int len = line.Length;
                if (len is >= 6 and <= 48) score += 12.0;
                else if (len < 4) score -= 8.0;
            }
            // Prefer chorus/bridge sweet spot (25%..75% of song)
            double posRatio = n > 1 ? i / (double)(n - 1) : 0.5;
            if (posRatio is >= 0.22 and <= 0.78) score += 10.0;
            if (!hasMeta) score += 15.0;
            scored.Add((i, score));
        }

        var topAnchors = scored.OrderByDescending(x => x.Score).Select(x => x.Start).Distinct().Take(3).ToList();
        int start = topAnchors.Count > 0 ? topAnchors[_highlightCycleIdx % topAnchors.Count] : 0;
        _highlightCycleIdx++;

        _selectedLineIndices.Clear();
        for (int i = start; i < start + take; i++) _selectedLineIndices.Add(i);
        UpdateAllLineRowVisuals();
        SyncSelectedLinesToTextBox();
    }

    private void SelectAllLyricLines()
    {
        _selectedLineIndices.Clear();
        for (int i = 0; i < _sourceLyricLines.Count; i++) _selectedLineIndices.Add(i);
        UpdateAllLineRowVisuals();
        SyncSelectedLinesToTextBox();
    }

    private void ClearOrResetLyricLines()
    {
        if (_selectedLineIndices.Count > 0 || !string.IsNullOrWhiteSpace(SelectedLyricsBox?.Text))
        {
            _selectedLineIndices.Clear();
            UpdateAllLineRowVisuals();
            SyncSelectedLinesToTextBox();
        }
        else
        {
            InitializeLinePickerState();
        }
    }

    private void OpenDropdownMenu(
        string menuKey,
        FrameworkElement anchor,
        List<MenuOption> options,
        int activeIdx,
        Action<int> onPick,
        double customMinWidth = 132)
    {
        if (DropdownOverlayHost == null || DropdownMenuCard == null || DropdownMenuItemsPanel == null) return;

        _openMenuKey = menuKey;
        DropdownMenuItemsPanel.Children.Clear();

        foreach (var opt in options)
        {
            bool isSelected = opt.Index == activeIdx;
            var centerStack = new StackPanel
            {
                Spacing = 2,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var titleRow = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 7,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            var lbl = new TextBlock
            {
                Text = opt.Label,
                FontSize = !string.IsNullOrEmpty(opt.FontPreview) ? 13.0 : 12.5,
                FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = new SolidColorBrush(opt.SwatchColor ?? Colors.White),
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            if (!string.IsNullOrEmpty(opt.FontPreview))
            {
                try { lbl.FontFamily = new FontFamily(opt.FontPreview); } catch { }
            }
            titleRow.Children.Add(lbl);
            centerStack.Children.Add(titleRow);

            int capturedIdx = opt.Index;
            var itemBtn = new Button
            {
                Content = centerStack,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Height = 30,
                Padding = new Thickness(10, 0, 10, 0),
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(isSelected ? Color.FromArgb(72, 255, 255, 255) : Colors.Transparent),
                Foreground = new SolidColorBrush(opt.SwatchColor ?? Colors.White),
            };
            itemBtn.Click += (_, _) => onPick(capturedIdx);
            DropdownMenuItemsPanel.Children.Add(itemBtn);
        }

        UIElement coordRoot = (UIElement?)LyricsStudioRoot ?? DropdownOverlayHost;
        double hostW = Math.Max(320.0, LyricsStudioRoot?.ActualWidth ?? 960.0);
        double hostH = Math.Max(300.0, LyricsStudioRoot?.ActualHeight ?? 540.0);
        Point pt = anchor.TransformToVisual(coordRoot).TransformPoint(new Point(0, 0));

        // Ultra-tight dropdown width strictly fitted to label width + clean margin (zero wasted space!)
        static double EstimateLabelPx(string s)
        {
            double px = 0;
            foreach (char c in s) px += c >= 0x2E80 ? 13.5 : 8.0;
            return px;
        }
        double maxLblPx = options.Count > 0 ? options.Max(o => EstimateLabelPx(o.Label)) : 48.0;
        double menuW = Math.Clamp(maxLblPx + 34.0, 74.0, Math.Max(164.0, customMinWidth));
        double rowH = 32.0;
        double estMenuH = Math.Min(300.0, options.Count * rowH + 14.0);

        double spaceBelow = hostH - (pt.Y + anchor.ActualHeight + 6.0);
        double top = (spaceBelow >= estMenuH || spaceBelow >= pt.Y)
            ? (pt.Y + anchor.ActualHeight + 6.0)
            : Math.Max(4.0, pt.Y - estMenuH - 6.0);
        double centeredLeft = pt.X + (anchor.ActualWidth - menuW) * 0.5;
        double left = Math.Clamp(centeredLeft, 4.0, Math.Max(4.0, hostW - menuW - 4.0));

        DropdownMenuCard.Width = menuW;
        DropdownMenuCard.Margin = new Thickness(left, top, 0, 0);
        DropdownOverlayHost.Visibility = Visibility.Visible;
        DropdownMenuCard.NotifyContentChanged();
        bool popFromBottom = !(spaceBelow >= estMenuH || spaceBelow >= pt.Y);
        AtriumMotion.AnimatePopOpen(DropdownMenuCard, 0.5f, popFromBottom ? 1.0f : 0.0f);
        if (menuKey == "fx")
        {
            RefreshFxSubPageCascade();
        }
        else if (menuKey == "theme")
        {
            RefreshThemeSubPageCascade();
        }
        else if (menuKey == "size")
        {
            RefreshSizeSubPageCascade();
        }
        else if (FxSubPageCard != null)
        {
            FxSubPageCard.Visibility = Visibility.Collapsed;
        }
    }

    private void RefreshSizeSubPageCascade()
    {
        if (FxSubPageCard == null || FxSubPagePanel == null || DropdownMenuCard == null) return;
        FxSubPagePanel.Children.Clear();

        FxSubPagePanel.Children.Add(new TextBlock
        {
            Text = "自由字号微调",
            FontSize = 13.5,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Colors.White),
            Margin = new Thickness(2, 0, 2, 4),
        });

        var valRow = new Grid();
        valRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        valRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        valRow.Children.Add(new TextBlock
        {
            Text = "字号比例",
            FontSize = 13.0,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Colors.White),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var pctTxt = new TextBlock
        {
            Text = $"{Math.Round(_customFontScale * 100)}%",
            FontSize = 13.0,
            FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Colors.White),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(pctTxt, 1);
        valRow.Children.Add(pctTxt);
        FxSubPagePanel.Children.Add(valRow);

        var slider = new Slider
        {
            Minimum = 60,
            Maximum = 190,
            Value = Math.Clamp(Math.Round(_customFontScale * 100), 60, 190),
            StepFrequency = 2,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        slider.Resources["SliderTrackValueFill"] = new SolidColorBrush(Color.FromArgb(235, 255, 255, 255));
        slider.Resources["SliderTrackValueFillPointerOver"] = new SolidColorBrush(Colors.White);
        slider.Resources["SliderTrackFill"] = new SolidColorBrush(Color.FromArgb(56, 255, 255, 255));
        slider.Resources["SliderThumbBackground"] = new SolidColorBrush(Color.FromArgb(245, 255, 255, 255));
        slider.ValueChanged += (_, args) =>
        {
            _customFontScale = Math.Clamp(args.NewValue / 100.0, 0.60, 1.90);
            pctTxt.Text = $"{Math.Round(args.NewValue)}%";
            if (TxtDropSize != null) TxtDropSize.Text = $"{Math.Round(args.NewValue)}%";
            RenderLivePreviewNow();
        };
        var sliderGlass = new LiquidGlassControl
        {
            DisableAutoSafePadding = true,
            Padding = new Thickness(12, 4, 12, 4),
            Height = 36,
            InsetDipOverride = 4,
            GlassCornerRadius = 18,
            BlurAmount = 2.0,
            RefThickness = 15,
            TintOpacity = 0.16,
        };
        sliderGlass.Children.Add(slider);
        FxSubPagePanel.Children.Add(sliderGlass);

        PositionAndShowSubPageCard();
    }

    private void RefreshFxSubPageCascade()
    {
        if (FxSubPageCard == null || FxSubPagePanel == null || DropdownMenuCard == null) return;
        if (!ShareCardStudioEngine.HasFxSubPage(_fxIdx))
        {
            FxSubPageCard.Visibility = Visibility.Collapsed;
            return;
        }

        ShareCardStudioEngine.PopulateFxSubPagePanel(FxSubPagePanel, _fxIdx, _fxParams, UpdateControlsAndPreview);
        PositionAndShowSubPageCard();
    }

    private void RefreshThemeSubPageCascade()
    {
        if (FxSubPageCard == null || FxSubPagePanel == null || DropdownMenuCard == null) return;
        if (!ExtendedThemesEngine.HasThemeSubPage(_themeIdx))
        {
            FxSubPageCard.Visibility = Visibility.Collapsed;
            return;
        }

        ExtendedThemesEngine.PopulateThemeSubPagePanel(FxSubPagePanel, _themeIdx, _themeParams, UpdateControlsAndPreview);
        PositionAndShowSubPageCard();
    }

    private void PositionAndShowSubPageCard()
    {
        if (FxSubPageCard == null || DropdownMenuCard == null) return;
        double hostW = Math.Max(320.0, LyricsStudioRoot?.ActualWidth ?? 960.0);
        double hostH = Math.Max(300.0, LyricsStudioRoot?.ActualHeight ?? 540.0);
        var m = DropdownMenuCard.Margin;
        double subW = 272.0;
        double rightX = m.Left + DropdownMenuCard.Width + 10.0;
        double subLeft = (rightX + subW <= hostW - 6.0) ? rightX : Math.Max(6.0, m.Left - subW - 10.0);
        double subTop = Math.Clamp(m.Top, 6.0, Math.Max(6.0, hostH - 320.0));
        FxSubPageCard.Margin = new Thickness(subLeft, subTop, 0, 0);
        FxSubPageCard.Visibility = Visibility.Visible;
        FxSubPageCard.NotifyContentChanged();
        AtriumMotion.AnimatePopOpen(FxSubPageCard, 0.0f, 0.2f);
    }

    private void CloseDropdown()
    {
        _openMenuKey = null;
        if (FxSubPageCard != null) FxSubPageCard.Visibility = Visibility.Collapsed;
        if (DropdownOverlayHost != null) DropdownOverlayHost.Visibility = Visibility.Collapsed;
    }
}
