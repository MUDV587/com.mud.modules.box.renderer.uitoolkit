using UnityEngine;
using UnityEngine.UIElements;

namespace MUD.Modules.SelectionBox.Renderer.UIToolkit
{
    /// <summary>
    /// Thin UI Toolkit adapter: one absolutely-positioned <see cref="VisualElement"/> painted with
    /// <see cref="Painter2D"/> (fill + inside stroke + dash). Screen-space panel;
    /// <see cref="SelectionBoxSpace.WorldXZ"/> rects are projected to panel coordinates.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/UIToolkit Selection Box Renderer")]
    public sealed class UIToolkitSelectionBoxRenderer : MonoBehaviour, ISelectionBoxRenderer, IScreenOverlayCapable, IWorldRectCapable, IStyleCapable, IDashAnimatedCapable
    {
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private string elementName = "selection-box";
        [SerializeField] private Camera worldCamera;
        [SerializeField] private float worldY = 0f;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke | SelectionBoxFeature.CornerRadius |
            SelectionBoxFeature.ScreenPixelStroke | SelectionBoxFeature.WorldUnitStroke |
            SelectionBoxFeature.DashedStroke | SelectionBoxFeature.AnimatedDash |
            SelectionBoxFeature.DashShape | SelectionBoxFeature.StrokeOffset;

        private VisualElement _box;
        private VisualElement _painterBox;
        private bool _ownsBox;
        private UIDocument _boxDocument;
        private SelectionBoxSnapshot _snapshot;
        private bool _visible;
        private float _panelScale = 1f;
        private float _animOffset;

        private bool IsCurrentlyVisible => _visible && _snapshot.IsVisible;

        public bool IsSupported => uiDocument != null;
        public bool IsVisible => IsCurrentlyVisible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        private void OnEnable()
        {
            if (IsCurrentlyVisible && EnsureBox())
            {
                ApplyVisibility();
                ApplyRect();
                ApplyStyle();
            }
        }

        private void OnDisable() => Cleanup();
        private void OnDestroy() => Cleanup();

        private void Update()
        {
            if (!IsCurrentlyVisible) return;
            SelectionBoxRenderMath.AdvanceDash(ref _animOffset, _snapshot.Style);
        }

        private void LateUpdate()
        {
            if (!IsCurrentlyVisible || !IsSupported) return;
            if (!EnsureBox()) return;
            ApplyVisibility();
            ApplyRect();
            // Style changes repaint through ApplyStyle; per-frame repaints are only needed while the dash animates.
            if (_snapshot.Style.DashAnimated && _snapshot.Style.LineMode != SelectionBoxLineMode.Solid)
                _box.MarkDirtyRepaint();
        }

        public void ConfigureScreenOverlay(Canvas canvas) { /* UIToolkit uses UIDocument/PanelSettings; Canvas not required. */ }
        public void ConfigureWorld(Camera camera, float worldY = 0f) { worldCamera = camera; this.worldY = worldY; }

        public void SetStyle(SelectionBoxStyle style)
        {
            _snapshot.Style = style;
            if (IsCurrentlyVisible) ApplyStyle();
        }

        public void SetDashAnimation(bool enabled, float speed, float direction, DashTimeSource timeSource)
        {
            var s = _snapshot.Style;
            s.DashAnimated = enabled; s.DashSpeed = speed;
            s.DashDirection = direction == 0f ? 1f : direction; s.DashTimeSource = timeSource;
            _snapshot.Style = s;
            if (IsCurrentlyVisible) ApplyStyle();
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            ApplyVisibility();
            if (IsCurrentlyVisible && EnsureBox())
            {
                ApplyRect();
                ApplyStyle();
            }
        }

        public void Apply(in SelectionBoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            // The VisualElement cannot be serialized; UIDocument builds it at runtime, so resolve when it exists.
            if (!EnsureBox()) return;
            ApplyVisibility();
            if (!IsCurrentlyVisible) return;
            ApplyRect();
            ApplyStyle();
        }

        public void Dispose()
        {
            _visible = false;
            Cleanup();
        }

