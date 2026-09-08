# LokrPatch — Cross-references

## Base-game types (decompiled)

| Type | Relevant behavior |
|------|-------------------|
| `Ironhide.Legends.Model.Game.Units.Unit` | Constructor adds `definition.defaultSkill`, then every id in `heroDefinition.skills` (heroes) or `definition.skills` (units). `AddSkill` uses `Dictionary.Add` — duplicate id throws. |
| `Ironhide.Legends.Model.Metagame.Heroes.Hero` | Constructor calls `UpdateSkills()` then `RegenerateFakeUnit()`. |
| `Ironhide.Legends.Model.Metagame.Heroes.Hero.UpdateSkills` | Merges `unitDefinition.skills`, then replays progression picks; latter path appends without deduping. |
| `Ironhide.Legends.Model.Metagame.Heroes.HeroManager.Load` | Reconstructs heroes from save → triggers the crash path when duplicate skills exist. |
| `Ironhide.Legends.View.Map.Screens.Darkness.DarknessBar` | C# HUD class exists, but the component is **not** in any shipped scene. `krlegendsmap_roguelike` (`CAB-1fb3bae212ae805fd602441dbe0bf317`) has `StarsBar` at `Canvas/SafeArea/MapHeroBar/OrbsAndLoot/XP/StarsBar` and no `DarknessBar` MonoScript or GameObject. Also absent from `stuff` / `scenario` / `resources.assets`. Lua still `FindObjectOfType<DarknessBar>().PunchEye()` after map nodes. LokrPatch 1.0.13 spawns a runtime bar under SafeArea so that path has a target. |
| `Ironhide.Legends.View.Map.MapQuestAssignerPerNodeList.AssignQuests` | Creates a `MapQuestStatus` only for ids in the adventure's `globalQuests` array. Lua still `helper.AddQuest`s `darkness_cost` / `darkness_effects` / `check_darkness_rising`; every shipped adventure comments those three out. `DispatchEvent("afterProcessingNode")` walks statuses, so the fill never moved until LokrPatch 1.0.14 injects them. |
| `SROptions` / `SROptionsDefaultContainer` | Options tab scans `SROptions` (`_UserReporting` only). MapCheats live on `DefaultContainer`, but those getters NRE when `MetagameManager` is missing. LokrPatch 1.0.17 registers a null-safe `LokrPatchCheatOptions` bag instead of the full container. Console pin is runtime-only (`DockConsole.IsVisible`), not a save/config file. |
| `CheatDebugController.DEBUG_PANEL_ENABLED` | Same flag Lab Sandbox turns on for the fight DebugPanel. Shipping static ctor forces it false. Ctrl+Shift+F8 toggles it from any scene. |

Source: `lokr-modding/ih-original/...` (see [`../../docs/reference/README.md`](../../docs/reference/README.md)).

## Related mod documentation

| Doc | Relationship |
|-----|----------------|
| [`../../docs/roadmaps/started/live-reload.md`](../../docs/roadmaps/started/live-reload.md) | Character Lab "Reload in Game" exposed duplicate skill ids on saves; `MetagameHeroReloader` no longer calls `UpdateSkills`; **`LokrPatch`** handles remaining dirty data. |
| [`../../LokrCharacterLoader/docs/patches.md`](../../LokrCharacterLoader/docs/patches.md) | Content/reload patches — **not** base-game bug fixes. Do not move defensive guards there unless they are content-pipeline specific. |
| [`../../docs/unit-load-path.md`](../../docs/unit-load-path.md) | How `UnitDefinition.defaultSkill` and hero skills reach runtime units. |

## Candidate future patches (not implemented)

Documented here as reminders; implement in `LokrPatch` when prioritized:

- **`UnloadAsset can only be used on assets`** — spam during ability reload
  when synthetic `TextAsset` wrappers are torn down (see ability loader patches
  in `LokrCharacterLoader`). Fix belongs at the unload call site or a guard
  patch, not in content registration.
