#nullable enable
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Gives screen controllers named prefab nodes and routes selection within the current modal.</summary>
    public sealed class FrontEndScreen : MonoBehaviour
    {
        private readonly Stack<(Transform Scope, Selectable? Previous,
            List<(CanvasGroup Group, bool Interactable, bool Raycasts)> Blocked)> _modals = new();
        private Selectable? _focus;
        private BaseEventData? _eventData;
        private float _repeatAt;
        private MoveDirection _previousMove;
        private Selectable?[] _verticalColumn = Array.Empty<Selectable?>();
        private (Selectable? Left, Selectable? Right) _horizontalPair;
        private readonly HashSet<Selectable> _disabledFocus = new();

        /// <summary>The canvas and route owner for this instance.</summary>
        public FrontEndHost Host { get; private set; } = null!;
        /// <summary>The action taken when Back is pressed.</summary>
        public Action? Back { get; set; }
        /// <summary>Handles custom Submit behavior before standard selected-control submission.</summary>
        public Action? Submit { get; set; }
        /// <summary>The action driving the custom Submit callback.</summary>
        public string SubmitAction { get; set; } = "ui_accept";
        /// <summary>An extra cancel binding for screens with a dedicated shortcut.</summary>
        public string? CancelAction { get; set; }
        /// <summary>Consumes an input frame while an editor such as keyboard rebinding owns it.</summary>
        public Func<bool>? InterceptInput { get; set; }

        /// <summary>Assigns this screen's host after the prefab is instantiated.</summary>
        internal void Initialize(FrontEndHost host) => Host = host;

        /// <summary>Registers the authored column whose disabled CyberButtons retain keyboard and controller focus.</summary>
        internal void SetVerticalColumn(params Selectable?[] controls) => _verticalColumn = controls;

        /// <summary>Links two controls for reciprocal Left and Right navigation when both can receive focus.</summary>
        internal void SetHorizontalPair(Selectable? left, Selectable? right) => _horizontalPair = (left, right);

        /// <summary>
        /// Lets a control keep focus while disabled, as the original's <c>GrabFocus</c> does on a disabled button: it shows the
        /// focus box, ignores submit, and arrow keys move on from it. Used where the original screen focuses a control
        /// that can be disabled (the upgrade screen's first track button).
        /// </summary>
        internal void AllowDisabledFocus(Selectable control) => _disabledFocus.Add(control);

        /// <summary>Returns whether this screen explicitly permits focus on <paramref name="control"/> while disabled.</summary>
        internal bool AllowsDisabledFocus(Selectable control) => _disabledFocus.Contains(control);

        /// <summary>Returns an authored relative node by its stable scene path.</summary>
        public Transform Node(string path) => transform.Find(path);

        /// <summary>Returns a label or a button's generated caption.</summary>
        internal TMP_Text? Label(string path) => Node(path)?.GetComponentInChildren<TMP_Text>(true);

        /// <summary>Focuses an active eligible control within the current modal scope.</summary>
        public void Focus(Selectable? control)
        {
            if (control == null || !CanFocus(control, Scope)) return;
            _focus = control;
            EventSystem.current?.SetSelectedGameObject(control.gameObject);
        }

        /// <summary>Restricts input to a modal subtree and focuses the supplied eligible item or its first control.</summary>
        public void SetModal(Transform modal, Selectable? initial = null)
        {
            if (modal == null || modal == Scope || !modal.IsChildOf(Scope)) return;
            var previous = Selected();
            var blocked = new List<(CanvasGroup Group, bool Interactable, bool Raycasts)>();
            for (var branch = modal; branch != Scope; branch = branch.parent)
            {
                foreach (Transform sibling in branch.parent)
                {
                    if (sibling == branch) continue;
                    // Unity allows a single CanvasGroup, and it may already own authored opacity or a panel fade.
                    var group = sibling.GetComponent<CanvasGroup>();
                    if (group == null) group = sibling.gameObject.AddComponent<CanvasGroup>();
                    blocked.Add((group, group.interactable, group.blocksRaycasts));
                    group.interactable = false;
                    group.blocksRaycasts = false;
                }
            }
            _modals.Push((modal, previous, blocked));
            EventSystem.current?.SetSelectedGameObject(null!);
            Focus(CanFocus(initial, modal) ? initial : First(modal));
        }

        /// <summary>Releases the last modal's input restriction, optionally restoring its prior selection.</summary>
        public void DismissModal(bool restoreFocus = true)
        {
            if (_modals.Count == 0) return;
            var frame = _modals.Pop();
            foreach (var (group, interactable, raycasts) in frame.Blocked)
            {
                if (group == null) continue;
                group.blocksRaycasts = raycasts;
                group.interactable = interactable;
            }
            if (restoreFocus) Focus(CanFocus(frame.Previous, Scope) ? frame.Previous : First(Scope));
        }

        /// <summary>The subtree currently owning input.</summary>
        private Transform Scope => _modals.Count == 0 ? transform : _modals.Peek().Scope;

        /// <summary>Routes cancel before submit and directional navigation, including an expanded dropdown.</summary>
        internal void RouteInput(GameActions actions)
        {
            if (InterceptInput?.Invoke() == true) return;
            var events = EventSystem.current;
            if (events == null) return;
            var selected = Selected();
            var scope = Scope;
            var dropdown = OpenDropdown(scope);
            if (actions.WasPressed("ui_cancel") || actions.WasPressed("escape") ||
                (CancelAction != null && actions.WasPressed(CancelAction)))
            {
                if (dropdown != null) dropdown.Hide();
                else Back?.Invoke();
                return;
            }
            if (Submit != null && actions.WasPressed(SubmitAction))
            {
                Submit.Invoke();
                return;
            }
            if (dropdown == null && !CanFocus(selected, scope))
            {
                selected = CanFocus(_focus, scope) ? _focus : First(scope);
                if (selected != null) Focus(selected);
            }
            if (selected == null) return;
            _eventData ??= new BaseEventData(events);
            if (actions.WasPressed("ui_accept"))
            {
                ExecuteEvents.Execute(selected.gameObject, _eventData, ExecuteEvents.submitHandler);
                return;
            }
            int x = (actions.IsHeld("ui_right") ? 1 : 0) - (actions.IsHeld("ui_left") ? 1 : 0);
            int y = (actions.IsHeld("ui_up") ? 1 : 0) - (actions.IsHeld("ui_down") ? 1 : 0);
            var direction = y > 0 ? MoveDirection.Up : y < 0 ? MoveDirection.Down :
                x > 0 ? MoveDirection.Right : x < 0 ? MoveDirection.Left : MoveDirection.None;
            if (direction == MoveDirection.None) { _previousMove = direction; return; }
            bool fresh = direction != _previousMove;
            if (!fresh && Time.unscaledTime < _repeatAt) return;
            _repeatAt = Time.unscaledTime + (fresh ? .4f : .1f);
            _previousMove = direction;
            if (dropdown == null && (MoveInColumn(selected, direction, scope) || MoveAcrossPair(selected, direction, scope))) return;
            var move = new AxisEventData(events) { moveDir = direction, moveVector = new Vector2(x, y) };
            ExecuteEvents.Execute(selected.gameObject, move, ExecuteEvents.moveHandler);
            if (dropdown != null) return;
            if (!CanFocus(Selected(), scope)) Focus(selected);
        }

        /// <summary>Walks the authored primary menu in order, skipping hidden controls.</summary>
        private bool MoveInColumn(Selectable selected, MoveDirection direction, Transform scope)
        {
            if (direction != MoveDirection.Up && direction != MoveDirection.Down) return false;
            int index = Array.IndexOf(_verticalColumn, selected);
            if (index < 0) return false;
            int step = direction == MoveDirection.Up ? -1 : 1;
            for (index += step; index >= 0 && index < _verticalColumn.Length; index += step)
            {
                var next = _verticalColumn[index];
                if (!CanFocus(next, scope)) continue;
                Focus(next);
                return true;
            }
            return false;
        }

        /// <summary>Follows an explicit horizontal neighbor before Unity searches by position.</summary>
        private bool MoveAcrossPair(Selectable selected, MoveDirection direction, Transform scope)
        {
            var next = direction switch
            {
                MoveDirection.Right when selected == _horizontalPair.Left => _horizontalPair.Right,
                MoveDirection.Left when selected == _horizontalPair.Right => _horizontalPair.Left,
                _ => null
            };
            if (!CanFocus(next, scope)) return false;
            Focus(next);
            return true;
        }

        /// <summary>Finds the current dropdown that owns its temporary list and outside-click blocker.</summary>
        private static TMP_Dropdown? OpenDropdown(Transform scope)
        {
            foreach (var item in scope.GetComponentsInChildren<TMP_Dropdown>())
                if (item.IsExpanded) return item;
            return null;
        }

        /// <summary>Returns the EventSystem's active selectable, including dropdown list options.</summary>
        private static Selectable? Selected() => EventSystem.current?.currentSelectedGameObject?.GetComponent<Selectable>();

        /// <summary>Checks the authored subtree and per-control interactability before assigning focus.</summary>
        private bool CanFocus(Selectable? control, Transform scope) =>
            control != null && control.isActiveAndEnabled && control.navigation.mode != Navigation.Mode.None &&
            control.transform.IsChildOf(scope) &&
            (control.IsInteractable() || Array.IndexOf(_verticalColumn, control) >= 0 || _disabledFocus.Contains(control));

        /// <summary>Finds the first interactable selectable in authored order.</summary>
        private Selectable? First(Transform scope)
        {
            foreach (var control in scope.GetComponentsInChildren<Selectable>())
                if (CanFocus(control, scope)) return control;
            return null;
        }
    }
}
