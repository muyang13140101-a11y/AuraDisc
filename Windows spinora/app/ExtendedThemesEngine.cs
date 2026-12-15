using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using System;
using System.Numerics;
using Windows.Foundation;
using Windows.UI;

namespace SpinoraNative;

public static class ExtendedThemesEngine
{
    public static bool HasThemeSubPage(int themeIndex) => themeIndex >= 2 && themeIndex < 24;

    public static void PopulateThemeSubPagePanel(
        Microsoft.UI.Xaml.Controls.StackPanel panel,
        int themeIndex,
        ThemeParams tp,
        Action onChanged)
    {
        panel.Children.Clear();
        if (themeIndex < 0 || themeIndex >= ShareCardStudioEngine.LyricThemes.Length) return;

        string name = ShareCardStudioEngine.LyricThemes[themeIndex].Label;
        panel.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock
        {
            Text = $"{name} · 主题属性",
            FontSize = 12.5,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
            Margin = new Microsoft.UI.Xaml.Thickness(2, 0, 2, 4),
        });

        void AddRow(string label, string[] choices, Func<int> getter, Action<int> setter)
        {
            var row = new Microsoft.UI.Xaml.Controls.Grid { Margin = new Microsoft.UI.Xaml.Thickness(0, 1, 0, 1) };
            row.ColumnDefinitions.Add(new Microsoft.UI.Xaml.Controls.ColumnDefinition { Width = new Microsoft.UI.Xaml.GridLength(1, Microsoft.UI.Xaml.GridUnitType.Star) });
            row.ColumnDefinitions.Add(new Microsoft.UI.Xaml.Controls.ColumnDefinition { Width = Microsoft.UI.Xaml.GridLength.Auto });
            row.Children.Add(new Microsoft.UI.Xaml.Controls.TextBlock
            {
                Text = label,
                FontSize = 13.0,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
                VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Center,
            });
            var btn = new Microsoft.UI.Xaml.Controls.Button
            {
                Content = choices[Math.Clamp(getter(), 0, choices.Length - 1)],
                FontSize = 12.5,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Padding = new Microsoft.UI.Xaml.Thickness(11, 5, 11, 5),
                CornerRadius = new Microsoft.UI.Xaml.CornerRadius(12),
                BorderThickness = new Microsoft.UI.Xaml.Thickness(0),
                Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
                Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.White),
            };
            btn.Click += (_, _) =>
            {
                int next = (getter() + 1) % choices.Length;
                setter(next);
                btn.Content = choices[next];
                onChanged();
            };
            var glassPill = new LiquidGlassControl
            {
                DisableAutoSafePadding = true,
                Padding = new Microsoft.UI.Xaml.Thickness(0),
                GlassCornerRadius = 12,
                BlurAmount = 2.0,
                RefThickness = 14,
                TintOpacity = 0.16,
                InsetDipOverride = 3,
            };
            glassPill.Children.Add(btn);
            Microsoft.UI.Xaml.Controls.Grid.SetColumn(glassPill, 1);
            row.Children.Add(glassPill);
            panel.Children.Add(row);
        }

        AddRow("颜色提取属性", new[] { "封面主色", "提亮柔光", "深沉暗调", "暖调复古", "极简黑白" }, () => tp.ColorExtractMode, v => tp.ColorExtractMode = v);
        AddRow("卡片背景深浅", new[] { "浅色纸感", "均衡适中", "深色氛围" }, () => tp.BgTone, v => tp.BgTone = v);
        AddRow("实体装帧细节", new[] { "极简纯净", "均衡标准", "丰富装帧" }, () => tp.DecorRichness, v => tp.DecorRichness = v);
        AddRow("边框圆角曲率", new[] { "锐利直角", "柔和圆角", "苹果大圆角" }, () => tp.CornerStyle, v => tp.CornerStyle = v);
        AddRow("动态封面运镜", new[] { "标准流畅", "轻微呼吸", "静态锁定" }, () => tp.MotionFeel, v => tp.MotionFeel = v);
    }

    public static (Color Bg, Color Accent, Color Ink, Color Muted, float RadiusScale) ResolveThemeStyle(
        Color[] swatches, ThemeParams tp, bool defaultLightPaper, float minS)
    {
        Color rawPrimary = swatches.Length > 0 ? swatches[0] : Color.FromArgb(255, 34, 38, 48);
        Color rawAccent = swatches.Length > 1 ? swatches[1] : Color.FromArgb(255, 196, 181, 253);

        Color accent = tp.ColorExtractMode switch
        {
            1 => Lighten(rawAccent, 0.25f),
            2 => Darken(rawAccent, 0.55f),
            3 => Color.FromArgb(255, (byte)Math.Min(255, rawAccent.R + 28), (byte)Math.Clamp((int)rawAccent.G, 40, 210), (byte)Math.Max(20, rawAccent.B - 32)),
            4 => Color.FromArgb(255, 220, 220, 224),
            _ => rawAccent,
        };

        bool useLight = tp.BgTone == 0 || (tp.BgTone == 1 && defaultLightPaper);
        Color bg;
        if (tp.ColorExtractMode == 4)
        {
            bg = useLight ? Color.FromArgb(255, 244, 243, 240) : Color.FromArgb(255, 18, 19, 22);
        }
        else if (useLight)
        {
            bg = Color.FromArgb(255,
                (byte)Math.Clamp(228 + rawPrimary.R / 10, 225, 250),
                (byte)Math.Clamp(224 + rawPrimary.G / 10, 220, 248),
                (byte)Math.Clamp(216 + rawPrimary.B / 10, 212, 245));
        }
        else
        {
            bg = Darken(rawPrimary, tp.BgTone == 2 ? 0.16f : 0.24f);
        }

        Color ink = useLight ? Color.FromArgb(255, 24, 25, 28) : Color.FromArgb(255, 248, 246, 242);
        Color muted = useLight ? Color.FromArgb(165, 68, 66, 62) : Color.FromArgb(172, 226, 224, 218);
        float rad = tp.CornerStyle switch
        {
            0 => 0f,
            2 => minS * 0.036f,
            _ => minS * 0.016f,
        };
        return (bg, accent, ink, muted, rad);
    }

    /// <summary>
    /// Spinning Soft-Glow Melted-Cover CD Disc (replaces flat black vinyl with luminous melted album art disc).
    /// </summary>
    public static void DrawMeltedCoverCdDisc(
        CanvasDevice device,
        CanvasDrawingSession ds,
        Vector2 center,
        float radius,
        float angleRad,
        ICanvasImage? art,
        Rect? artRect,
        Color accent)
    {
        ds.FillCircle(center + new Vector2(0, radius * 0.04f), radius, Color.FromArgb(110, 0, 0, 0));

        using var clip = CanvasGeometry.CreateCircle(device, center, radius);
        using (ds.CreateLayer(1.0f, clip))
        {
            var prevXf = ds.Transform;
            ds.Transform = Matrix3x2.CreateRotation(angleRad, center) * prevXf;

            if (art != null && artRect is { } src)
            {
                using var blur = new GaussianBlurEffect
                {
                    Source = art,
                    BlurAmount = Math.Max(14f, radius * 0.18f),
                    BorderMode = EffectBorderMode.Hard,
                };
                ShareCardStudioEngine.DrawUniformToFill(ds, blur, src, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2), 1.0f);
            }
            else
            {
                ds.FillCircle(center, radius, Darken(accent, 0.55f));
            }

            // Soft holographic rainbow sweep across rotating CD surface
            using var holo = new CanvasLinearGradientBrush(device, new[]
            {
                new CanvasGradientStop(0.0f, Color.FromArgb(18, 255, 255, 255)),
                new CanvasGradientStop(0.38f, Color.FromArgb(62, 255, 255, 255)),
                new CanvasGradientStop(0.50f, Color.FromArgb(46, 175, 232, 255)),
                new CanvasGradientStop(0.65f, Color.FromArgb(42, 255, 195, 240)),
                new CanvasGradientStop(1.0f, Color.FromArgb(12, 255, 255, 255)),
            })
            {
                StartPoint = new Vector2(center.X - radius, center.Y - radius),
                EndPoint = new Vector2(center.X + radius, center.Y + radius),
            };
            ds.FillCircle(center, radius, holo);

            // Subtle CD track grooves
            for (int r = 1; r <= 3; r++)
            {
                ds.DrawCircle(center, radius * (0.45f + r * 0.15f), Color.FromArgb(35, 255, 255, 255), Math.Max(1f, radius * 0.006f));
            }
            ds.Transform = prevXf;
        }

        // Translucent acrylic center hub + spindle hole
        ds.DrawCircle(center, radius, Color.FromArgb(135, 255, 255, 255), Math.Max(1.2f, radius * 0.012f));
        ds.FillCircle(center, radius * 0.24f, Color.FromArgb(135, 245, 248, 255));
        ds.DrawCircle(center, radius * 0.24f, Color.FromArgb(190, 255, 255, 255), Math.Max(1f, radius * 0.01f));
        ds.FillCircle(center, radius * 0.095f, Color.FromArgb(220, 18, 20, 26));
    }

    public static Rect DrawExtendedTheme(
        int themeIdx,
        CanvasDevice device,
        CanvasDrawingSession ds,
        int outW,
        int outH,
        double phase,
        double omega,
        ICanvasImage? art,
        Rect? artRect,
        bool isLive,
        LyricCardRenderOptions opt,
        ref Color ink,
        ref Color muted,
        Color[] swatches,
        bool tall,
        bool wide)
    {
        float minS = Math.Min(outW, outH);
        bool defaultLight = themeIdx is 12 or 13 or 16 or 17 or 19 or 20 or 23;
        var (bg, accent, tInk, tMuted, rad) = ResolveThemeStyle(swatches, opt.ThemeParams, defaultLight, minS);
        if (opt.CustomTextColor == null)
        {
            ink = tInk;
            muted = tMuted;
        }
        double effOmega = opt.ThemeParams.MotionFeel == 2 ? 0.0 : (opt.ThemeParams.MotionFeel == 1 ? omega * 0.35 : omega);
        double effPhase = opt.ThemeParams.MotionFeel == 2 ? 0.0 : phase;

        float pad = minS * 0.068f;
        (Rect artBox, Rect textBox) SplitLayout()
        {
            if (wide)
            {
                float sq = Math.Min(outH - pad * 2f, outW * 0.42f);
                return (new Rect(pad, (outH - sq) * 0.5f, sq, sq),
                        new Rect(pad + sq + pad * 0.7f, pad, outW - pad * 2.7f - sq, outH - pad * 2f));
            }
            float wSq = Math.Min(outW - pad * 2f, outH * (tall ? 0.39f : 0.44f));
            return (new Rect((outW - wSq) * 0.5f, pad, wSq, wSq),
                    new Rect(pad, pad + wSq + pad * 0.55f, outW - pad * 2f, outH - pad * 2.55f - wSq));
        }

        var (aBox, tBox) = SplitLayout();

        // Helper: fuses PBR card surface material directly INTO the card background BEFORE covers, discs & text!
        void ApplyBaseMat() => ShareCardStudioEngine.ApplyCardBaseMaterial(
            device, ds, outW, outH, effPhase, opt.SurfaceFinish, opt.FxIndex == 10);

        switch (themeIdx)
        {
            case 12: // 牛皮纸信封
                ds.Clear(opt.ThemeParams.BgTone == 2 ? Darken(Color.FromArgb(255, 212, 184, 146), 0.32f) : Color.FromArgb(255, 212, 184, 146));
                ApplyBaseMat();
                if (opt.CustomTextColor == null && opt.ThemeParams.BgTone != 2) { ink = Color.FromArgb(255, 42, 32, 22); muted = Color.FromArgb(165, 92, 72, 50); }
                ds.DrawLine(0, 0, outW * 0.5f, outH * 0.24f, Color.FromArgb(65, 90, 62, 34), Math.Max(1.5f, minS * 0.0025f));
                ds.DrawLine(outW, 0, outW * 0.5f, outH * 0.24f, Color.FromArgb(65, 90, 62, 34), Math.Max(1.5f, minS * 0.0025f));
                ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.008f, effOmega, isLive, 52);
                if (opt.ThemeParams.DecorRichness > 0)
                {
                    Vector2 sealC = new((float)aBox.Right - minS * 0.02f, (float)aBox.Bottom - minS * 0.02f);
                    ds.FillCircle(sealC, minS * 0.036f, Color.FromArgb(235, 168, 36, 36));
                    ds.DrawCircle(sealC, minS * 0.026f, Color.FromArgb(165, 245, 200, 175), Math.Max(1f, minS * 0.002f));
                }
                break;

            case 13: // 复古拍立得 (无厚重外框，清透轻浮相片 + 极简手写落款)
                ds.Clear(bg);
                ApplyBaseMat();
                {
                    ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.008f, effOmega, isLive, 58);
                    float capH = minS * 0.055f;
                    ShareCardStudioEngine.DrawMonoText(ds, $"{opt.Title} — {opt.Artist}", new Rect(aBox.X, aBox.Bottom + minS * 0.018f, aBox.Width, capH), muted, minS * 0.020f);
                    if (!wide) tBox = new Rect(pad, aBox.Bottom + capH + pad * 0.45f, outW - pad * 2f, Math.Max(60.0, outH - aBox.Bottom - capH - pad * 1.1f));
                }
                break;

            case 14: // 老式磁带壳 (去黑底框，半透磨砂磁带轮廓 + 居中透明封面与双卷轴直接浮于材质卡片之上)
                ds.Clear(bg);
                ApplyBaseMat();
                {
                    Rect win = new(aBox.X, aBox.Y + aBox.Height * 0.16, aBox.Width, aBox.Height * 0.64);
                    ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, win, minS * 0.022f, effOmega, isLive, 64);
                    float reelR = (float)win.Height * 0.25f;
                    float ang = (float)(effPhase * Math.PI * 2.0);
                    for (int r = 0; r < 2; r++)
                    {
                        Vector2 rc = new((float)(win.X + win.Width * (r == 0 ? 0.28 : 0.72)), (float)(win.Y + win.Height * 0.5));
                        ds.FillCircle(rc, reelR, Color.FromArgb(180, 245, 246, 250));
                        ds.FillCircle(rc, reelR * 0.42f, Color.FromArgb(220, 22, 24, 30));
                        ds.DrawLine(rc.X + MathF.Cos(ang) * reelR * 0.78f, rc.Y + MathF.Sin(ang) * reelR * 0.78f, rc.X - MathF.Cos(ang) * reelR * 0.78f, rc.Y - MathF.Sin(ang) * reelR * 0.78f, Color.FromArgb(185, 40, 42, 48), 2f);
                    }
                }
                break;

            case 15: // 老电影胶卷
                ds.Clear(opt.ThemeParams.BgTone == 0 ? Lighten(bg, 0.05f) : Color.FromArgb(255, 16, 16, 18));
                ApplyBaseMat();
                if (opt.CustomTextColor == null && opt.ThemeParams.BgTone != 0) { ink = Color.FromArgb(255, 248, 244, 234); muted = Color.FromArgb(170, 212, 200, 178); }
                {
                    float stripW = minS * 0.048f;
                    for (float sy = minS * 0.02f; sy < outH; sy += minS * 0.055f)
                    {
                        ds.FillRoundedRectangle(new Rect(stripW * 0.24, sy, stripW * 0.48, minS * 0.030), 2f, 2f, Color.FromArgb(185, 236, 230, 218));
                        ds.FillRoundedRectangle(new Rect(outW - stripW * 0.72, sy, stripW * 0.48, minS * 0.030), 2f, 2f, Color.FromArgb(185, 236, 230, 218));
                    }
                    aBox = new Rect(aBox.X + stripW * 0.35f, aBox.Y, aBox.Width - stripW * 0.7f, aBox.Height);
                    ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + 4f, effOmega, isLive, 64);
                }
                break;

            case 16: // 博物馆展签 (去除死板外卡纸方框，悬浮原画 + 极简策展微标)
                ds.Clear(bg);
                ApplyBaseMat();
                {
                    ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.008f, effOmega, isLive, 62);
                    Rect plaque = new(tBox.X, outH - pad - minS * 0.055f, Math.Min(tBox.Width, minS * 0.44), minS * 0.042);
                    ShareCardStudioEngine.DrawMonoText(ds, $"EXHIBITION NO. {(opt.ThemeIndex + 1):00} · AURADISC ARCHIVE", plaque, muted, minS * 0.014f);
                    tBox = new Rect(tBox.X, tBox.Y, tBox.Width, tBox.Height - minS * 0.065f);
                }
                break;

            case 17: // 手账贴纸本
                ds.Clear(bg);
                ApplyBaseMat();
                for (float gx = pad; gx < outW - pad; gx += minS * 0.04f)
                    ds.DrawLine(gx, pad, gx, outH - pad, Color.FromArgb(20, ink.R, ink.G, ink.B), 1f);
                for (float gy = pad; gy < outH - pad; gy += minS * 0.04f)
                    ds.DrawLine(pad, gy, outW - pad, gy, Color.FromArgb(20, ink.R, ink.G, ink.B), 1f);
                ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + 6f, effOmega, isLive, 44);
                Color tape = Color.FromArgb(135, accent.R, accent.G, accent.B);
                ds.FillRectangle(new Rect(aBox.X - minS * 0.018f, aBox.Y - minS * 0.010f, minS * 0.075f, minS * 0.022f), tape);
                ds.FillRectangle(new Rect(aBox.Right - minS * 0.056f, aBox.Bottom - minS * 0.012f, minS * 0.075f, minS * 0.022f), tape);
                break;

            case 18: // 霓虹灯牌夜
                ds.Clear(Color.FromArgb(255, 10, 12, 18));
                ApplyBaseMat();
                if (opt.CustomTextColor == null) { ink = Color.FromArgb(255, 248, 252, 255); muted = Color.FromArgb(180, accent.R, accent.G, accent.B); }
                ds.DrawRoundedRectangle(new Rect(pad * 0.45, pad * 0.45, outW - pad * 0.9, outH - pad * 0.9), rad + 6, rad + 6, Color.FromArgb(62, accent.R, accent.G, accent.B), Math.Max(3.5f, minS * 0.010f));
                ds.DrawRoundedRectangle(new Rect(pad * 0.45, pad * 0.45, outW - pad * 0.9, outH - pad * 0.9), rad + 6, rad + 6, accent, Math.Max(1.2f, minS * 0.0025f));
                ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.012f, effOmega, isLive, 70);
                break;

            case 19: // 典藏明信片
                ds.Clear(bg);
                ApplyBaseMat();
                ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.01f, effOmega, isLive, 45);
                {
                    float stSz = minS * 0.068f;
                    Rect stamp = new(outW - pad - stSz, pad, stSz, stSz * 1.20);
                    ds.DrawRectangle(stamp, Color.FromArgb(125, accent.R, accent.G, accent.B), Math.Max(1.2f, minS * 0.002f));
                    ds.DrawCircle(new Vector2((float)stamp.X - stSz * 0.25f, (float)stamp.Y + stSz * 0.55f), stSz * 0.40f, Color.FromArgb(95, ink.R, ink.G, ink.B), 1.2f);
                }
                break;

            case 20: // 文艺书签卡
                ds.Clear(bg);
                ApplyBaseMat();
                {
                    Vector2 hole = new(outW * 0.5f, pad * 0.65f);
                    ds.DrawCircle(hole, minS * 0.016f, accent, Math.Max(1.8f, minS * 0.0035f));
                    ds.DrawLine(hole.X, hole.Y - minS * 0.018f, hole.X, 0, accent, Math.Max(2.5f, minS * 0.006f));
                    ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.012f, effOmega, isLive, 48);
                }
                break;

            case 21: // 黑胶试听台 (彻底抠出圆形旋转唱片直接浮于材质卡片之上，零黑色方框!)
                ds.Clear(bg);
                ApplyBaseMat();
                {
                    float discR = (float)Math.Min(aBox.Width, aBox.Height) * 0.49f;
                    Vector2 dc = new((float)(aBox.X + aBox.Width * 0.5), (float)(aBox.Y + aBox.Height * 0.5));
                    DrawMeltedCoverCdDisc(device, ds, dc, discR, (float)(effPhase * Math.PI * 2.0), art, artRect, accent);
                    Vector2 pivot = new(dc.X + discR * 0.92f, dc.Y - discR * 0.72f);
                    ds.FillCircle(pivot, discR * 0.095f, Color.FromArgb(215, 220, 224, 232));
                    ds.DrawLine(pivot, dc + new Vector2(discR * 0.34f, discR * 0.40f), Color.FromArgb(230, 232, 236, 244), Math.Max(2f, minS * 0.0055f));
                }
                break;

            case 22: // 数字终端屏
                ds.Clear(Color.FromArgb(255, 11, 14, 18));
                ApplyBaseMat();
                if (opt.CustomTextColor == null) { ink = Color.FromArgb(255, 168, 255, 198); muted = Color.FromArgb(165, 120, 210, 156); }
                ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.008f, effOmega, isLive, 42);
                break;

            default: // 23: 水彩晕染笺
                ds.Clear(bg);
                ApplyBaseMat();
                using (var wc = new CanvasRadialGradientBrush(device, Color.FromArgb(72, accent.R, accent.G, accent.B), Color.FromArgb(0, bg.R, bg.G, bg.B))
                {
                    Center = new Vector2(outW * 0.3f, outH * 0.3f),
                    RadiusX = minS * 0.75f,
                    RadiusY = minS * 0.75f,
                })
                {
                    ds.FillRectangle(0, 0, outW, outH, wc);
                }
                ShareCardStudioEngine.DrawFramedArtwork(device, ds, art, artRect, aBox, rad + minS * 0.014f, effOmega, isLive, 42);
                break;
        }

        // Single clean track masthead (fixed duplicate title bug!)
        if (themeIdx != 13)
        {
            float mastH = minS * 0.076f;
            ShareCardStudioEngine.DrawMinimalTrackMasthead(device, ds, new Rect(tBox.X, tBox.Y, tBox.Width, mastH), null, opt, ink, muted, isLive);
            return new Rect(tBox.X, tBox.Y + mastH + minS * 0.016f, tBox.Width, Math.Max(60f, tBox.Height - mastH - minS * 0.016f));
        }

        return new Rect(tBox.X, tBox.Y, tBox.Width, Math.Max(60f, tBox.Height));
    }

    private static Color Darken(Color c, float f) =>
        Color.FromArgb(255, (byte)(c.R * f), (byte)(c.G * f), (byte)(c.B * f));

    private static Color Lighten(Color c, float f) =>
        Color.FromArgb(255, (byte)(c.R + (255 - c.R) * f), (byte)(c.G + (255 - c.G) * f), (byte)(c.B + (255 - c.B) * f));
}