        private void Cleanup()
        {
            if (_box != null)
            {
                _box.style.display = DisplayStyle.None;
                if (_ownsBox)
                {
                    _box.RemoveFromHierarchy();
                    _box = null;
                    _ownsBox = false;
                }
            }
            if (_painterBox != null)
            {
                _painterBox.generateVisualContent -= OnGenerateVisualContent;
                _painterBox = null;
            }
            _boxDocument = null;
        }

        private bool EnsureBox()
        {
            if (uiDocument == null) return false;
            if (_box != null && _boxDocument == uiDocument && _box.panel != null) return true;
            var root = uiDocument.rootVisualElement;
            if (root == null) return false;
            _box = root.Q<VisualElement>(elementName);
            _ownsBox = false;
            if (_box == null)
            {
                // Several renderers can share one UIDocument: create the element when the document does not define it.
                _box = new VisualElement { name = elementName, pickingMode = PickingMode.Ignore };
                _box.style.position = Position.Absolute;
                root.Add(_box);
                _ownsBox = true;
            }
            _boxDocument = uiDocument;
            if (_painterBox != _box)
            {
                if (_painterBox != null) _painterBox.generateVisualContent -= OnGenerateVisualContent;
                _box.generateVisualContent += OnGenerateVisualContent;
                _painterBox = _box;
                // Everything is painted, so no USS background/border on the element.
                _box.style.backgroundColor = Color.clear;
                _box.style.borderTopWidth = 0f; _box.style.borderRightWidth = 0f;
                _box.style.borderBottomWidth = 0f; _box.style.borderLeftWidth = 0f;
            }
            return true;
        }

