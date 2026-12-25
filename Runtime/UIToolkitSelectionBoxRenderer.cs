using UnityEngine;
using UnityEngine.UIElements;

namespace MUD.Modules.Box.Renderer.UIToolkit
{
    /// <summary>
    /// Thin UI Toolkit adapter: one absolutely-positioned <see cref="VisualElement"/> painted with
    /// <see cref="Painter2D"/> (fill + inside stroke + dash). Screen-space panel;
    /// <see cref="BoxSpace.WorldXZ"/> rects are projected to panel coordinates.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/UIToolkit Selection Box Renderer")]
    public sealed class UIToolkitSelectionBoxRenderer : MonoBehaviour, IBoxRenderer, IScreenOverlayCapable, IWorldRectCapable, IStyleCapable, IDashAnimatedCapable
    {
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private string elementName = "selection-box";
        [SerializeField] private Camera worldCamera;
        [SerializeField] private float worldY = 0f;

        private const BoxFeature Features =
            BoxFeature.Screen | BoxFeature.WorldXZ |
            BoxFeature.Fill | BoxFeature.Stroke | BoxFeature.CornerRadius |
            BoxFeature.ScreenPixelStroke | BoxFeature.WorldUnitStroke |
            BoxFeature.DashedStroke | BoxFeature.AnimatedDash |
            BoxFeature.DashShape | BoxFeature.StrokeOffset;

        private VisualElement _box;
        private VisualElement _painterBox;
        private bool _ownsBox;
        private UIDocument _boxDocument;
        private BoxSnapshot _snapshot;
        private bool _visible;
        private float _panelScale = 1f;
        private float _animOffset;

        private bool _loggedMissingDocument;

        private bool IsCurrentlyVisible => _visible && _snapshot.IsVisible;

        public bool IsSupported => uiDocument != null;

        private UIDocument ResolveDocument()
        {
            if (uiDocument == null && !_loggedMissingDocument)
            {
                _loggedMissingDocument = true;
                // Warning rather than error: a renderer without a document is simply unsupported,
                // and hidden renderers must not spam the console before ConfigureDocument() runs.
                Debug.LogWarning($"[{nameof(UIToolkitSelectionBoxRenderer)}] 'uiDocument' is not assigned on '{name}'. " +
                                 "Assign the scene UIDocument in the Inspector, or call ConfigureDocument() before rendering.", this);
            }
            return uiDocument;
        }
        public bool IsVisible => IsCurrentlyVisible;
        public bool Supports(BoxFeature feature) => (Features & feature) == feature;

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
            BoxRenderMath.AdvanceDash(ref _animOffset, _snapshot.Style);
        }

        private void LateUpdate()
        {
            if (!IsCurrentlyVisible || !IsSupported) return;
            if (!EnsureBox()) return;
            ApplyVisibility();
            ApplyRect();
            // Style changes repaint through ApplyStyle; per-frame repaints are only needed while the dash animates.
            if (_snapshot.Style.DashAnimated && _snapshot.Style.LineMode != BoxLineMode.Solid)
                _box.MarkDirtyRepaint();
        }

        public void ConfigureScreenOverlay(Canvas canvas) { /* UIToolkit uses UIDocument/PanelSettings; Canvas not required. */ }
        public void ConfigureWorld(Camera camera, float worldY = 0f) { worldCamera = camera; this.worldY = worldY; }

        /// <summary>Assigns the scene <see cref="UIDocument"/> at the creation point (template instances cannot reference scene objects).</summary>
        public void ConfigureDocument(UIDocument document)
        {
            if (document == null) return;
            uiDocument = document;
            _loggedMissingDocument = false;
        }

        public void SetStyle(BoxStyle style)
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

