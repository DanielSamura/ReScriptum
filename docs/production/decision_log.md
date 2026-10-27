# ReScriptum – Decision Log

Only decisions confirmed by the project owner go in the "Confirmed" table. Suggestions stay in "Proposals" until approved.

## Confirmed

| Area | Decision |
|---|---|
| Engine | Unity 6, Universal 2D template, C# |
| Genre / view | 2D Action RPG, side view with platforming; combat, Eleanor's story and exploration matter more than jump precision |
| Visual direction | HD 2D illustrated dark fantasy, anime-inspired character design; not pixel art by default |
| Animation | Cutout/skeletal as primary method, frame-by-frame for key attacks, finishers, transformations and boss moments |
| Art format | Layered Krita files per body part; PSD export for Unity 2D Animation if the import test succeeds; PNG for exported sprites, effects and backgrounds |
| Resolution / scale | Base 1920x1080, 100 pixels per unit |
| Controls | Keyboard + mouse: A/D move, Space jump, Left Shift dodge, left mouse button attack, right mouse button block/parry (later). No J/K keys. Gamepad supported through the same Input Actions |
| Stage 1 order | Combat prototype first: placeholder Eleanor, movement/jump/fall, one attack + damage, health, one simple enemy, dodge, feel check; parry/combos later |
| Process rule | Compile and run in Unity 6 after each small step; fix before building the next system on top |
| Vertical slice | Eleanor's last days in the Heavenly army; 10–15 minutes; must not reveal all reasons for her departure or her Angel of Death transformation |
| Eleanor in the slice | Rank-and-file soldier, blonde hair, blue eyes; archangel-level rank is earned over time |
| Hell in the slice | Fragmentation of Hell has not happened yet |
| Budget | Free tools only; no paid plugins, assets or services without approval |

## Open

- Slice story details (the "discovery", the mini-boss's position in the old Hell structure, how Lilith is hinted)
- Heavy attack input
- Final art import format (decided after the layered-character import test)

## Proposals (not approved)

- Slice working title "Last Watch" (placeholder)
- Starting feel values: coyote time ~0.1 s, jump buffer ~0.1 s, attack input buffer ~0.15 s, hit-stop 0.05–0.08 s (tune in testing)
