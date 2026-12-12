using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace AxiomForce
{
    /// <summary>Draws the authored style box or nine patch and follows the local uGUI selection state.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class AxControlStyle : MaskableGraphic, IPointerEnterHandler, IPointerExitHandler,
        IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
    {
        /// <summary>The original StyleBoxFlat properties or a sliced texture.</summary>
        [Serializable]
        public struct Skin
        {
            public Texture2D Texture;
            public Vector4 Insets, Border, Radius, Expand;
            public Color Background, Stroke, Shadow;
            public float ShadowSize;
        }

        /// <summary>The unselected appearance, also used by static panels.</summary>
        public Skin Normal;
        /// <summary>The pointer and keyboard focus appearance.</summary>
        public Skin Hover;
        /// <summary>The independent the original focus overlay, drawn over the current button style.</summary>
        public Skin Focus;
        /// <summary>The pressed appearance.</summary>
        public Skin Pressed;
        /// <summary>The unavailable appearance.</summary>
        public Skin Disabled;
        /// <summary>Optional selection-dependent font colors, in normal, hovered, pressed, disabled order.</summary>
        public Color[] CaptionColors;
        /// <summary>Optional caption receiving the current state's theme color.</summary>
        public TMP_Text Caption;
        /// <summary>Secondary caption animated by the CyberButton skin.</summary>
        public TMP_Text IndexCaption;

        /// <summary>Shows the highlight texture on an unavailable control that still accepts navigation focus.</summary>
        internal bool HighlightDisabledSelection { private get; set; }

        private Selectable _button;
        private bool _pointer, _selected, _down;
        private int _state;
        private float _motionStart, _motionDuration, _scaleFrom, _scaleTo;
        private Color _captionFrom, _captionTo, _indexFrom, _indexTo;
        private static readonly Color IndexNormal = new(0, .52f, .65f, 1);
        private static readonly Color IndexHover = new(.75f, 0, .38f, 1);

        /// <summary>The texture consumed by the currently drawn style box.</summary>
        public override Texture mainTexture => Current.Texture != null ? Current.Texture : base.mainTexture;

        /// <summary>The style resource for the active interaction state.</summary>
        private Skin Current => _state switch
        {
            1 => Hover,
            2 => Pressed,
            3 => _selected && HighlightDisabledSelection ? Hover : Disabled,
            _ => Normal
        };

        /// <summary>Looks up the local control and refreshes after reactivation.</summary>
        protected override void OnEnable()
        {
            base.OnEnable();
            _button = GetComponent<Selectable>();
            UpdateState();
        }

        /// <summary>Resets transient input state when a screen closes.</summary>
        protected override void OnDisable()
        {
            _pointer = _selected = _down = false;
            if (IndexCaption != null)
            {
                rectTransform.localScale = Vector3.one;
                if (Caption != null && CaptionColors != null && CaptionColors.Length > 0) Caption.color = CaptionColors[0];
                IndexCaption.color = IndexNormal;
                _motionDuration = 0;
                _state = 0;
            }
            base.OnDisable();
        }

        /// <summary>Refreshes when runtime gating changes and samples the CyberButton's cubic-out tween.</summary>
        private void LateUpdate()
        {
            UpdateState();
            if (_motionDuration <= 0) return;
            float t = Mathf.Clamp01((Time.unscaledTime - _motionStart) / _motionDuration);
            float eased = 1 - (1 - t) * (1 - t) * (1 - t);
            rectTransform.localScale = Vector3.one * Mathf.Lerp(_scaleFrom, _scaleTo, eased);
            if (Caption != null) Caption.color = Color.Lerp(_captionFrom, _captionTo, eased);
            IndexCaption.color = Color.Lerp(_indexFrom, _indexTo, eased);
            if (t >= 1) _motionDuration = 0;
        }

        /// <summary>Starts hover styling when the pointer enters.</summary>
        public void OnPointerEnter(PointerEventData data)
        {
            if (!_pointer && !_selected && IndexCaption != null && _button != null && _button.IsInteractable())
                UISoundManager.Instance?.PlayHoverSound();
            _pointer = true;
            UpdateState();
        }
        /// <summary>Clears pointer hover while preserving keyboard selection.</summary>
        public void OnPointerExit(PointerEventData data) { _pointer = false; UpdateState(); }
        /// <summary>Applies the pressed appearance for the primary pointer.</summary>
        public void OnPointerDown(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) { _down = true; UpdateState(); }
        }
        /// <summary>Restores hover or normal styling when the primary pointer is released.</summary>
        public void OnPointerUp(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Left) { _down = false; UpdateState(); }
        }
        /// <summary>Highlights the selected control for keyboard and controller navigation.</summary>
        public void OnSelect(BaseEventData data) => SetSelected(true);
        /// <summary>Clears keyboard selection while preserving a pointer hover.</summary>
        public void OnDeselect(BaseEventData data) { _down = false; SetSelected(false); }

        /// <summary>Refreshes selection even when a disabled control keeps its caption and animation state.</summary>
        private void SetSelected(bool selected)
        {
            _selected = selected;
            UpdateState();
            SetVerticesDirty();
            if (_state == 3 && HighlightDisabledSelection) SetMaterialDirty();
        }

        /// <summary>
        /// Runs the per-frame state check of <see cref="LateUpdate"/> now. Parity captures step many the original ticks
        /// inside one Unity frame, so they call this after each tick, where the original would already have redrawn a
        /// control whose availability changed (for example a Back button re-enabled when a save list finished).
        /// </summary>
        internal void RefreshState() => UpdateState();

        /// <summary>Invalidates only this graphic when its state changes.</summary>
        private void UpdateState()
        {
            int state = _button == null ? 0 : !_button.IsInteractable() ? 3 :
                _down ? 2 : _pointer || (_selected && IndexCaption != null) ? 1 : _selected ? 4 : 0;
            if (state == _state) return;
            int oldState = _state;
            _state = state;
            SetAllDirty();
            if (Caption == null || CaptionColors == null || state >= CaptionColors.Length) return;
            if (IndexCaption == null)
            {
                Caption.color = CaptionColors[state];
                return;
            }
            _motionStart = Time.unscaledTime;
            _motionDuration = state == 2 || oldState == 2 ? .1f : .18f;
            _scaleFrom = rectTransform.localScale.x;
            _scaleTo = state == 2 ? .97f : state == 1 ? 1.025f : 1f;
            _captionFrom = Caption.color;
            _captionTo = CaptionColors[state];
            _indexFrom = IndexCaption.color;
            _indexTo = state == 1 || state == 2 ? IndexHover : IndexNormal;
        }

        /// <summary>Draws the background, stroke, and optional shadow, or the source texture's nine slices.</summary>
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Rect area = rectTransform.rect;
            if (area.width <= 0 || area.height <= 0) return;
            Skin skin = Current;
            if (skin.Texture != null)
            {
                DrawSlices(mesh, area, skin);
                return;
            }
            DrawFlat(mesh, area, skin);
            // The original engine draws the focus box over whichever state box is current, disabled included.
            if (_selected && Focus.Border != Vector4.zero) DrawFlat(mesh, area, Focus);
        }

        /// <summary>Draws one flat style box using the authored expansion, border, and shadow.</summary>
        private void DrawFlat(VertexHelper mesh, Rect area, Skin skin)
        {
            area = Rect.MinMaxRect(area.xMin - skin.Expand.x, area.yMin - skin.Expand.w,
                area.xMax + skin.Expand.z, area.yMax + skin.Expand.y);
            if (skin.ShadowSize > 0 && skin.Shadow.a > 0)
            {
                float shadow = skin.ShadowSize;
                var outside = Rect.MinMaxRect(area.xMin - shadow, area.yMin - shadow, area.xMax + shadow, area.yMax + shadow);
                DrawRing(mesh, outside, skin.Radius + Vector4.one * shadow, Color.clear, area, skin.Radius, skin.Shadow * color);
            }
            if (skin.Stroke.a > 0 && skin.Border != Vector4.zero)
            {
                Rect inner = Rect.MinMaxRect(area.xMin + skin.Border.x, area.yMin + skin.Border.w,
                    area.xMax - skin.Border.z, area.yMax - skin.Border.y);
                Vector4 radius = skin.Radius - new Vector4(
                    Mathf.Max(skin.Border.x, skin.Border.y), Mathf.Max(skin.Border.y, skin.Border.z),
                    Mathf.Max(skin.Border.z, skin.Border.w), Mathf.Max(skin.Border.w, skin.Border.x));
                if (inner.width > 0 && inner.height > 0)
                {
                    DrawRing(mesh, area, skin.Radius, skin.Stroke * color, inner, radius, skin.Stroke * color);
                    DrawFill(mesh, inner, radius, skin.Background * color);
                }
                else DrawFill(mesh, area, skin.Radius, skin.Stroke * color);
            }
            else DrawFill(mesh, area, skin.Radius, skin.Background * color);
        }

        /// <summary>Builds a fan inside the rounded border.</summary>
        private static void DrawFill(VertexHelper mesh, Rect area, Vector4 radius, Color tint)
        {
            if (tint.a <= 0) return;
            int first = mesh.currentVertCount;
            var boundary = Boundary(area, radius);
            mesh.AddVert(area.center, tint, Vector2.zero);
            foreach (Vector2 point in boundary) mesh.AddVert(point, tint, Vector2.zero);
            for (int i = 0; i < boundary.Length; i++)
                mesh.AddTriangle(first, first + 1 + i, first + 1 + (i + 1) % boundary.Length);
        }

        /// <summary>Draws a border or a gradient between two corresponding boundaries.</summary>
        private static void DrawRing(VertexHelper mesh, Rect outer, Vector4 outerRadius, Color outerColor,
            Rect inner, Vector4 innerRadius, Color innerColor)
        {
            var from = Boundary(outer, outerRadius);
            var to = Boundary(inner, innerRadius);
            int first = mesh.currentVertCount;
            for (int i = 0; i < from.Length; i++)
            {
                mesh.AddVert(from[i], outerColor, Vector2.zero);
                mesh.AddVert(to[i], innerColor, Vector2.zero);
            }
            for (int i = 0; i < from.Length; i++)
            {
                int p = first + i * 2;
                int n = first + ((i + 1) % from.Length) * 2;
                mesh.AddTriangle(p, n, p + 1);
                mesh.AddTriangle(p + 1, n, n + 1);
            }
        }

        /// <summary>Samples the four rounded corners in clockwise order, beginning at the upper left.</summary>
        private static Vector2[] Boundary(Rect area, Vector4 radii)
        {
            const int pointsPerCorner = 6;
            var points = new Vector2[pointsPerCorner * 4];
            float max = Mathf.Min(area.width, area.height) / 2;
            for (int corner = 0; corner < 4; corner++)
            {
                float radius = Mathf.Clamp(radii[corner], 0, max);
                bool left = corner == 0 || corner == 3;
                bool top = corner < 2;
                var center = new Vector2(left ? area.xMin + radius : area.xMax - radius,
                    top ? area.yMax - radius : area.yMin + radius);
                for (int i = 0; i < pointsPerCorner; i++)
                {
                    float theta = (180 - 90 * corner - 90f * i / (pointsPerCorner - 1)) * Mathf.Deg2Rad;
                    points[corner * pointsPerCorner + i] = center + new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * radius;
                }
            }
            return points;
        }

        /// <summary>Preserves the specified left, top, right, and bottom patch margins at any rectangle size.</summary>
        private void DrawSlices(VertexHelper mesh, Rect area, Skin skin)
        {
            float scaleX = Mathf.Min(1, area.width / Mathf.Max(1, skin.Insets.x + skin.Insets.z));
            float scaleY = Mathf.Min(1, area.height / Mathf.Max(1, skin.Insets.y + skin.Insets.w));
            float[] x = { area.xMin, area.xMin + skin.Insets.x * scaleX, area.xMax - skin.Insets.z * scaleX, area.xMax };
            float[] y = { area.yMax, area.yMax - skin.Insets.y * scaleY, area.yMin + skin.Insets.w * scaleY, area.yMin };
            float[] u = { 0, skin.Insets.x / skin.Texture.width, 1 - skin.Insets.z / skin.Texture.width, 1 };
            float[] v = { 1, 1 - skin.Insets.y / skin.Texture.height, skin.Insets.w / skin.Texture.height, 0 };
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                {
                    int first = mesh.currentVertCount;
                    mesh.AddVert(new Vector2(x[col], y[row]), color, new Vector2(u[col], v[row]));
                    mesh.AddVert(new Vector2(x[col + 1], y[row]), color, new Vector2(u[col + 1], v[row]));
                    mesh.AddVert(new Vector2(x[col + 1], y[row + 1]), color, new Vector2(u[col + 1], v[row + 1]));
                    mesh.AddVert(new Vector2(x[col], y[row + 1]), color, new Vector2(u[col], v[row + 1]));
                    mesh.AddTriangle(first, first + 1, first + 2);
                    mesh.AddTriangle(first, first + 2, first + 3);
                }
        }
    }
}
