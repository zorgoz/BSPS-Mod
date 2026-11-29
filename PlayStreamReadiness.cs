using System;

namespace PlayStream
{
    internal enum PlayStreamContinuation
    {
        Stay,
        WaitForSelection,
        LaunchNext
    }

    internal static class PlayStreamReadiness
    {
        internal static bool ButtonsEnabled(int displayedSongCount, bool streamActive)
        {
            return displayedSongCount > 0 && !streamActive;
        }

        internal static PlayStreamContinuation Continue(bool awaitingContinue, bool selectionControllerActive)
        {
            if (!awaitingContinue)
                return PlayStreamContinuation.Stay;
            return selectionControllerActive
                ? PlayStreamContinuation.LaunchNext
                : PlayStreamContinuation.WaitForSelection;
        }

        internal static PlayStreamContinuation SelectionControllerActivated(bool waitingForSelection)
        {
            return waitingForSelection
                ? PlayStreamContinuation.LaunchNext
                : PlayStreamContinuation.Stay;
        }

        internal static bool ShouldPollAfterContentChange(bool selecting, bool ownedAndReady)
        {
            return selecting && ownedAndReady;
        }

        internal static PlayStreamContinuation ResultsDismissed(bool waitingForTransition,
            bool selectionControllerActive)
        {
            if (!waitingForTransition)
                return PlayStreamContinuation.Stay;
            return selectionControllerActive
                ? PlayStreamContinuation.LaunchNext
                : PlayStreamContinuation.WaitForSelection;
        }

        internal static bool StopShouldCancel(bool streamActive)
        {
            return streamActive;
        }

        internal static bool StopFocusShouldBeRed(bool highlighted, bool pressed)
        {
            return highlighted || pressed;
        }

        internal static float ResultsButtonWidth(float availableWidth, float gap, int index)
        {
            var usableWidth = availableWidth - gap * 2f;
            return index == 1 ? usableWidth * 0.5f : usableWidth * 0.25f;
        }

        internal static float ResultsButtonLeft(float rowLeft, float availableWidth, float gap, int index)
        {
            var left = rowLeft;
            for (var preceding = 0; preceding < index; preceding++)
                left += ResultsButtonWidth(availableWidth, gap, preceding) + gap;
            return left;
        }

        internal static bool ResultsButtonRowFillsBounds(float rowLeft, float rowRight, float gap)
        {
            var availableWidth = rowRight - rowLeft;
            var calculatedRight = ResultsButtonLeft(rowLeft, availableWidth, gap, 2) +
                ResultsButtonWidth(availableWidth, gap, 2);
            return Math.Abs(calculatedRight - rowRight) < 0.001f;
        }

        internal static string ContinueProgressLabel(int completedSongs, int total)
        {
            if (total <= 0)
                return "Continue";
            var next = Math.Max(1, Math.Min(total, completedSongs + 1));
            return $"Continue: {next}/{total}";
        }
    }
}
