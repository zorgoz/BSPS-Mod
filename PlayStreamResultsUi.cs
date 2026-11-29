using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayStream
{
    internal sealed class PlayStreamResultsUi
    {
        private const string StopButtonName = "PlayStream.StopButton";
        private readonly ResultsViewController _results;
        private readonly List<RectTransformState> _states = new List<RectTransformState>();
        private readonly List<TextState> _continueTextStates = new List<TextState>();
        private readonly List<LocalizationState> _continueLocalizationStates = new List<LocalizationState>();
        private Button _continueButton;
        private GameObject _stopButton;

        internal PlayStreamResultsUi(ResultsViewController results)
        {
            _results = results;
        }

        internal void Show(string continueCaption)
        {
            var restartButton = PlayStreamReflection.Read<Button>(
                _results, typeof(ResultsViewController), "_restartButton");
            _continueButton = PlayStreamReflection.Read<Button>(
                _results, typeof(ResultsViewController), "_continueButton");
            var restartRect = restartButton?.transform as RectTransform;
            var continueRect = _continueButton?.transform as RectTransform;
            if (restartRect == null || continueRect == null || restartRect.parent != continueRect.parent)
                throw new InvalidOperationException("The native Results action buttons do not share a usable layout.");

            var parent = restartRect.parent;
            var oldStop = parent.Find(StopButtonName);
            if (oldStop != null)
                UnityEngine.Object.Destroy(oldStop.gameObject);

            _states.Clear();
            _states.Add(new RectTransformState(restartRect));
            _states.Add(new RectTransformState(continueRect));

            var banner = GetActiveResultBanner();
            var bounds = banner != null
                ? RectBounds(banner, parent)
                : RectBounds(restartRect, continueRect);
            var gap = Mathf.Max(1f, (bounds.y - bounds.x) * 0.025f);
            var availableWidth = bounds.y - bounds.x;

            _stopButton = UnityEngine.Object.Instantiate(restartButton.gameObject, parent, false);
            _stopButton.name = StopButtonName;
            DisableLocalization(_stopButton, "BGLib.Polyglot.LocalizedTextMeshProUGUI");
            DisableLocalization(_stopButton, "BGLib.Polyglot.LocalizedTextMeshPro");

            var stopRect = _stopButton.transform as RectTransform;
            var stop = _stopButton.GetComponent<Button>();
            if (stopRect == null || stop == null)
                throw new InvalidOperationException("The cloned Results Continue button is incomplete.");
            var labels = _stopButton.GetComponentsInChildren<TMP_Text>(true);
            if (labels.Length == 0)
                throw new MissingComponentException("The cloned Stop button has no TextMeshPro label.");
            foreach (var label in labels)
            {
                label.richText = false;
                label.text = "Stop";
            }
            stop.onClick = new Button.ButtonClickedEvent();
            stop.onClick.AddListener(() => PlayStreamRuntime.StopPressed(_results, _continueButton));
            _stopButton.AddComponent<PlayStreamStopVisual>();
            CaptureAndSetContinueCaption(continueCaption);

            var navigation = stop.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            stop.navigation = navigation;

            var start = bounds.x;
            SetCell(restartRect, PlayStreamReadiness.ResultsButtonLeft(start, availableWidth, gap, 0),
                PlayStreamReadiness.ResultsButtonWidth(availableWidth, gap, 0));
            SetCell(continueRect, PlayStreamReadiness.ResultsButtonLeft(start, availableWidth, gap, 1),
                PlayStreamReadiness.ResultsButtonWidth(availableWidth, gap, 1));
            SetCell(stopRect, PlayStreamReadiness.ResultsButtonLeft(start, availableWidth, gap, 2),
                PlayStreamReadiness.ResultsButtonWidth(availableWidth, gap, 2));
            _stopButton.transform.SetAsLastSibling();
        }

        internal void Dispose()
        {
            foreach (var state in _continueTextStates)
                state.Restore();
            foreach (var state in _continueLocalizationStates)
                state.Restore();
            for (var index = 0; index < 2 && index < _states.Count; index++)
                _states[index].Restore();
            if (_stopButton != null)
                UnityEngine.Object.Destroy(_stopButton);
            _stopButton = null;
            _states.Clear();
            _continueTextStates.Clear();
            _continueLocalizationStates.Clear();
        }

        private static Vector2 RectBounds(RectTransform first, RectTransform second)
        {
            var left = float.MaxValue;
            var right = float.MinValue;
            AddBounds(first, ref left, ref right);
            AddBounds(second, ref left, ref right);
            return new Vector2(left, right);
        }

        private Vector2 RectBounds(RectTransform source, Transform targetParent)
        {
            var left = float.MaxValue;
            var right = float.MinValue;
            var corners = new Vector3[4];
            source.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var local = targetParent.InverseTransformPoint(corner);
                left = Mathf.Min(left, local.x);
                right = Mathf.Max(right, local.x);
            }
            return new Vector2(left, right);
        }

        private RectTransform GetActiveResultBanner()
        {
            var failed = PlayStreamReflection.Read<GameObject>(
                _results, typeof(ResultsViewController), "_failedBannerGo");
            var cleared = PlayStreamReflection.Read<GameObject>(
                _results, typeof(ResultsViewController), "_clearedBannerGo");
            var active = failed != null && failed.activeInHierarchy ? failed :
                cleared != null && cleared.activeInHierarchy ? cleared : null;
            return active == null ? null : active.GetComponent<RectTransform>();
        }

        private static void AddBounds(RectTransform rect, ref float left, ref float right)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var parent = rect.parent;
            foreach (var corner in corners)
            {
                var local = parent.InverseTransformPoint(corner);
                left = Mathf.Min(left, local.x);
                right = Mathf.Max(right, local.x);
            }

        }

        private static void SetCell(RectTransform rect, float left, float width)
        {
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            var current = RectBounds(rect, rect);
            var currentCenter = (current.x + current.y) * 0.5f;
            var desiredCenter = left + width * 0.5f;
            var position = rect.anchoredPosition;
            position.x += desiredCenter - currentCenter;
            rect.anchoredPosition = position;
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

        private void CaptureAndSetContinueCaption(string caption)
        {
            CaptureLocalization(_continueButton.gameObject, "BGLib.Polyglot.LocalizedTextMeshProUGUI");
            CaptureLocalization(_continueButton.gameObject, "BGLib.Polyglot.LocalizedTextMeshPro");
            var texts = _continueButton.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length == 0)
                throw new MissingComponentException("The native Continue button has no TextMeshPro label.");
            foreach (var text in texts)
            {
                _continueTextStates.Add(new TextState(text));
                text.richText = false;
                text.text = caption;
            }
        }

        private void CaptureLocalization(GameObject target, string typeName)
        {
            var type = AccessTools.TypeByName(typeName);
            if (type == null)
                return;
            foreach (var component in target.GetComponentsInChildren(type, true))
            {
                if (component is Behaviour behaviour)
                {
                    _continueLocalizationStates.Add(new LocalizationState(behaviour));
                    behaviour.enabled = false;
                }
            }
        }

        private sealed class RectTransformState
        {
            private readonly RectTransform _rect;
            private readonly Vector2 _anchorMin;
            private readonly Vector2 _anchorMax;
            private readonly Vector2 _pivot;
            private readonly Vector2 _anchoredPosition;
            private readonly Vector2 _sizeDelta;
            private readonly Vector2 _offsetMin;
            private readonly Vector2 _offsetMax;

            internal RectTransformState(RectTransform rect)
            {
                _rect = rect;
                _anchorMin = rect.anchorMin;
                _anchorMax = rect.anchorMax;
                _pivot = rect.pivot;
                _anchoredPosition = rect.anchoredPosition;
                _sizeDelta = rect.sizeDelta;
                _offsetMin = rect.offsetMin;
                _offsetMax = rect.offsetMax;
            }

            internal void Restore()
            {
                if (_rect == null)
                    return;
                _rect.anchorMin = _anchorMin;
                _rect.anchorMax = _anchorMax;
                _rect.pivot = _pivot;
                _rect.anchoredPosition = _anchoredPosition;
                _rect.sizeDelta = _sizeDelta;
                _rect.offsetMin = _offsetMin;
                _rect.offsetMax = _offsetMax;
            }
        }

        private sealed class TextState
        {
            private readonly TMP_Text _text;
            private readonly string _value;
            private readonly bool _richText;

            internal TextState(TMP_Text text)
            {
                _text = text;
                _value = text.text;
                _richText = text.richText;
            }

            internal void Restore()
            {
                if (_text == null)
                    return;
                _text.richText = _richText;
                _text.text = _value;
            }
        }

        private sealed class LocalizationState
        {
            private readonly Behaviour _behaviour;
            private readonly bool _enabled;

            internal LocalizationState(Behaviour behaviour)
            {
                _behaviour = behaviour;
                _enabled = behaviour.enabled;
            }

            internal void Restore()
            {
                if (_behaviour != null)
                    _behaviour.enabled = _enabled;
            }
        }
    }

    internal sealed class PlayStreamStopVisual : MonoBehaviour
    {
        private readonly Color _focusColor = new Color(1f, 0.18f, 0.18f, 1f);
        private readonly Color _pressedColor = new Color(0.78f, 0.05f, 0.05f, 1f);
        private HMUI.NoTransitionsButton _button;
        private Image[] _images;
        private Color[] _normalColors;

        private void Awake()
        {
            _button = GetComponent<HMUI.NoTransitionsButton>();
            _images = GetComponentsInChildren<Image>(true);
            _normalColors = new Color[_images.Length];
            for (var index = 0; index < _images.Length; index++)
                _normalColors[index] = _images[index].color;
            if (_button != null)
                _button.selectionStateDidChangeEvent += SetState;
        }

        private void OnEnable()
        {
            if (_button != null)
                SetState(_button.selectionState);
        }

        private void OnDestroy()
        {
            if (_button != null)
                _button.selectionStateDidChangeEvent -= SetState;
        }

        private void SetState(HMUI.NoTransitionsButton.SelectionState state)
        {
            var highlighted = state == HMUI.NoTransitionsButton.SelectionState.Highlighted;
            var pressed = state == HMUI.NoTransitionsButton.SelectionState.Pressed;
            var focusRed = PlayStreamReadiness.StopFocusShouldBeRed(highlighted, pressed);
            for (var index = 0; index < _images.Length; index++)
            {
                var color = _normalColors[index];
                if (focusRed)
                {
                    color.r = pressed ? _pressedColor.r : _focusColor.r;
                    color.g = pressed ? _pressedColor.g : _focusColor.g;
                    color.b = pressed ? _pressedColor.b : _focusColor.b;
                }
                _images[index].color = color;
            }
        }
    }
}
