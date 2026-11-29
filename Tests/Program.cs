using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using PlayStream;

internal static class Program
{
    private static int Main()
    {
        Check("non-empty list without a song selection enables both buttons",
            PlayStreamReadiness.ButtonsEnabled(3, false));
        Check("empty list disables the buttons",
            !PlayStreamReadiness.ButtonsEnabled(0, false));
        Check("active stream disables additional starts",
            !PlayStreamReadiness.ButtonsEnabled(3, true));
        Check("Continue starts the next selection when the controller is already active",
            PlayStreamReadiness.Continue(true, true) == PlayStreamContinuation.LaunchNext);
        Check("Continue waits when selection has not reactivated",
            PlayStreamReadiness.Continue(true, false) == PlayStreamContinuation.WaitForSelection);
        Check("selection reactivation resumes a deferred Continue",
            PlayStreamReadiness.SelectionControllerActivated(true) == PlayStreamContinuation.LaunchNext);
        Check("native OwnedAndReady drives the waiting selection",
            PlayStreamReadiness.ShouldPollAfterContentChange(true, true));
        Check("loading content does not start a song",
            !PlayStreamReadiness.ShouldPollAfterContentChange(true, false));
        Check("dismissal completion launches only after native flow completion",
            PlayStreamReadiness.ResultsDismissed(true, true) == PlayStreamContinuation.LaunchNext);
        Check("dismissal completion can still wait for selection activation",
            PlayStreamReadiness.ResultsDismissed(true, false) == PlayStreamContinuation.WaitForSelection);
        Check("Results Stop cancels an active stream before native Continue",
            PlayStreamReadiness.StopShouldCancel(true));
        Check("Results Stop does not alter inactive native results",
            !PlayStreamReadiness.StopShouldCancel(false));
        Check("Stop remains restart-like in its normal state",
            !PlayStreamReadiness.StopFocusShouldBeRed(false, false));
        Check("Stop becomes red while hovered or selected",
            PlayStreamReadiness.StopFocusShouldBeRed(true, false));
        Check("Stop remains red while pressed",
            PlayStreamReadiness.StopFocusShouldBeRed(false, true));
        const float rowWidth = 104f;
        const float gap = 2f;
        Check("Restart occupies one quarter of Results space",
            Math.Abs(PlayStreamReadiness.ResultsButtonWidth(rowWidth, gap, 0) - 25f) < 0.001f);
        Check("Continue occupies one half of Results space",
            Math.Abs(PlayStreamReadiness.ResultsButtonWidth(rowWidth, gap, 1) - 50f) < 0.001f);
        Check("Stop occupies one quarter of Results space",
            Math.Abs(PlayStreamReadiness.ResultsButtonWidth(rowWidth, gap, 2) - 25f) < 0.001f);
        Check("Stop occupies the rightmost Results slot",
            Math.Abs(PlayStreamReadiness.ResultsButtonLeft(10f, rowWidth, gap, 2) - 89f) < 0.001f);
        Check("three Results buttons fill the full status-bar width",
            PlayStreamReadiness.ResultsButtonRowFillsBounds(10f, 114f, gap));
        Check("first Results screen offers song 2",
            PlayStreamReadiness.ContinueProgressLabel(1, 10) == "Continue: 2/10");
        Check("later Results screen increments progress",
            PlayStreamReadiness.ContinueProgressLabel(4, 10) == "Continue: 5/10");
        Check("last Results screen clamps progress to total",
            PlayStreamReadiness.ContinueProgressLabel(10, 10) == "Continue: 10/10");
        Check("non-Continue states are unchanged",
            PlayStreamReadiness.Continue(false, true) == PlayStreamContinuation.Stay);
        Check("queue return with no initial song selection leaves controls usable",
            PlayStreamReadiness.ButtonsEnabled(3, false));
        CheckManifestSemVer();
        Console.WriteLine("PlayStream readiness regressions passed.");
        return 0;
    }

    private static void Check(string name, bool condition)
    {
        if (!condition)
            throw new InvalidOperationException(name);
    }

    private static void CheckManifestSemVer()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "manifest.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var version = document.RootElement.GetProperty("version").GetString();
        Check("manifest version has three required SemVer numeric components",
            Regex.IsMatch(version ?? string.Empty, @"^\d+\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$"));
    }
}
