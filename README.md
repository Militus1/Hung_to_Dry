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

![A jumping spider in a Santa hat waving from a dancing employee's head, with snow, presents and a Christmas tree](https://raw.githubusercontent.com/Militus1/Hung_to_Dry/main/images/jumping_spider_christmas.png)

Not everything with eight legs is out to get you. The jumping spider roams outside, greets the crew, hunts manticoils and picks tulip snakes off anyone who brings one near. It might even ride on your head for a bit. Be nice to it: rush at it and it will rear up and hiss, hit it and it will tell you off.

## Playing with friends

**Everyone in the lobby needs the mod, on the same version.** If someone joins with a different version, the host and that player both see a warning with the two version numbers. When you join someone else's lobby, the host's gameplay settings replace yours for as long as you are in it, so everyone plays by the same rules. Your own config file is never changed, and your values come back when you leave. Your keys, camera and display settings stay yours.

## Other mods

- **Other mods' bunker spiders** that are built on the game's own bunker spider (such as Boom Variants' Wangerd or Wesley's Infected Bunker Spider) are left as their mod made them. Turn on `BehaviouralOverride` to have them catch and wrap players like this mod's spiders. Their own acid and spikes won't hurt someone they've caught.
- **Boom Variants' own spiders** (Garnice, Velvet, Palnij and the Kabos) don't catch and wrap players. They run their own spider code from Boom's library instead of the game's bunker spider, so Hung to Dry leaves them as their author made them. Velvet's webs don't hold someone who is already wrapped.
- **Ships and vehicles:** the jumping spider finds its way around [Wider Ship Mod](https://thunderstore.io/c/lethal-company/p/mborsh/Wider_Ship_Mod/) and [2 Story Ship](https://thunderstore.io/c/lethal-company/p/MelanieMelicious/MelanieMelicious_2_sToRy_ShIp__works_w_Wider_Ship_Mod/), and can ride on the roof of the Company Cruiser.
- **[Fair AI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/):** its turrets leave wrapped players alone, as the game's own turrets do.
- **LethalBots is not supported.** Hung to Dry is not compatible with LethalBots (AI bot players), so please don't use the two together.

## Requirements

BepInEx, [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/), [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) and [InputUtils](https://thunderstore.io/c/lethal-company/p/Rune580/LethalCompany_InputUtils/) (a mod manager installs them for you). DawnLib is needed for the festive hats, InputUtils for the act-scared key.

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
| `BehaviouralOverride` | false | Other mods' bunker spiders built on the game's own one catch and wrap like ours (see Other mods) |

[Full list of settings](https://github.com/Militus1/Hung_to_Dry/blob/main/SETTINGS.md) | [Changelog](https://github.com/Militus1/Hung_to_Dry/blob/main/CHANGELOG.md)

## For modders

Want your mod to work with Hung to Dry? Use the public API instead of reaching into the mod's internals.
[API.md](https://github.com/Militus1/Hung_to_Dry/blob/main/API.md) shows what it offers, with a copy-paste soft-dependency example.

## What's coming next

Planned features, known issues and past releases are on the public [Trello board](https://trello.com/b/zuv0rovF/hung-to-dry).

## Found a bug?

[Open an issue on GitHub](https://github.com/Militus1/Hung_to_Dry/issues/new/choose) and include your log (`BepInEx/LogOutput.log` from your r2modman profile folder). Say which version you have and whether you were the host or a client.

## Credits

Made by Militus, with AI assistance (Claude) for the code. Designed and tested by hand.
