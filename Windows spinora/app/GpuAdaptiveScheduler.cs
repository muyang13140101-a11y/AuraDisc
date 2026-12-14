using System;
using Microsoft.Win32;

namespace SpinoraNative;

internal enum GpuPerformanceTier
{
    HighPerformance,
    IntegratedBalanced,
}

/// <summary>
/// Hardware-adaptive GPU & DWM/MPO frame-pacing scheduler.
/// Preserves 100% of visual features (Liquid Glass refraction, dispersion, 3D stage, optical flare)
/// on all hardware while preventing Intel Iris Xe / iGPU Windows 11 MPO plane contention and flicker.
/// </summary>
internal static class GpuAdaptiveScheduler
{
    private static readonly Lazy<GpuProfile> Profile = new(DetectGpuProfile);

    public static GpuPerformanceTier Tier => Profile.Value.Tier;
    public static string GpuName => Profile.Value.Name;
    public static bool IsIntelIntegrated => Profile.Value.IsIntelIntegrated;

    public static volatile bool IsMainWindowMinimized;
    public static volatile bool IsMainWindowActive = true;

    public sealed record GpuProfile(GpuPerformanceTier Tier, string Name, bool IsIntelIntegrated);

    /// <summary>
    /// Minimum milliseconds between LiquidGlassControl SurfaceImageSource commits.
    /// Interactive hover/ripple/drag always gets responsive pacing; at-rest glass surfaces
    /// avoid redundant DWM MPO commits that cause Intel Iris Xe screen flicker.
    /// </summary>
    public static double GetGlassRenderIntervalMs(bool isDesktopDda, bool isInteractive)
    {
        if (Tier == GpuPerformanceTier.HighPerformance)
        {
            if (isInteractive) return 0.0;          // Full native VSync (60/120fps) during interaction
            if (isDesktopDda) return 16.0;          // Full 60fps desktop refraction on discrete GPU
            return IsMainWindowActive ? 32.0 : 64.0;
        }

        // Integrated GPU (Intel Iris Xe / UHD / AMD Vega iGPU):
        // MPO-safe aligned pacing — zero visual downgrade, zero DWM plane thrashing!
        if (isDesktopDda)
        {
            // Pace DXGI DuplicateOutput1 to smooth 30fps (or 24fps at rest) so Intel MPO never flickers
            return isInteractive ? 28.0 : 40.0;
        }
        if (isInteractive) return 22.0;             // ~45fps silky hover wave & press ripple
        return IsMainWindowActive ? 50.0 : 100.0;   // 20fps active / 10fps unfocused steady backdrop refraction
    }

    public static double GetAmbientWaveIntervalMs()
    {
        if (Tier == GpuPerformanceTier.HighPerformance)
            return IsMainWindowActive ? 32.0 : 66.0;
        return IsMainWindowActive ? 42.0 : 90.0;
    }

    public static float GetStageStepIntervalSec(bool isDragging)
    {
        if (Tier == GpuPerformanceTier.HighPerformance)
            return isDragging ? 0.016f : (IsMainWindowActive ? 0.032f : 0.055f);
        return isDragging ? 0.022f : (IsMainWindowActive ? 0.040f : 0.080f);
    }

    private static GpuProfile DetectGpuProfile()
    {
        try
        {
            using var baseKey = Registry.LocalMachine.OpenSubKey(
                @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (baseKey != null)
            {
                bool foundDiscrete = false;
                bool foundIntelIntegrated = false;
                string bestName = "Unknown GPU";

                foreach (string sub in baseKey.GetSubKeyNames())
                {
                    if (sub.Length != 4 || !char.IsDigit(sub[0])) continue;
                    using var devKey = baseKey.OpenSubKey(sub);
                    string desc = devKey?.GetValue("DriverDesc") as string ?? "";
                    if (string.IsNullOrWhiteSpace(desc)) continue;

                    string up = desc.ToUpperInvariant();
                    if (up.Contains("NVIDIA") || up.Contains("GEFORCE") || up.Contains("RTX") || up.Contains("GTX")
                        || up.Contains("RADEON RX") || up.Contains("RADEON PRO") || up.Contains("INTEL(R) ARC"))
                    {
                        foundDiscrete = true;
                        bestName = desc;
                    }
                    else if (up.Contains("INTEL") && (up.Contains("IRIS") || up.Contains("UHD") || up.Contains("HD GRAPHICS")))
                    {
                        foundIntelIntegrated = true;
                        if (!foundDiscrete) bestName = desc;
                    }
                    else if (!foundDiscrete && bestName == "Unknown GPU")
                    {
                        bestName = desc;
                    }
                }

                if (foundDiscrete)
                    return new GpuProfile(GpuPerformanceTier.HighPerformance, bestName, false);
                if (foundIntelIntegrated)
                    return new GpuProfile(GpuPerformanceTier.IntegratedBalanced, bestName, true);
                return new GpuProfile(GpuPerformanceTier.IntegratedBalanced, bestName, false);
            }
        }
        catch { }

        return new GpuProfile(GpuPerformanceTier.IntegratedBalanced, "Default GPU", false);
    }
}
