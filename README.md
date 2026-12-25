# MUD.Modules.Box.Renderer.UIToolkit

Thin UI Toolkit adapter for `IBoxRenderer` / `BoxSnapshot`: one absolutely-positioned `VisualElement` in a `UIDocument` hierarchy, drawn with `Painter2D` (fill, inside stroke, dashes). Screen-space panel; world rects are projected to panel coordinates.

![UIToolkit Renderer Demo](Documentation~/screenshot.png)

## Requirements

- Unity **2022.3 LTS** or newer.
- [`com.mud.modules.box.core`](https://github.com/MUDV587/com.mud.modules.box.core) 0.2.0
- UI Toolkit (built into Unity 2022.3)

## Installation

### Package Manager (Git URL)

1. Open **Window > Package Manager**.
2. Click **+**.
3. Choose **Add package from git URL...**.
4. Enter:

```text
https://github.com/MUDV587/com.mud.modules.box.renderer.uitoolkit.git#v0.1.1
```

### manifest.json

Add this entry to `Packages/manifest.json`:

```json
"com.mud.modules.box.renderer.uitoolkit": "https://github.com/MUDV587/com.mud.modules.box.renderer.uitoolkit.git#v0.1.1"
```

## Usage

Add `UIToolkitSelectionBoxRenderer` to a GameObject and assign `uiDocument` (the renderer does not search the scene or parents for a document). Pass it to a driver:

```csharp
using MUD.Modules.Box.Renderer.UIToolkit;
using MUD.Modules.SelectionBox;

var renderer = gameObject.AddComponent<UIToolkitSelectionBoxRenderer>();
driver.SetRenderer(renderer); // SelectionBoxDriver from com.mud.modules.selectionbox.core
```

Assign `worldCamera` for `WorldXZ` rects and `worldY` for the XZ plane height. The element named `elementName` (default `selection-box`) is resolved lazily from the document; if it does not exist, the renderer creates it in `rootVisualElement`.

## Supported features

| Feature | Supported | Notes |
|---|---|---|
| `Screen` | Yes | Screen-pixel rect converted with `RuntimePanelUtils.ScreenToPanel`. |
| `WorldXZ` | Yes | Corners projected with `worldCamera` to a screen bounding rect, then to panel coordinates (axis-aligned). |
| `Fill` | Yes | Painted with `Painter2D` (rounded rect). |
| `Stroke` | Yes | Painted inside the element with `Painter2D` (solid, dashed, dotted, rounded corners). |
| `CornerRadius` | Yes | Rect units: screen px for `Screen`, world units for `WorldXZ`; converted to panel units and clamped to half the smaller side. |
| `ScreenPixelStroke` / `WorldUnitStroke` | Yes | Converted to panel units using panel scale and pixels-per-unit at the rect center. |
| `Layering` | No | UI Toolkit elements have no per-element sorting layer/order. |
| `DashedStroke` / `Dotted` / `DashShape` | Yes | Drawn with `Painter2D` (vector paths); dash/gap follow `StrokeSpace` and `DashScale`, `Rounded` uses round caps. |
| `AnimatedDash` | Yes | CPU-advanced phase, same rules as the other backends. |
| `StrokeOffset` | Yes | Insets the fill edge from the stroke's inner edge. |

## Notes and limits

- Requires a `UIDocument` assigned to `uiDocument` in the Inspector (or injected via `ConfigureDocument`; there is no scene-wide or parent lookup fallback). A missing document logs one warning per renderer instance and draws nothing (hidden boxes do not log).
- The element named `elementName` (default `selection-box`) is resolved lazily; if the document does not define it, the renderer creates an absolutely-positioned element in `rootVisualElement`. When several renderers share one document with the same `elementName`, the first uses `elementName` and the others automatically use `elementName-<instanceId>` so each box keeps its own element.
- `panelScale` is derived from the projected screen rect to panel rect so borders stay in the requested pixel/world size when the panel is scaled.
- `DashOffset` is negated internally because UI Toolkit's y axis points down; the on-screen direction matches the other backends.
- Visibility: `Apply` sets visibility from `snapshot.IsVisible`. `SetVisible(false)` hides immediately until the next `Apply`; `SetVisible(true)` cannot show a hidden snapshot.

## Sample

`RenderUIToolkitDemo` (in `Samples~/RenderUIToolkitDemo`) is a renderer-only demo: hidden by default, left-drag creates up to eight recycled boxes, and the panel toggles `Space`, fill/stroke, colors, line modes, dash controls, caps, corner radius, stroke offset and orders. It uses `SelectionBox.uxml` with a `selection-box` element.

## License

MIT. See [LICENSE](./LICENSE).