        public void Apply(in BoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            if (!IsCurrentlyVisible)
            {
                ApplyVisibility();
                return;
            }
            // The VisualElement cannot be serialized; UIDocument builds it at runtime, so resolve when it exists.
            if (!EnsureBox()) return;
            ApplyVisibility();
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
                if (ReferenceEquals(_box.userData, this)) _box.userData = null;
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
            if (ResolveDocument() == null) return false;
            if (_box != null && _boxDocument == uiDocument)
            {
                if (_box.panel != null) return true;
                var rootNow = uiDocument.rootVisualElement;
                if (rootNow == null) return false;
                if (_ownsBox)
                {
                    // The panel may be rebuilding (or the UIDocument was re-enabled). Re-attach
                    // the existing element instead of creating a second one that leaks.
                    if (_box.parent == null || (_box.parent != rootNow && _box.parent.panel == null))
                    {
                        _box.RemoveFromHierarchy();
                        rootNow.Add(_box);
                    }
                    return _box.panel != null;
                }
                if (_box.parent != null) return false; // still in the hierarchy; panel not ready yet
            }
            // The document changed (or the element was detached): drop an element we created in
            // the old document instead of leaving it orphaned there.
            if (_box != null && _ownsBox)
            {
                _box.RemoveFromHierarchy();
                _box = null;
                _ownsBox = false;
            }
            var root = uiDocument.rootVisualElement;
            if (root == null) return false;
            _box = root.Q<VisualElement>(elementName);
            _ownsBox = false;
            // Several renderers can share one UIDocument. The first one claims the canonical
            // element (document-defined or created); later renderers fall back to a per-instance
            // element name so they do not fight over the same VisualElement.
            bool takenByOther = _box != null && _box.userData is UIToolkitSelectionBoxRenderer owner && !ReferenceEquals(owner, this);
            if (takenByOther)
            {
                string unique = elementName + "-" + GetInstanceID();
                _box = root.Q<VisualElement>(unique);
            }
            if (_box == null)
            {
                string boxName = takenByOther ? elementName + "-" + GetInstanceID() : elementName;
                _box = new VisualElement { name = boxName, pickingMode = PickingMode.Ignore };
                _box.style.position = Position.Absolute;
                root.Add(_box);
                _ownsBox = true;
            }
            _box.userData = this;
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
            if (_snapshot.Rect.Space == BoxSpace.WorldXZ)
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

            float scaleX = screenRect.width > 0.0001f ? width / screenRect.width : 0f;
            float scaleY = screenRect.height > 0.0001f ? height / screenRect.height : 0f;
            _panelScale = scaleX > 0f && scaleY > 0f
                ? (scaleX + scaleY) * 0.5f
                : (scaleX > 0f ? scaleX : scaleY > 0f ? scaleY : 1f);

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
            bool xz = _snapshot.Rect.Space == BoxSpace.WorldXZ;
            float ppu = xz ? GetWorldXZPpu() : GetScreenPpu();
            float scale = _panelScale;

            float opacity = BoxRenderMath.ResolveOpacity(style);
            var fill = BoxRenderMath.WithOpacity(style.FillColor, opacity);
            var stroke = BoxRenderMath.WithOpacity(style.StrokeColor, opacity);

            float strokePx = style.StrokeSpace == StrokeSpace.WorldUnits ? style.StrokeWidth * ppu : style.StrokeWidth;
            float offsetPx = style.StrokeSpace == StrokeSpace.WorldUnits ? style.StrokeOffset * ppu : style.StrokeOffset;
            float strokeW = Mathf.Max(0f, strokePx) * scale;
            float offsetW = offsetPx * scale;
            float corner = Mathf.Max(0f, ResolveCornerRadiusPixels(style, ppu)) * scale;

            bool strokeVisible = style.StrokeEnabled && stroke.a > 0.001f && strokeW > 0.0001f;
            // A stroke wider than the element covers it entirely; clamp so the inset path
            // never inverts and the dash/dot math stays in panel units.
            float drawStrokeW = Mathf.Min(strokeW, Mathf.Min(w, h));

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
            painter.lineWidth = drawStrokeW;
            painter.lineJoin = LineJoin.Miter;
            var sr = new Rect(drawStrokeW * 0.5f, drawStrokeW * 0.5f, w - drawStrokeW, h - drawStrokeW);
            float srCorner = Mathf.Max(0f, corner - drawStrokeW * 0.5f);

            if (style.LineMode == BoxLineMode.Solid)
            {
                painter.lineCap = LineCap.Butt;
                BuildRoundedPath(painter, sr, srCorner);
                painter.Stroke();
                return;
            }

            float dottedPx = drawStrokeW / Mathf.Max(0.0001f, scale);
            float dashPx = style.LineMode == BoxLineMode.Dotted
                ? dottedPx
                : (style.StrokeSpace == StrokeSpace.WorldUnits ? style.DashLength * ppu : style.DashLength);
            float gapPx = style.LineMode == BoxLineMode.Dotted
                ? dottedPx * 1.5f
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

            float perimeter = BoxRenderMath.RoundedRectPerimeterLength(sr, srCorner);
            float period = dash + gap;
            if (perimeter <= 0.0001f || period <= 0.0001f) return;

            if (style.LineMode == BoxLineMode.Dotted)
            {
                painter.fillColor = stroke;
                float radius = drawStrokeW * 0.5f;
                const int MaxDots = 2048;
                float dotPeriod = Mathf.Max(period, perimeter / MaxDots);
                float phase = Mathf.Repeat(offset, dotPeriod);
                int dots = 0;
                for (float s = phase; s < perimeter && dots < MaxDots; s += dotPeriod, dots++)
                {
                    var pt = BoxRenderMath.RoundedRectPerimeterPoint(sr, srCorner, s);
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
            painter.MoveTo(BoxRenderMath.RoundedRectPerimeterPoint(r, corner, s0));
            for (int i = 1; i <= steps; i++)
                painter.LineTo(BoxRenderMath.RoundedRectPerimeterPoint(r, corner, s0 + len * i / steps));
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

        private float ResolveCornerRadiusPixels(in BoxStyle style, float ppu)
        {
            float corner = Mathf.Max(0f, style.CornerRadius);
            return _snapshot.Rect.Space == BoxSpace.WorldXZ ? corner * ppu : corner;
        }

        private float GetWorldXZPpu()
        {
            var cam = worldCamera;
            if (cam == null) return 1f;
            var rect = _snapshot.Rect.Rect;
            return BoxRenderMath.PixelsPerUnitOnXZ(cam, new Vector3(rect.center.x, worldY, rect.center.y));
        }

        private float GetScreenPpu()
        {
            var cam = worldCamera;
            if (cam == null) return 1f;
            var rect = _snapshot.Rect.Rect;
            const float dist = 10f;
            var centerWorld = cam.ScreenToWorldPoint(new Vector3(rect.center.x, rect.center.y, dist));
            return BoxRenderMath.PixelsPerUnitFacingCamera(cam, centerWorld, dist);
        }
    }
}
