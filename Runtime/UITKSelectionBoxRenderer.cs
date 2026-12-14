using UnityEngine;
using UnityEngine.UIElements;

namespace MUD.Modules.SelectionBox.Render.UITK
{
    /// <summary>
    /// Thin UI Toolkit adapter: one absolutely-positioned <see cref="VisualElement"/> with background + border + radius.
    /// Screen-space panel; <see cref="SelectionBoxSpace.WorldXZ"/> rects are projected to panel. No dash support.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("MUD/SelectionBox/UIToolkit Selection Box Renderer")]
    public sealed class UITKSelectionBoxRenderer : MonoBehaviour, ISelectionBoxRenderer, IScreenOverlayCapable, IStyleCapable
    {
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private string elementName = "selection-box";
        [SerializeField] private Camera worldCamera;
        [SerializeField] private float worldY = 0f;

        private const SelectionBoxFeature Features =
            SelectionBoxFeature.Screen | SelectionBoxFeature.WorldXZ |
            SelectionBoxFeature.Fill | SelectionBoxFeature.Stroke | SelectionBoxFeature.CornerRadius;

        private VisualElement _box;
        private SelectionBoxSnapshot _snapshot;
        private bool _visible;

        public bool IsSupported => true;
        public bool IsVisible => _visible;
        public bool Supports(SelectionBoxFeature feature) => (Features & feature) == feature;

        public void ConfigureScreenOverlay(Canvas canvas) { /* UITK uses UIDocument/PanelSettings; Canvas not required. */ }

        public void SetStyle(SelectionBoxStyle style) { _snapshot.Style = style; ApplyStyle(); }
        public void SetVisible(bool visible) { _visible = visible; ApplyVisibility(); }

        public void Apply(in SelectionBoxSnapshot snapshot)
        {
            _snapshot = snapshot;
            _visible = snapshot.IsVisible;
            // The VisualElement cannot be serialized; UIDocument builds it at runtime, so resolve once when it exists.
            _box ??= uiDocument.rootVisualElement?.Q<VisualElement>(elementName);
            if (_box == null) return;
            ApplyVisibility();
            if (!_visible) return;
            ApplyRect();
            ApplyStyle();
        }

        public void Dispose()
        {
            if (_box != null) _box.RemoveFromHierarchy();
            if (this != null) Destroy(gameObject);
        }

        private void ApplyVisibility()
        {
            if (_box == null) return;
            _box.style.display = _visible ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void ApplyRect()
        {
            var panel = _box.panel;

            Rect screenRect = _snapshot.Rect.Rect;
            if (_snapshot.Rect.Space == SelectionBoxSpace.WorldXZ)
            {
                var cam = worldCamera;
                var r = screenRect;
                Vector3 c0 = cam.WorldToScreenPoint(new Vector3(r.xMin, worldY, r.yMin));
                Vector3 c1 = cam.WorldToScreenPoint(new Vector3(r.xMax, worldY, r.yMax));
                screenRect = Rect.MinMaxRect(Mathf.Min(c0.x, c1.x), Mathf.Min(c0.y, c1.y), Mathf.Max(c0.x, c1.x), Mathf.Max(c0.y, c1.y));
            }

            // screen bottom-left origin -> panel top-left origin
            Vector2 min = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenRect.xMin, screenRect.yMax));
            Vector2 max = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenRect.xMax, screenRect.yMin));
            float left = Mathf.Min(min.x, max.x);
            float top = Mathf.Min(min.y, max.y);
            float width = Mathf.Abs(max.x - min.x);
            float height = Mathf.Abs(max.y - min.y);

            _box.style.left = left; _box.style.top = top; _box.style.width = width; _box.style.height = height;
        }

        private void ApplyStyle()
        {
            var style = _snapshot.Style;
            float opacity = SelectionBoxRenderMath.ResolveOpacity(style);

            var fill = SelectionBoxRenderMath.WithOpacity(style.FillColor, opacity);
            var stroke = SelectionBoxRenderMath.WithOpacity(style.StrokeColor, opacity);
            float strokeWidth = style.StrokeEnabled ? Mathf.Max(0f, style.StrokeWidth) : 0f;

            _box.style.backgroundColor = style.FillEnabled ? fill : Color.clear;
            _box.style.borderTopColor = stroke; _box.style.borderRightColor = stroke;
            _box.style.borderBottomColor = stroke; _box.style.borderLeftColor = stroke;
            _box.style.borderTopWidth = strokeWidth; _box.style.borderRightWidth = strokeWidth;
            _box.style.borderBottomWidth = strokeWidth; _box.style.borderLeftWidth = strokeWidth;

            float r = Mathf.Max(0f, style.CornerRadius);
            _box.style.borderTopLeftRadius = r; _box.style.borderTopRightRadius = r;
            _box.style.borderBottomLeftRadius = r; _box.style.borderBottomRightRadius = r;
            // dashed/animated stroke not supported by UI Toolkit borders; see Supports()
        }
    }
}
