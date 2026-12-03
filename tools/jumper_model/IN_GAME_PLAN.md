# Putting the new jumping spider model into the game

Plan written 2 Dec. Updated 3 Dec: most of it shipped in 1.13.0. What is left is under **Still to do**.

## Where it ended up

The plan below was to dress the bunker-spider-based jumper in the new model. Partway through, the jumper became **an enemy of its own** instead (`JumpingSpiderAI`, registered through LethalLib in `src/JumpingSpider/JumpingSpiderEnemy.cs`), and the old bunker-spider jumper was removed. So the new model is not hung on a bunker spider any more: it is the jumper's only look.

- **Model:** `JumperModel` in `src/Plugin.cs` reads `jumper_spider.obj` and `jumper_parts.txt` from next to the DLL (both in `assets/`, written by `export_game.py`). It builds the 30 parts as bones of one skinned mesh, coloured from a small palette picture, with three materials (dull, glossy, eye glints) copied from the game's bunker spider material with its pictures taken off. `WearOn` puts it on the jumper at scale 0.84.
- **Legs:** `SpiderLegs` in `src/JumpingSpider/JumpingSpiderLegs.cs`. Eight legs, feet placed on the ground by a ray, hip swing plus a two-piece knee bent to reach the foot, steps lifted in an arc, two alternating sets of four. Every game works them out for itself; nothing extra is sent.
- **Body movement and poses:** `SpiderLife` in `src/JumpingSpider/JumpingSpiderLife.cs`, with the leg poses in `SpiderLegs.Bend`.

## Recommendation (settled)

Give the new model **its own eight legs, moved by the mod**. Chosen and built (see Decisions).

## The two ways to do it

| | New skin on the game's rig | Our own eight legs (chosen) |
|---|---|---|
| Legs | The game's 12 leg targets and stepping | 8 legs matching the model |
| Today's leg problems (lag and snap, twitching) | Stay | Replaced by code we control fully |
| Fit | 12 game legs onto 8 model legs, different proportions | Exact |
| Work | Less | More, mostly legs and poses |

## Stages

1. **Prepare the model.** Done. The hair was thinned (`HAIR = .165` in `make_jumper.py`) and each part is exported in its own local space with its joint, parent and leg end in `jumper_parts.txt`. The shipped OBJ has 16,682 triangles, 5,554 of them in the hair colours. That is more than the 14,000 aimed for, because the feelers were later made thicker and furrier (`PALP_HAIR = .80`).
2. **Show it in game, standing still.** Done. Size settled at 0.84 (`JumperModel.WearScale`). Corners are smoothed in the export so the game does not draw a dark line along every facet.
3. **Replace the body.** Done differently: the model is worn by the new `JumpingSpiderAI` enemy (`JumperModel.WearOn`), so there is no bunker spider mesh to hide and the game's `abdomen` and `mouthTarget` are not used. Held prey sits at the model's own mouth (`JumpingSpiderCarry.cs`).
4. **Walking legs.** Done (`SpiderLegs.Tick`).
5. **Poses.** Done, all in code:
   - standing and turning to watch you (`JumpingSpiderAI.Update`, `SpiderLife`)
   - greeting wave with one front leg (`SpiderLegs.Wave`, `SpiderLife`)
   - rear-up and leap (`TellW`, `AirW` in `SpiderLegs`)
   - latched on a head (`LatchW`, `JumpingSpiderLatch.cs`)
   - carrying and eating prey (`JumpingSpiderCarry.cs`, `JumpingSpiderHunt.cs`)
   - clinging to a trunk (`PerchW`, `JumpingSpiderTrees.cs`)
   - death: legs back to rest and the model turned on its back (`JumpingSpiderAI.KillEnemy`)
6. **Finish.** Partly done. Readme and changelog cover the new jumper (1.13.0 entry). Host and joiner checks were done with two games. The setting to switch back to the old look is dropped, as is an arachnophobia-mode look (below). The rest is under Still to do.

## Dropped

- **A setting to switch back to the old look.** Since 1.13.0 the jumper is its own creature and the old bunker-spider jumper has been removed, so there is no bunker spider rig to switch back to, and the jumper's poses only exist on the new model's parts.
- **An arachnophobia-mode look.** The game's arachnophobia setting does nothing to the jumper, and that is on purpose: anyone who downloads a spider mod is not likely to be afraid of spiders.

## Still to do

- **Several jumpers at once (frame rate).** The model is drawn as one mesh per jumper to keep it cheap. Up to 5 can turn up in a day (`JumpingSpiders`), but a frame-rate check with several in view has not been done.
- **Bigger lobbies.** Not yet checked with more than two players.
- **Leftover code in `JumperModel`.** From the stage 2 test, unused now: `MaterialFor`, the `previews` list, and the per-part meshes `Load` still builds (`Part.Mesh`, only the merged mesh is drawn). `Create` only calls `CreateMerged`.

## Risks and unknowns (as of 3 Dec)

- **Materials:** settled. Flat colours with mottled shading from the palette, glossy eyes with glowing glints.
- **Legs:** built and tuned. The step settings are at the top of `JumpingSpiderLegs.cs`.
- **Trunks and heads:** redone for the new shape (the perch and latch poses above).
- **Other mods:** the jumper is no longer a bunker spider underneath, so mods that reskin the bunker spider should not reach it. Not tested.

## Decisions

1. Own eight legs or a new skin on the game's rig? **Own eight legs.**
2. Release 1.13.0 first with the old look, or hold it for the new model? **Held: 1.13.0 shipped with the new model**, as a new creature replacing the old jumper.
3. Less hair, as in stage 1? **Yes.**
