using System;

namespace SpinoraNative;

/// <summary>
/// Coordinates long-running Video / Live Photo exports independently of Share Dialog lifetime,
/// so closing LyricsShareDialog or SongShareDialog never interrupts an active export.
/// </summary>
internal static class BackgroundExportService
{
    public static volatile bool IsBusy;
    public static string? LastOutputPath { get; private set; }

    /// <summary>
    /// Fired whenever background export state changes:
    /// (isBusy, isSuccess, isError, message, outputFilePath)
    /// </summary>
    public static event Action<bool, bool, bool, string, string?>? StateChanged;

    public static bool TryBegin(string startMessage)
    {
        if (IsBusy) return false;
        IsBusy = true;
        LastOutputPath = null;
        StateChanged?.Invoke(true, false, false, startMessage, null);
        return true;
    }

    public static void ReportProgress(string message)
    {
        if (!IsBusy) return;
        StateChanged?.Invoke(true, false, false, message, null);
    }

    public static void CompleteSuccess(string message, string? outputPath)
    {
        IsBusy = false;
        LastOutputPath = outputPath;
        StateChanged?.Invoke(false, true, false, message, outputPath);
    }

    public static void CompleteError(string message)
    {
        IsBusy = false;
        StateChanged?.Invoke(false, false, true, message, null);
    }

    public static void CancelBeforeStart()
    {
        IsBusy = false;
        StateChanged?.Invoke(false, false, false, "", null);
    }
}
