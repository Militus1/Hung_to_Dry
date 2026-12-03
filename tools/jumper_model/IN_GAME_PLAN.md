# Putting the new jumping spider model into the game

Plan only, written 2 Dec. Nothing here has been built yet.

## Recommendation

Give the new model **its own eight legs, moved by the mod**, and hide the bunker spider's mesh on jumpers. The jumper keeps its brain, movement, hitbox and multiplayer behaviour. Only the look and the legs are replaced.

## The two ways to do it

| | New skin on the game's rig | Our own eight legs (recommended) |
|---|---|---|
| Legs | The game's 12 leg targets and stepping | 8 legs matching the model |
| Today's leg problems (lag and snap, twitching) | Stay | Replaced by code we control fully; still has to be tuned and seen in game |
| Fit | 12 game legs onto 8 model legs, different proportions | Exact |
| Work | Less | More, mostly legs and poses |

## What we already have

- **Model:** `approved\` (script, .blend, .fbx, .obj). Each leg segment is a separate object with its pivot at the joint.
- **Loading:** no Unity needed. The mod already reads `trapdoor_burrow.obj` from next to its DLL (`BurrowModel` in Plugin.cs: parts per object, one submesh per material), and that file ships in the package.
- **Hooks:** the game's spider exposes `spiderNormalMesh`, `meshContainer`, `abdomen`, `mouthTarget` and the leg arrays.

## Stages

Each stage ends with something to look at in game. We go on only after you have seen it.

1. **Prepare the model.** Cut the hair from about 22,700 triangles to about 4,000 (about 14,000 in total). Export each part in its own local space, with a small list of joint positions and which part hangs on which. (The current OBJ is not laid out that way.)
2. **Show it in game, standing still.** Load it next to a jumper and check size, facing, colours and glossy eyes on host and joiner. The size has to be measured against today's jumper.
3. **Replace the body.** Hide the bunker spider's mesh on jumpers and hang the new head, abdomen, eyes and feelers on `meshContainer`. Keep the game's `abdomen` and `mouthTarget` points working (webs, carrying prey).
4. **Walking legs.** Each leg: foot placed on the ground by a ray, the joints solved from hip to foot, steps lifted in an arc. Two groups of four alternate. Every game works the legs out for itself from the body position, so no extra network traffic.
5. **Poses.** In this order: standing and turning to watch you, greeting wave, rear-up and leap, latched on a head, carrying and eating prey, clinging to a trunk, death.
6. **Finish.** A setting to switch back to the old look, a test with several jumpers (frame rate), host and joiner checks, removal of test code, readme and changelog.

## Risks and unknowns

- **Materials:** how flat colours and glossy eyes look under the game's lighting is unknown until stage 2.
- **Legs:** this is the hardest part. Our own code removes the game's stepping, but it will need several rounds of tuning with your eyes on it.
- **Trunks and heads:** clinging and latching were tuned for the old shape and will need redoing.
- **Other mods:** mods that reskin the bunker spider may or may not affect jumpers; not checked.

## Decisions for you

1. Own eight legs (recommended) or a new skin on the game's rig?
2. Release 1.13.0 first with the old look, or hold it for the new model? I suggest releasing the new model separately, after 1.13.0. Note that 1.13.0 still has the rolled-back legs and test code to sort out first.
3. Less hair, as in stage 1: all right?
