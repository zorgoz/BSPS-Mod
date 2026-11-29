using System;
using System.Threading;
using System.Threading.Tasks;
using HarmonyLib;
using HMUI;

namespace PlayStream
{
    [HarmonyPatch(typeof(SoloFreePlayFlowCoordinator), "SinglePlayerLevelSelectionFlowCoordinatorDidActivate")]
    internal static class SoloActivatedPatch
    {
        private static void Postfix(SoloFreePlayFlowCoordinator __instance)
        {
            PlayStreamRuntime.RunSafely("attach controls", () => PlayStreamRuntime.Activate(__instance));
        }
    }

    [HarmonyPatch(typeof(SoloFreePlayFlowCoordinator), "SinglePlayerLevelSelectionFlowCoordinatorDidDeactivate")]
    internal static class SoloDeactivatedPatch
    {
        private static void Postfix(SoloFreePlayFlowCoordinator __instance, bool removedFromHierarchy)
        {
            if (removedFromHierarchy)
                PlayStreamRuntime.Deactivate(__instance);
        }
    }

    [HarmonyPatch(typeof(LevelCollectionTableView), nameof(LevelCollectionTableView.SetData))]
    internal static class DisplayedSongListPatch
    {
        private static void Postfix(LevelCollectionTableView __instance)
        {
            PlayStreamRuntime.RunSafely("read displayed songs", () => PlayStreamRuntime.TableDataApplied(__instance));
        }

        [HarmonyPatch(typeof(LevelCollectionNavigationController), "DidActivate")]
        internal static class SongSelectionActivatedPatch
        {
            private static void Postfix(LevelCollectionNavigationController __instance)
            {
                PlayStreamRuntime.RunSafely("resume stream selection",
                    () => PlayStreamRuntime.SelectionControllerActivated(__instance));
            }
        }
    }

    [HarmonyPatch(typeof(ResultsViewController), "ContinueButtonPressed")]
    internal static class ResultsContinuePatch
    {
        private static void Postfix(ResultsViewController __instance)
        {
            PlayStreamRuntime.RunSafely("continue stream", () => PlayStreamRuntime.ContinuePressed(__instance));
        }

        [HarmonyPatch(typeof(FlowCoordinator), "DismissViewController")]
        internal static class ResultsDismissalCompletedPatch
        {
            private static void Postfix(FlowCoordinator __instance, ViewController viewController, Task __result)
            {
                var results = viewController as ResultsViewController;
                if (results == null || __result == null || SynchronizationContext.Current == null)
                    return;

                var scheduler = TaskScheduler.FromCurrentSynchronizationContext();
                __result.ContinueWith(_ =>
                {
                    PlayStreamRuntime.RunSafely("finish Results dismissal",
                        () => PlayStreamRuntime.ResultsDismissed(results));
                }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, scheduler);
            }

            [HarmonyPatch(typeof(ResultsViewController), "DidActivate")]
            internal static class ResultsActivatedPatch
            {
                private static void Postfix(ResultsViewController __instance)
                {
                    PlayStreamRuntime.RunSafely("show Results Stop button",
                        () => PlayStreamRuntime.ResultsActivated(__instance));
                }
            }

            [HarmonyPatch(typeof(ResultsViewController), "DidDeactivate")]
            internal static class ResultsDeactivatedPatch
            {
                private static void Postfix()
                {
                    PlayStreamRuntime.ResultsDeactivated();
                }
            }
        }
    }

    [HarmonyPatch(typeof(SinglePlayerLevelSelectionFlowCoordinator), "HandleStandardLevelDidFinish")]
    internal static class StandardLevelFinishedPatch
    {
        private static void Postfix(SinglePlayerLevelSelectionFlowCoordinator __instance,
            StandardLevelScenesTransitionSetupData standardLevelScenesTransitionSetupData,
            LevelCompletionResults levelCompletionResults)
        {
            PlayStreamRuntime.RunSafely("track completion", () =>
                PlayStreamRuntime.LevelFinished(__instance, standardLevelScenesTransitionSetupData,
                    levelCompletionResults));
        }
    }

    [HarmonyPatch(typeof(SinglePlayerLevelSelectionFlowCoordinator), "BackButtonWasPressed")]
    internal static class SoloBackPatch
    {
        private static void Prefix(SinglePlayerLevelSelectionFlowCoordinator __instance, ViewController topViewController)
        {
            PlayStreamRuntime.BackPressed(__instance, topViewController);
        }
    }

    [HarmonyPatch(typeof(MenuTransitionsHelper), nameof(MenuTransitionsHelper.StartStandardLevel))]
    internal static class StandardLevelStartedPatch
    {
        private static void Prefix(GameMode gameMode, in BeatmapKey beatmapKey, BeatmapLevel beatmapLevel)
        {
            PlayStreamRuntime.LevelStarting(gameMode, in beatmapKey, beatmapLevel);
        }
    }
}