        private void ApplyVisibility()
        {
            if (_box == null) return;
            _box.style.display = IsCurrentlyVisible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ApplyRect()
        {
            var panel = _box != null ? _box.panel : null;
            if (panel == null) return;

            Rect screenRect = _snapshot.Rect.Rect;
            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                var cam = worldCamera;
                if (cam == null)
                {
                    _box.style.display = DisplayStyle.None;
                    return;
                }
                var r = screenRect;
                Vector3 c0 = cam.WorldToScreenPoint(new Vector3(r.xMin, worldY, r.yMin));
                Vector3 c1 = cam.WorldToScreenPoint(new Vector3(r.xMin, worldY, r.yMax));
                Vector3 c2 = cam.WorldToScreenPoint(new Vector3(r.xMax, worldY, r.yMin));
                Vector3 c3 = cam.WorldToScreenPoint(new Vector3(r.xMax, worldY, r.yMax));
                float minX = Mathf.Min(Mathf.Min(c0.x, c1.x), Mathf.Min(c2.x, c3.x));
                float maxX = Mathf.Max(Mathf.Max(c0.x, c1.x), Mathf.Max(c2.x, c3.x));
                float minY = Mathf.Min(Mathf.Min(c0.y, c1.y), Mathf.Min(c2.y, c3.y));
                float maxY = Mathf.Max(Mathf.Max(c0.y, c1.y), Mathf.Max(c2.y, c3.y));
                screenRect = Rect.MinMaxRect(minX, minY, maxX, maxY);
            }
            // screen bottom-left origin -> panel top-left origin. ScreenToPanel does not flip Y on a
            // full-screen panel in this Unity version, so convert Y to top-down screen pixels first.
            Vector2 min = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenRect.xMin, Screen.height - screenRect.yMax));
            Vector2 max = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenRect.xMax, Screen.height - screenRect.yMin));
            float left = Mathf.Min(min.x, max.x);
            float top = Mathf.Min(min.y, max.y);
            float width = Mathf.Abs(max.x - min.x);
            float height = Mathf.Abs(max.y - min.y);

            _panelScale = screenRect.width > 0.0001f ? width / screenRect.width : 1f;

            _box.style.left = left; _box.style.top = top; _box.style.width = width; _box.style.height = height;
        }

        private void ApplyStyle()
        {
            if (_box == null) return;
            _box.MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext mgc)
        {
            if (!IsCurrentlyVisible) return;
            var painter = mgc.painter2D;
            var content = mgc.visualElement.contentRect;
            float w = content.width, h = content.height;
            if (painter == null || w <= 0.0001f || h <= 0.0001f) return;

            var style = _snapshot.Style;
            bool xz = _snapshot.Rect.Space == SelectionBoxSpace.WorldXZ;
            float ppu = xz ? GetWorldXZPpu() : GetScreenPpu();
            float scale = _panelScale;

            float opacity = SelectionBoxRenderMath.ResolveOpacity(style);
            var fill = SelectionBoxRenderMath.WithOpacity(style.FillColor, opacity);
            var stroke = SelectionBoxRenderMath.WithOpacity(style.StrokeColor, opacity);

            float strokePx = style.StrokeSpace == StrokeSpace.WorldUnits ? style.StrokeWidth * ppu : style.StrokeWidth;
            float offsetPx = style.StrokeSpace == StrokeSpace.WorldUnits ? style.StrokeOffset * ppu : style.StrokeOffset;
            float strokeW = Mathf.Max(0f, strokePx) * scale;
            float offsetW = offsetPx * scale;
            float corner = Mathf.Max(0f, ResolveCornerRadiusPixels(style, ppu)) * scale;

            bool strokeVisible = style.StrokeEnabled && stroke.a > 0.001f && strokeW > 0.0001f && w > strokeW && h > strokeW;

            if (style.FillEnabled && fill.a > 0.001f)
            {
                float inset = strokeVisible ? Mathf.Max(0f, strokeW + offsetW) : 0f;
                var fr = new Rect(inset, inset, w - 2f * inset, h - 2f * inset);
                if (fr.width > 0.0001f && fr.height > 0.0001f)
                {
                    painter.fillColor = fill;
                    BuildRoundedPath(painter, fr, Mathf.Max(0f, corner - inset));
                    painter.Fill();
                }
            }

            if (!strokeVisible) return;

            painter.strokeColor = stroke;
            painter.lineWidth = strokeW;
            painter.lineJoin = LineJoin.Miter;
            var sr = new Rect(strokeW * 0.5f, strokeW * 0.5f, w - strokeW, h - strokeW);
            float srCorner = Mathf.Max(0f, corner - strokeW * 0.5f);

            if (style.LineMode == SelectionBoxLineMode.Solid)
            {
                painter.lineCap = LineCap.Butt;
                BuildRoundedPath(painter, sr, srCorner);
                painter.Stroke();
                return;
            }

            float dashPx = style.LineMode == SelectionBoxLineMode.Dotted
                ? strokePx
                : (style.StrokeSpace == StrokeSpace.WorldUnits ? style.DashLength * ppu : style.DashLength);
            float gapPx = style.LineMode == SelectionBoxLineMode.Dotted
                ? strokePx * 1.5f
                : (style.StrokeSpace == StrokeSpace.WorldUnits ? style.GapLength * ppu : style.GapLength);
            float dashScale = Mathf.Max(0.0001f, style.DashScale);
            float dash = Mathf.Max(0.0001f, dashPx * dashScale) * scale;
            float gap = Mathf.Max(0.0001f, gapPx * dashScale) * scale;
            float offset = (style.StrokeSpace == StrokeSpace.WorldUnits
                ? (_animOffset + style.DashOffset) * ppu
                : _animOffset + style.DashOffset) * scale;
            // Panel space is y-down while the other backends are y-up, so negate to keep
            // the on-screen dash direction (counter-clockwise) the same everywhere.
            offset = -offset;

            float perimeter = SelectionBoxRenderMath.RoundedRectPerimeterLength(sr, srCorner);
            float period = dash + gap;
            if (perimeter <= 0.0001f || period <= 0.0001f) return;

            if (style.LineMode == SelectionBoxLineMode.Dotted)
            {
                painter.fillColor = stroke;
                float radius = strokeW * 0.5f;
                const int MaxDots = 2048;
                float dotPeriod = Mathf.Max(period, perimeter / MaxDots);
                float phase = Mathf.Repeat(offset, dotPeriod);
                int dots = 0;
                for (float s = phase; s < perimeter && dots < MaxDots; s += dotPeriod, dots++)
                {
                    var pt = SelectionBoxRenderMath.RoundedRectPerimeterPoint(sr, srCorner, s);
                    painter.BeginPath();
                    painter.Arc(pt, radius, Angle.Degrees(0f), Angle.Degrees(360f), ArcDirection.Clockwise);
                    painter.Fill();
                }
                return;
            }

            painter.lineCap = style.DashShape == DashShape.Rounded ? LineCap.Round : LineCap.Butt;
            // Keep the loop bounded by scaling the pattern up instead of truncating the outline.
            const int MaxDashes = 2048;
            float minPeriod = perimeter / MaxDashes;
            if (period < minPeriod)
            {
                dash *= minPeriod / period;
                period = minPeriod;
            }
            float dashPhase = offset % period;
            if (dashPhase < 0f) dashPhase += period;
            int dashes = 0;
            for (float start = dashPhase - period; start < perimeter && dashes < MaxDashes; start += period, dashes++)
            {
                float s0 = Mathf.Max(start, 0f);
                float s1 = Mathf.Min(start + dash, perimeter);
                if (s1 <= s0) continue;
                BuildSpan(painter, sr, srCorner, s0, s1);
                painter.Stroke();
            }
        }

        private static void BuildRoundedPath(Painter2D painter, Rect r, float corner)
        {
            float cr = Mathf.Clamp(corner, 0f, 0.5f * Mathf.Min(r.width, r.height));
            painter.BeginPath();
            if (cr <= 0.0001f)
            {
                painter.MoveTo(new Vector2(r.xMin, r.yMin));
                painter.LineTo(new Vector2(r.xMax, r.yMin));
                painter.LineTo(new Vector2(r.xMax, r.yMax));
                painter.LineTo(new Vector2(r.xMin, r.yMax));
                painter.ClosePath();
                return;
            }
            painter.MoveTo(new Vector2(r.xMin + cr, r.yMin));
            painter.LineTo(new Vector2(r.xMax - cr, r.yMin));
            AddArc(painter, new Vector2(r.xMax - cr, r.yMin + cr), cr, -0.5f * Mathf.PI, 0f);
            painter.LineTo(new Vector2(r.xMax, r.yMax - cr));
            AddArc(painter, new Vector2(r.xMax - cr, r.yMax - cr), cr, 0f, 0.5f * Mathf.PI);
            painter.LineTo(new Vector2(r.xMin + cr, r.yMax));
            AddArc(painter, new Vector2(r.xMin + cr, r.yMax - cr), cr, 0.5f * Mathf.PI, Mathf.PI);
            painter.LineTo(new Vector2(r.xMin, r.yMin + cr));
            AddArc(painter, new Vector2(r.xMin + cr, r.yMin + cr), cr, Mathf.PI, 1.5f * Mathf.PI);
            painter.ClosePath();
        }

        private static void BuildSpan(Painter2D painter, Rect r, float corner, float s0, float s1)
        {
            float len = s1 - s0;
            int steps = Mathf.Clamp(Mathf.CeilToInt(len), 1, 16);
            painter.BeginPath();
            painter.MoveTo(SelectionBoxRenderMath.RoundedRectPerimeterPoint(r, corner, s0));
            for (int i = 1; i <= steps; i++)
                painter.LineTo(SelectionBoxRenderMath.RoundedRectPerimeterPoint(r, corner, s0 + len * i / steps));
        }

        private static void AddArc(Painter2D painter, Vector2 center, float radius, float a0, float a1)
        {
            const int Steps = 6;
            for (int i = 1; i <= Steps; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)Steps);
                painter.LineTo(center + radius * new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            }
        }

        private float ResolveCornerRadiusPixels(in SelectionBoxStyle style, float ppu)
        {
            float corner = Mathf.Max(0f, style.CornerRadius);
            return _snapshot.Rect.Space == SelectionBoxSpace.WorldXZ ? corner * ppu : corner;
        }

        private float GetWorldXZPpu()
        {
            var cam = worldCamera;
            if (cam == null) return 1f;
            var rect = _snapshot.Rect.Rect;
            return SelectionBoxRenderMath.PixelsPerUnitOnXZ(cam, new Vector3(rect.center.x, worldY, rect.center.y));
        }

        private float GetScreenPpu()
        {
            var cam = worldCamera;
            if (cam == null) return 1f;
            var rect = _snapshot.Rect.Rect;
            const float dist = 10f;
            var centerWorld = cam.ScreenToWorldPoint(new Vector3(rect.center.x, rect.center.y, dist));
            return SelectionBoxRenderMath.PixelsPerUnitFacingCamera(cam, centerWorld, dist);
        }
    }
}
