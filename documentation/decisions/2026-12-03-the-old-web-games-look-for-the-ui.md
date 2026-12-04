Last modified: 2026-12-03

# The old web game's look for the UI

Every menu, panel and button of the rebuild's page takes the old web game's look (af4b7cb, the build on Render): Oswald and JetBrains Mono, Material Symbols icons, slate panels with thin borders, outlined orange buttons, square corners, and its layout on a wide screen (status panels down the left, actions and a narrative pane down the right, menus as centred modals). The terrain map stays the rebuild's. Jack judged the old UI cleaner than the hide-shelter style (pixel icons, notched corners, Barlow), and asked for three changes to it: the rebuild's solid top strip carries the clock and weather, the progress bar shows only while a job runs, and what the toasts said goes to a fixed narrative pane under the actions so nothing covers the map (#565).

**Considered Options:** keep the hide-shelter style and polish it, which the 2026-12-03 UI review recommended (rejected by Jack); port the old page's code whole (rejected: its overlays were wired to the old frames, and the rebuild's view and verbs differ), so its CSS is copied in `old-web.css` and the rebuild's classes are mapped onto it.

**Consequences:** `documentation/rebuild/2026-11-20-ui-design.md`'s Visual Language (tokens, type, shapes) is superseded where it differs; its information hierarchy stands. The phone layouts keep the rebuild's shape (vitals strip, dock, drawer as a sheet) in the old look. The old panels showed what the old frames carried; where the rebuild's view lacks a number (clothing insulation as a percentage) the panel shows what the view has, and nothing is made up.
