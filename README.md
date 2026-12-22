# MUD.Modules.SelectionBox.Renderer.UIToolkit

Thin UI Toolkit adapter: one absolutely-positioned `VisualElement` in a `UIDocument` hierarchy, drawn with `Painter2D` (fill, inside stroke, dashes). Screen-space panel; world rects are projected to panel coordinates.

![Demo](Documentation~/screenshot.png)

## Supported features

| Feature | Supported | Notes |
|---|---|---|
| `Screen` | Yes | Screen-pixel rect converted with `RuntimePanelUtils.ScreenToPanel`. |
| `WorldXZ` | Yes | Corners projected with `worldCamera` to a screen bounding rect, then to panel coordinates (axis-aligned). |
| `Fill` | Yes | Element background. |
| `Stroke` | Yes | Element border (inside the element). |
| `CornerRadius` | Yes | Rect units: screen px for `Screen`, world units for `WorldXZ`; converted to panel units and clamped to half the smaller side. |
| `ScreenPixelStroke` / `WorldUnitStroke` | Yes | Converted to panel units using panel scale and pixels-per-unit at the rect center. |
| `Layering` | No | UI Toolkit elements have no per-element sorting layer/order. |
| `DashedStroke` / `Dotted` / `DashShape` | Yes | Drawn with `Painter2D` (vector paths); dash/gap follow `StrokeSpace` and `DashScale`, `Rounded` uses round caps. |
| `AnimatedDash` | Yes | CPU-advanced phase, same rules as the other backends. |
| `StrokeOffset` | Yes | Insets the fill edge from the stroke's inner edge. |

## Notes and limits

- Requires a `UIDocument`. The element named `elementName` (default `selection-box`) is resolved lazily; if the document does not define it, the renderer creates an absolutely-positioned element in `rootVisualElement`. Give each renderer on the same document a unique `elementName` so several boxes can coexist.
- `panelScale` is derived from the projected screen rect to panel rect so borders stay in the requested pixel/world size when the panel is scaled.
- Visibility: `Apply` sets visibility from `snapshot.IsVisible`. `SetVisible(false)` hides immediately until the next `Apply`; `SetVisible(true)` cannot show a hidden snapshot.

## Sample

`RenderUIToolkitDemo` uses `SelectionBox.uxml` with a `selection-box` element and toggles spaces, fill/stroke, line modes, dash controls, caps, corner radius, stroke offset and orders.
