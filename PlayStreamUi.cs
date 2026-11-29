using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using HMUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayStream
{
    internal sealed class PlayStreamUi
    {
        private const float BarHeight = 9f;
        private readonly LevelCollectionNavigationController _collection;
        private readonly List<BeatmapLevel> _displayedLevels = new List<BeatmapLevel>();
        private LevelCollectionViewController _view;
        private LevelCollectionTableView _table;
        private StandardLevelDetailView _detailView;
        private Button _orderButton;
        private Button _shuffleButton;
        private GameObject _bar;
        private RectTransform _tableRect;
        private Vector2 _originalTableOffsetMin;
        private PlayStreamSelectionWatch _watch;

        internal PlayStreamUi(LevelCollectionNavigationController collection)
        {
            _collection = collection;
        }

        internal IReadOnlyList<BeatmapLevel> DisplayedLevels => _displayedLevels;

        internal bool CanStart
        {
            get => PlayStreamReadiness.ButtonsEnabled(_displayedLevels.Count, PlayStreamRuntime.IsActive);
        }

        internal void Attach()
        {
            _view = PlayStreamReflection.Read<LevelCollectionViewController>(
                _collection, typeof(LevelCollectionNavigationController), "_levelCollectionViewController");
            _table = PlayStreamReflection.Read<LevelCollectionTableView>(
                _view, typeof(LevelCollectionViewController), "_levelCollectionTableView");
            var detailController = PlayStreamReflection.Read<StandardLevelDetailViewController>(
                _collection, typeof(LevelCollectionNavigationController), "_levelDetailViewController");
            _detailView = PlayStreamReflection.Read<StandardLevelDetailView>(
                detailController, typeof(StandardLevelDetailViewController), "_standardLevelDetailView");
            if (_view == null || _table == null || _detailView == null || _detailView.actionButton == null)
                throw new InvalidOperationException("The native song list button templates are unavailable.");

            _tableRect = _table.transform as RectTransform;
            if (_tableRect == null)
                throw new InvalidOperationException("The native song table has no RectTransform.");

            RefreshDisplayedLevels();

            var existing = _view.transform.Find("PlayStream.ButtonBar");
            if (existing != null)
                UnityEngine.Object.Destroy(existing.gameObject);

            _bar = new GameObject("PlayStream.ButtonBar", typeof(RectTransform));
            _bar.transform.SetParent(_view.transform, false);
            var barRect = (RectTransform)_bar.transform;
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.pivot = new Vector2(0.5f, 0f);
            barRect.anchoredPosition = new Vector2(0f, 0f);
            barRect.sizeDelta = new Vector2(0f, BarHeight);

            _orderButton = CloneButton("PlayInOrder", new Vector2(0f, 0f),
                new Vector2(0.49f, 1f), "Play in order", () => PlayStreamRuntime.Begin(false));
            _shuffleButton = CloneButton("PlayShuffled", new Vector2(0.51f, 0f),
                new Vector2(1f, 1f), "Play Shuffled", () => PlayStreamRuntime.Begin(true));

            _originalTableOffsetMin = _tableRect.offsetMin;
            _tableRect.offsetMin = new Vector2(_originalTableOffsetMin.x,
                _originalTableOffsetMin.y + BarHeight + 1f);

            _watch = _bar.AddComponent<PlayStreamSelectionWatch>();
            _collection.didChangeDifficultyBeatmapEvent += DetailChanged;
            _collection.didChangeLevelDetailContentEvent += DetailContentChanged;
            _bar.transform.SetAsLastSibling();
            RefreshButtons();
        }

        internal void Dispose()
        {
            if (_collection != null)
            {
                _collection.didChangeDifficultyBeatmapEvent -= DetailChanged;
                _collection.didChangeLevelDetailContentEvent -= DetailContentChanged;
            }
            StopSelectionWatch();
            if (_tableRect != null)
                _tableRect.offsetMin = _originalTableOffsetMin;
            if (_bar != null)
                UnityEngine.Object.Destroy(_bar);
            _bar = null;
            _watch = null;
            _displayedLevels.Clear();
        }

        internal bool Owns(LevelCollectionTableView table)
        {
            return table == _table;
        }

        internal void RefreshDisplayedLevels()
        {
            var levels = PlayStreamReflection.Read<IReadOnlyList<BeatmapLevel>>(
                _table, typeof(LevelCollectionTableView), "_beatmapLevels");
            _displayedLevels.Clear();
            if (levels == null)
                return;
            foreach (var level in levels)
            {
                if (level != null)
                    _displayedLevels.Add(level);
            }
        }

        internal void RefreshButtons()
        {
            var enabled = CanStart;
            if (_orderButton != null)
                _orderButton.interactable = enabled;
            if (_shuffleButton != null)
                _shuffleButton.interactable = enabled;
        }

        internal bool TryGetReadyPlayButton(in BeatmapKey expected, out Button playButton)
        {
            playButton = _detailView?.actionButton;
            return playButton != null && playButton.interactable &&
                _collection.beatmapKey == expected &&
                _collection.beatmapLevel != null &&
                _collection.beatmapLevel.levelID == expected.levelId;
        }

        internal void StartSelectionWatch(int generation)
        {
            _watch?.Watch(generation);
        }

        internal void StopSelectionWatch()
        {
            _watch?.Stop();
        }

        private Button CloneButton(string name, Vector2 anchorMin, Vector2 anchorMax,
            string caption, UnityEngine.Events.UnityAction action)
        {
            var template = _detailView.actionButton.gameObject;
            var buttonObject = UnityEngine.Object.Instantiate(template, _bar.transform, false);
            buttonObject.name = name;
            DisableLocalization(buttonObject, "BGLib.Polyglot.LocalizedTextMeshProUGUI");
            DisableLocalization(buttonObject, "BGLib.Polyglot.LocalizedTextMeshPro");

            var rect = buttonObject.transform as RectTransform;
            if (rect == null)
                throw new InvalidOperationException("The cloned native button has no RectTransform.");
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = new Vector2(1f, 0.5f);
            rect.offsetMax = new Vector2(-1f, -0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            var button = buttonObject.GetComponent<Button>();
            if (button == null)
                throw new MissingComponentException("The cloned native Play button is missing Button.");
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(action);

            var texts = buttonObject.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length == 0)
                throw new MissingComponentException("The cloned native Play button has no TextMeshPro label.");
            foreach (var text in texts)
            {
                text.richText = false;
                text.text = caption;
            }
            return button;
        }

        private void DetailChanged(LevelCollectionNavigationController collection)
        {
            PlayStreamRuntime.RefreshButtons();
        }

        private void DetailContentChanged(LevelCollectionNavigationController collection,
            StandardLevelDetailViewController.ContentType contentType)
        {
            PlayStreamRuntime.DetailContentChanged(collection, contentType);
        }

        private static void DisableLocalization(GameObject target, string typeName)
        {
            var type = AccessTools.TypeByName(typeName);
            if (type == null)
                return;
            foreach (var component in target.GetComponentsInChildren(type, true))
            {
                if (component is Behaviour behaviour)
                    behaviour.enabled = false;
            }
        }
    }

    internal sealed class PlayStreamSelectionWatch : MonoBehaviour
    {
        private Coroutine _coroutine;
        private int _generation;

        internal void Watch(int generation)
        {
            Stop();
            _generation = generation;
            _coroutine = StartCoroutine(WaitForReady());
        }

        internal void Stop()
        {
            if (_coroutine != null)
                StopCoroutine(_coroutine);
            _coroutine = null;
        }

        private IEnumerator WaitForReady()
        {
            var elapsed = 0f;
            while (elapsed < 30f)
            {
                PlayStreamRuntime.SelectionPoll(_generation);
                elapsed += 0.1f;
                yield return new WaitForSeconds(0.1f);
            }
            PlayStreamRuntime.SelectionTimedOut(_generation);
            _coroutine = null;
        }
    }
}
