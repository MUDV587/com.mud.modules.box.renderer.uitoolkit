# Changelog

All notable changes to this package will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.1] - 2026-12-25

### Fixed

- Hidden `Apply` no longer creates an element or logs warnings; a missing `UIDocument` logs one warning per instance and draws nothing.
- Switching `uiDocument` removes elements owned by the renderer from the old document; panel rebuilds reuse owned elements.
- Several renderers sharing one `UIDocument` get distinct elements: the first claims `elementName`, later ones use `elementName-<instanceId>` (tracked through `VisualElement.userData`).
- `panelScale` averages width and height scale; stroke wider than the rect is clamped to cover the rect consistently.
- Demo scripts track and display `Last: none / confirmed / cleared` in the stats bar; refreshed README and preview screenshot.

## [0.1.0] - 2026-12-23

### Added

- Initial package: `UIToolkitSelectionBoxRenderer` with `Painter2D` fill, inside stroke, dashes/dots, corner radius, dash shape and stroke offset.
