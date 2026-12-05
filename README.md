# Hung to Dry

**Bunker spiders don't kill you. They wrap you in silk and hang you up, and the clock starts.**

Get bitten and the venom takes hold: you stumble, your vision warps, your heart pounds. Get caught and you're wrapped in a cocoon and left hanging, able to look around but not to move. Your crew has a limited time to cut you down. Get it wrong and you don't come back.

It turns the bunker spider from a monster you avoid into a monster you have to deal with, and a death into a rescue you have to pull off together.

## How it plays

- **The bite:** venom spreads before it drops you. You can't outrun it for long, and a venomed player is slower to help anyone else.
- **The cocoon:** you hang, watching through a camera, with a visible countdown.
- **The rescue:** stand by a cocoon and hold the cut-down key (E by default) to free a teammate. A knife is faster. Someone who has just been freed is left alone by monsters for a few seconds.
- **No time left:** the person in the cocoon dies, and the body stays hanging until it is cut down.

## Not every spider is the same

Some patrol, some wait, some stalk you, and some never show themselves until it's too late. Keep an eye on what else is lurking around a hanging victim, and don't assume a spider that has gone quiet has gone away. Spiders don't always wait where you expect them, either. The rest is better found out by playing.

## The jumping spider

![A jumping spider waving from a dancing employee's head](https://raw.githubusercontent.com/Militus1/Hung_to_Dry/main/images/jumping_spider.png)

Not everything with eight legs is out to get you. The jumping spider roams outside, greets the crew, hunts manticoils and picks tulip snakes off anyone who brings one near. It might even ride on your head for a bit. Be nice to it: hit it and it will tell you off.

## Playing with friends

**Everyone in the lobby needs the mod, on the same version.** If someone joins with a different version, the host and that player both see a warning with the two version numbers. When you join someone else's lobby, the host's gameplay settings replace yours for as long as you are in it, so everyone plays by the same rules. Your own config file is never changed, and your values come back when you leave. Your keys, camera and display settings stay yours.

## Requirements

BepInEx, [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/) and [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) (a mod manager installs them for you). DawnLib is needed for the festive hats.

## Settings

Everything can be tuned in `BepInEx/config/Militus.HungToDry.cfg` (it appears after the first run). With [LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) installed (optional), the main settings are in the in-game menu too.

| Setting | Default | What it does |
|---|---|---|
| `SecondsHangingBeforeDeath` | 45 | How long a victim lasts in the cocoon |
| `CutDownSeconds` | 4 | How long you hold the key to free someone |
| `VenomSeconds` | 8 | Time between the bite and collapsing (0 = wrapped instantly) |
| `VenomedCutMultiplier` | 3 | How many times longer a venomed player takes to cut a friend down |
| `KnifeCutMultiplier` | 0.5 | Cutting a friend down with a knife takes this share of the time |
| `ShovelDigMultiplier` | 0.5 | Digging a buried friend out with a shovel takes this share of the time |
| `ImmunitySeconds` | 10 | How long a rescued player is left alone by monsters |
| `EmergencyReleaseKey` | false | Turn on to free yourself with F9 if something goes wrong |

[Full list of settings](https://github.com/Militus1/Hung_to_Dry/blob/main/SETTINGS.md) | [Changelog](https://github.com/Militus1/Hung_to_Dry/blob/main/CHANGELOG.md)

## Found a bug?

[Open an issue on GitHub](https://github.com/Militus1/Hung_to_Dry/issues/new/choose) and include your log (`BepInEx/LogOutput.log` from your r2modman profile folder). Say which version you have and whether you were the host or a client.

## Credits

Made by Militus, with AI assistance (Claude) for the code. Designed and tested by hand.
