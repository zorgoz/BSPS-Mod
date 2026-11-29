using System;
using System.Collections.Generic;
using HMUI;
using UnityEngine;
using UnityEngine.UI;

namespace PlayStream
{
    internal static class PlayStreamRuntime
    {
        private enum Phase
        {
            Idle,
            Selecting,
            Launching,
            Playing,
            AwaitingContinue,
            WaitingForSelection,
            WaitingForTransition
        }

        private static SoloFreePlayFlowCoordinator _solo;
        private static LevelSelectionNavigationController _navigation;
        private static LevelCollectionNavigationController _collection;
        private static PlayStreamUi _ui;
        private static PlayStreamResultsUi _resultsUi;
        private static BeatmapLevel[] _queue = Array.Empty<BeatmapLevel>();
        private static string[] _sourceLevelIds = Array.Empty<string>();
        private static BeatmapCharacteristic _characteristic;
        private static BeatmapDifficulty _difficulty;
        private static GameplayType _gameplayType;
        private static BeatmapLevel _pendingLevel;
        private static BeatmapKey _currentKey;
        private static int _nextIndex;
        private static int _launchGeneration;
        private static Phase _phase = Phase.Idle;

        internal static bool IsActive => _phase != Phase.Idle;

        internal static void RunSafely(string operation, Action action)
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                Plugin.Log.Error($"PlayStream could not {operation}: {exception}");
                if (_phase != Phase.Idle)
                    Cancel();
            }
        }

        internal static void Activate(SoloFreePlayFlowCoordinator solo)
        {
            if (solo == null)
                return;
            if (_solo == solo && _ui != null)
            {
                _ui.RefreshDisplayedLevels();
                RefreshButtons();
                return;
            }
            if (_solo != null && _solo != solo)
                Deactivate(_solo);

            _solo = solo;
            _navigation = PlayStreamReflection.Read<LevelSelectionNavigationController>(
                solo, typeof(LevelSelectionFlowCoordinator), "levelSelectionNavigationController");
            _collection = PlayStreamReflection.Read<LevelCollectionNavigationController>(
                _navigation, typeof(LevelSelectionNavigationController), "_levelCollectionNavigationController");
            if (_navigation == null || _collection == null)
                throw new InvalidOperationException("Solo's native song list is unavailable.");

            _ui = new PlayStreamUi(_collection);
            try
            {
                _ui.Attach();
            }
            catch
            {
                DisposeUi();
                _collection = null;
                _navigation = null;
                _solo = null;
                throw;
            }
        }

        internal static void Deactivate(SoloFreePlayFlowCoordinator solo)
        {
            if (_solo != solo)
                return;
            Cancel();
            DisposeUi();
            _collection = null;
            _navigation = null;
            _solo = null;
        }

        internal static void Shutdown()
        {
            PlayStreamResultsUiDispose();
            Cancel();
            DisposeUi();
            _collection = null;
            _navigation = null;
            _solo = null;
        }

        internal static void TableDataApplied(LevelCollectionTableView table)
        {
            if (_ui == null || !_ui.Owns(table))
                return;
            _ui.RefreshDisplayedLevels();
            if (IsActive && !SourceStillMatches(_ui.DisplayedLevels))
                Cancel();
            RefreshButtons();
        }

        internal static void SelectionControllerActivated(LevelCollectionNavigationController collection)
        {
            if (_collection != collection || _ui == null)
                return;
            _ui.RefreshDisplayedLevels();
            if (PlayStreamReadiness.SelectionControllerActivated(
                    _phase == Phase.WaitingForSelection) == PlayStreamContinuation.LaunchNext)
                LaunchNext();
            else
                RefreshButtons();
        }

        internal static void DetailContentChanged(LevelCollectionNavigationController collection,
            StandardLevelDetailViewController.ContentType contentType)
        {
            if (_collection != collection || _ui == null)
                return;
            if (_phase == Phase.Selecting && contentType == StandardLevelDetailViewController.ContentType.Error)
            {
                Cancel();
                return;
            }
            if (PlayStreamReadiness.ShouldPollAfterContentChange(
                    _phase == Phase.Selecting,
                    contentType == StandardLevelDetailViewController.ContentType.OwnedAndReady))
                SelectionPoll(_launchGeneration);
            RefreshButtons();
        }

        internal static void Begin(bool shuffle)
        {
            if (_ui == null || _collection == null || IsActive)
                return;
            if (!TryResolveNativeSettings(out var gameplayType, out var characteristic, out var difficulty))
            {
                Plugin.Log.Warn("PlayStream did not start because Solo's native mode and difficulty are unavailable.");
                return;
            }

            var displayed = _ui.DisplayedLevels;
            var valid = new List<BeatmapLevel>();
            foreach (var level in displayed)
            {
                if (Supports(level, gameplayType, characteristic, difficulty))
                    valid.Add(level);
            }
            if (valid.Count == 0)
                return;

            if (shuffle)
                Shuffle(valid);
            _queue = valid.ToArray();
            _sourceLevelIds = GetLevelIds(displayed);
            _characteristic = characteristic;
            _difficulty = difficulty;
            _gameplayType = gameplayType;
            _nextIndex = 0;
            _phase = Phase.Selecting;
            RefreshButtons();
            LaunchNext();
        }

        internal static void SelectionPoll(int generation)
        {
            if (generation != _launchGeneration || _phase != Phase.Selecting)
                return;
            if (!_ui.TryGetReadyPlayButton(_currentKey, out var playButton))
                return;

            _pendingLevel = null;
            _phase = Phase.Launching;
            _ui.StopSelectionWatch();
            RefreshButtons();
            try
            {
                playButton.onClick.Invoke();
            }
            catch (Exception exception)
            {
                Plugin.Log.Error("PlayStream could not start the selected song: " + exception);
                Cancel();
            }
        }

        internal static void SelectionTimedOut(int generation)
        {
            if (generation == _launchGeneration && _phase == Phase.Selecting)
                Cancel();
        }

        internal static void LevelStarting(GameMode gameMode, in BeatmapKey beatmapKey, BeatmapLevel beatmapLevel)
        {
            if (!IsActive)
                return;
            if (gameMode == GameMode.Solo && beatmapKey == _currentKey &&
                beatmapLevel != null && beatmapLevel.levelID == _currentKey.levelId)
            {
                _phase = Phase.Playing;
                return;
            }

            if (gameMode != GameMode.Solo || beatmapKey != _currentKey)
                Cancel();
        }

        internal static void LevelFinished(SinglePlayerLevelSelectionFlowCoordinator flow,
            StandardLevelScenesTransitionSetupData setup, LevelCompletionResults result)
        {
            if (!IsActive || flow != _solo || setup == null || result == null)
                return;
            if (setup.beatmapKey != _currentKey)
            {
                Cancel();
                return;
            }
            var completed = result.levelEndAction == LevelCompletionResultsBase.LevelEndAction.None &&
                (result.levelEndStateType == LevelCompletionResultsBase.LevelEndStateType.Cleared ||
                 result.levelEndStateType == LevelCompletionResultsBase.LevelEndStateType.Failed);
            if (!completed)
            {
                Cancel();
                return;
            }
            _phase = Phase.AwaitingContinue;
        }

        internal static void ContinuePressed(ResultsViewController results)
        {
            if (!IsActive || _solo == null || _phase != Phase.AwaitingContinue || results == null)
                return;
            _phase = Phase.WaitingForTransition;
            RefreshButtons();
        }

        internal static void ResultsDismissed(ResultsViewController results)
        {
            if (!IsActive || results == null || _phase != Phase.WaitingForTransition)
                return;
            var transition = PlayStreamReadiness.ResultsDismissed(
                true, _collection != null && _collection.isActivated);
            if (transition == PlayStreamContinuation.LaunchNext)
                LaunchNext();
            else if (transition == PlayStreamContinuation.WaitForSelection)
            {
                _phase = Phase.WaitingForSelection;
                RefreshButtons();
            }
        }

        internal static void ResultsActivated(ResultsViewController results)
        {
            if (results == null || !IsActive)
                return;
            PlayStreamResultsUiDispose();
            _resultsUi = new PlayStreamResultsUi(results);
            try
            {
                _resultsUi.Show(ContinueProgressLabel());
            }
            catch
            {
                PlayStreamResultsUiDispose();
                throw;
            }
        }

        internal static void ResultsDeactivated()
        {
            PlayStreamResultsUiDispose();
        }

        internal static void StopPressed(ResultsViewController results, Button continueButton)
        {
            if (PlayStreamReadiness.StopShouldCancel(IsActive))
                Cancel();
            if (results != null && continueButton != null)
                continueButton.onClick.Invoke();
        }

        internal static void BackPressed(SinglePlayerLevelSelectionFlowCoordinator flow, ViewController topViewController)
        {
            if (flow == _solo && IsActive)
                Cancel();
        }

        internal static void RefreshButtons()
        {
            _ui?.RefreshButtons();
        }

        private static string ContinueProgressLabel()
        {
            return PlayStreamReadiness.ContinueProgressLabel(_nextIndex, _queue.Length);
        }

        private static void LaunchNext()
        {
            if (_nextIndex >= _queue.Length)
            {
                Complete();
                return;
            }

            _pendingLevel = _queue[_nextIndex++];
            _currentKey = new BeatmapKey(_pendingLevel.levelID, _gameplayType, _characteristic, _difficulty);
            _phase = Phase.Selecting;
            _launchGeneration++;
            _collection.SelectLevel(_pendingLevel);
            _ui.StartSelectionWatch(_launchGeneration);
            RefreshButtons();
        }

        private static void Complete()
        {
            Cancel();
        }

        private static void Cancel()
        {
            if (!IsActive)
                return;
            _phase = Phase.Idle;
            _launchGeneration++;
            _pendingLevel = null;
            _queue = Array.Empty<BeatmapLevel>();
            _sourceLevelIds = Array.Empty<string>();
            _ui?.StopSelectionWatch();
            RefreshButtons();
        }

        private static bool TryResolveNativeSettings(out GameplayType gameplayType,
            out BeatmapCharacteristic characteristic, out BeatmapDifficulty difficulty)
        {
            var selectedKey = _collection.beatmapKey;
            if (_collection.beatmapLevel != null && selectedKey.IsValid())
            {
                gameplayType = selectedKey.gameplayType;
                characteristic = selectedKey.characteristic;
                difficulty = selectedKey.difficulty;
                return true;
            }

            var playerDataModel = PlayStreamReflection.Read<PlayerDataModel>(
                _solo, typeof(LevelSelectionFlowCoordinator), "playerDataModel");
            if (playerDataModel == null || playerDataModel.playerData == null)
            {
                gameplayType = GameplayType.BeatSaber;
                characteristic = default;
                difficulty = default;
                return false;
            }

            gameplayType = GameplayType.BeatSaber;
            characteristic = playerDataModel.playerData.lastSelectedBeatmapCharacteristic;
            difficulty = playerDataModel.playerData.lastSelectedBeatmapDifficulty;
            return true;
        }

        private static bool Supports(BeatmapLevel level, GameplayType gameplayType,
            BeatmapCharacteristic characteristic, BeatmapDifficulty difficulty)
        {
            return level != null && level.GetDifficultyBeatmapData(
                gameplayType, characteristic, difficulty) != null;
        }

        private static bool SourceStillMatches(IReadOnlyList<BeatmapLevel> displayed)
        {
            if (displayed.Count != _sourceLevelIds.Length)
                return false;
            for (var index = 0; index < displayed.Count; index++)
            {
                if (displayed[index]?.levelID != _sourceLevelIds[index])
                    return false;
            }
            return true;
        }

        private static string[] GetLevelIds(IReadOnlyList<BeatmapLevel> levels)
        {
            var ids = new string[levels.Count];
            for (var index = 0; index < levels.Count; index++)
                ids[index] = levels[index]?.levelID;
            return ids;
        }

        private static void Shuffle(IList<BeatmapLevel> levels)
        {
            var random = new System.Random();
            for (var index = levels.Count - 1; index > 0; index--)
            {
                var swapIndex = random.Next(index + 1);
                var current = levels[index];
                levels[index] = levels[swapIndex];
                levels[swapIndex] = current;
            }
        }

        private static void DisposeUi()
        {
            var ui = _ui;
            _ui = null;
            ui?.Dispose();
        }

        private static void PlayStreamResultsUiDispose()
        {
            var ui = _resultsUi;
            _resultsUi = null;
            ui?.Dispose();
        }
    }
}
