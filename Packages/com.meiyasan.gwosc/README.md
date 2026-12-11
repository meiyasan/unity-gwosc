# GWOSC

Gravitational-wave mergers from the GWOSC catalogue (gwosc.org), played in Unity.

Two bodies close in on a sheet of spacetime and merge; the wave they send is drawn against time and heard; the
detectors are shown on Earth with their arms and antenna patterns; a population view lists the events to pick from.

- Scene: `Assets/Scenes/GWOSC.unity` of this project, built by Tools > GWOSC > Build the Scene.
- Runtime (`Gwosc`): `MergerDirector` (the event played), `MergerHud` (the panels), `MergerBody` (kinds of body),
  `MergerPopulation`, `GwoscCatalog`, `MergerTone`, and the physics: `GwBinary` (inspiral, plunge, ringdown),
  `GwDetectors` (arms and responses), `SimTimeWarp`.
- `Runtime/Hud`: the in-game bar, sections and view tools, copied from Sim Weaver (Glitch Art) so the plugin stands
  alone. The bar and the tour behind its Learn button (`HudPlayerBar`, `HudTour`, `HudJsonTour` and their parts) are
  the Forge Toolkit's, generated into this package (package.json `glitchr`, feature `playerbar`): do not edit those
  copies; run the toolkit's `Tools~/embed_features.py` on this package to refresh them. `SimHudBar` is the game's bar.
- Learn (the open book on the bar): `MergerTour`, the merger told step by step from `Runtime/Resources/GWOSC Tour.json`;
  the HUD gives the scene one in Play if it has none.
- Tones: any of the remnant's 36 tones there are fits for (l from 2 to 4, m from 0 to l, n from 0 to 2; Berti, Cardoso
  and Will 2006), listed in `MergerDirector.toneModes`, in a row read as a sum or laid over the full wave's sheet.
- `Runtime/Data`: GW150914 as recorded and its template, an Earth map; see `Runtime/Data/CREDITS.txt`.

This began as the GWOSC scene of Sim Weaver and was moved here on 2026-11-20.
