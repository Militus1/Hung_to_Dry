# Hung to Dry

In this mod a bunker spider doesn't kill you straight away. It wraps you in silk, hangs you up and leaves you there while a timer runs down, and your friends have to come and get you.

## What happens when you get bitten

The venom takes a few seconds. You stumble, your screen goes funny and you can hear your heart going. Then you drop and the spider wraps you up. If you've got company, it may just bite you instead. You can still look around from inside the cocoon, but you can't move, and you can see how long you've got.

Someone needs to stand by the cocoon and hold E to cut you down. A knife is quicker. Once you're free, monsters leave you alone for a few seconds. If nobody makes it in time you die, and your body stays up there until someone cuts it down.

The spiders don't all behave the same way. Some walk around, some sit and wait, some follow you, and a few you won't see until it's too late. They aren't always where you'd look for them either. I'll leave the rest for you to run into.

## The tarantula

Out on the moons there's a big hairy one that lives in a rocky burrow. From 6 PM it goes out looking for you. It doesn't wrap anyone. It bites, drags you home and eats you if nobody comes. Your crew can make it let go by hitting it, or by shining a torch in its eyes after dark.

## The trapdoor spider

On some moons the burrows hold a trapdoor spider instead. It waits under a hinged lid and strikes when anything touches the edge.

## The orb weaver

In the big rooms inside, a spider sits in the middle of a huge web. Walk into the web and it comes for you, wraps you in silk and hangs you up. It also listens: run, walk or talk underneath and it drops on you, so crouch and stay quiet to get past.

## The ogre-faced spider

Indoors, look up at the doorways and dark corners. If you walk under one, it drops a net over your head. You can't see and you start to suffocate until you tear it off, and your crew can help.

## The jumping spider

![A jumping spider in a Santa hat waving from a dancing employee's head, with snow, presents and a Christmas tree](https://raw.githubusercontent.com/Militus1/Hung_to_Dry/main/images/jumping_spider_christmas.png)

This one's friendly. It hangs about outside, says hello to the crew, hunts manticoils and takes tulip snakes off people. Sometimes it rides around on your head. Don't charge at it, because it will rear up and hiss at you. If you hit it, it remembers for a while. If tulip snakes haul you into the sky, it'll try to get you back.

Look after it and it can join the crew. It can pick up a few tricks, it likes being given things, and it makes itself a place to sleep on the ship. In time it may even bring a friend home.

## Playing with friends

If a client is on a different version from the host, the client and the host both get a warning showing the two version numbers. In the host's lobby the client plays by the host's settings. The client's own config file isn't touched, and their keys, camera and display settings stay as they were.

## Other mods

- Some mods add bunker spiders built on the game's own one, like Boom Variants' Wangerd or Wesley's Infected Bunker Spider. They behave the way their authors made them unless you turn on `BehaviouralOverride`, and then they wrap people too. Their acid and spikes won't hurt anyone they've caught.
- Boom Variants' other spiders (Garnice, Velvet, Palnij and the Kabos) run on Boom's own code, so I leave them alone. Velvet's webs don't hold someone who's already wrapped.
- The jumping spider can get around [Wider Ship Mod](https://thunderstore.io/c/lethal-company/p/mborsh/Wider_Ship_Mod/) and [2 Story Ship](https://thunderstore.io/c/lethal-company/p/MelanieMelicious/MelanieMelicious_2_sToRy_ShIp__works_w_Wider_Ship_Mod/), and ride on top of the Company Cruiser.
- [Fair AI](https://thunderstore.io/c/lethal-company/p/TheFluff/FairAI/) turrets won't shoot wrapped players, same as the normal turrets.
- Other spider mods, such as SpiderPositionFix, work alongside this mod. Their spider changes are adjusted so wrapping, hanging and the special spiders still behave.
- [LunarConfig](https://thunderstore.io/c/lethal-company/p/Crafty/LunarConfig/) works with it. If you change the jumping spider's spawn weight on a moon (from 30) or its Max Count (from 3) there, your number is used, and a changed weight also skips the daily spawn chance.
- Please don't use it with LethalBots. The two don't work together.
- With NavMeshInCompanyRedux installed, I've seen spiders indoors lose their way.

## What you need

BepInEx, [LethalLib](https://thunderstore.io/c/lethal-company/p/Evaisa/LethalLib/), [DawnLib](https://thunderstore.io/c/lethal-company/p/TeamXiaolan/DawnLib/) and [InputUtils](https://thunderstore.io/c/lethal-company/p/Rune580/LethalCompany_InputUtils/). Your mod manager will grab them for you. DawnLib is what the festive hats use.

## Settings

The config file is `BepInEx/config/Militus.HungToDry.cfg`, and it shows up after you've run the game once. If you have [LethalConfig](https://thunderstore.io/c/lethal-company/p/AinaVT/LethalConfig/) you can change the main settings from the in-game menu. These are the ones people usually want:

| Setting | Default | What it does |
|---|---|---|
| `SecondsHangingBeforeDeath` | 45 | How long you last in the cocoon |
| `CutDownSeconds` | 4 | How long it takes to cut someone free |
| `VenomSeconds` | 8 | Time between the bite and dropping (0 = wrapped instantly) |
| `VenomedCutMultiplier` | 3 | How much longer cutting takes if you've been bitten too |
| `KnifeCutMultiplier` | 0.5 | Cutting with a knife takes this share of the time |
| `ShovelDigMultiplier` | 0.5 | Digging a buried friend out with a shovel takes this share of the time |
| `ImmunitySeconds` | 10 | How long monsters ignore you after a rescue |
| `EmergencyReleaseKey` | false | Lets you free yourself with F9 if something breaks |
| `BehaviouralOverride` | false | Other mods' bunker spiders wrap people too (see Other mods) |
| `TarantulaReplacesTrapdoor` | true | Turn off to get the old trapdoor spider back |
| `TarantulaHuntHour` | 18 | When the tarantula comes out to hunt (24 = never) |
| `ClassicLook` | false | The jumping spider's first, simpler model |
| `OwnTrapdoorSpider` | true | The real trapdoor spider in its burrow. Off = the tarantula holds every burrow |
| `Consent` (under `Stats`) | Unset | Play stats: Yes or No. Unset means the main menu asks you (see Play stats) |

[All the settings](https://github.com/Militus1/Hung_to_Dry/blob/main/SETTINGS.md) | [Changelog](https://github.com/Militus1/Hung_to_Dry/blob/main/CHANGELOG.md)

## Play stats (optional)

The first time you start the game with this version, a box on the main menu asks if you want to share anonymous play stats with me, so I can tune the spiders. Nothing is recorded or sent unless you press **Yes**. The mod works the same either way. If what's collected changes, the box asks people who said Yes once more, and nothing is sent until they answer.

If you say yes, it sends one small summary after each day: the date, the mod and game version, moon, weather, how long the day lasted, group size and whether you were the host; which kinds of spider showed up and which caught people; rescues and deaths while wrapped; tarantula pounces that hit or missed; a few things the jumping spider did; this mod's errors (which part of the code, not the error text) and your frame times; which of the mods it has extra support for are installed, and whether a bigger-lobby mod (MoreCompany or BiggerLobby) is; and which of this mod's settings you've changed, with the value for switches, numbers and choices.

Each summary also carries a random code, so I can count how many different players there are each day. Your computer makes a random secret once and keeps it; the code is only a scrambled mix of that secret and the date, and the secret never leaves your computer. So the code is different every day, and the codes of two days can't be linked to each other or to you. Choosing No deletes the secret.

It doesn't send your name, Steam ID, IP address or any hardware details, where anyone was standing, chat or anything you typed. It goes to a Google Sheet of mine. Like any web request, Google sees your IP address; it isn't put in the sheet.

A copy of everything sent is kept in `BepInEx/config/HungToDry-stats/sent/` so you can read it. You can change your answer any time with **Stats > Consent** in the config or LethalConfig. The answer is yours alone: the host's settings don't change it, and a modpack's config can't say yes for you.

## For modders

If you want your mod to work with this one, there's a public API so you don't have to poke at the internals. [API.md](https://github.com/Militus1/Hung_to_Dry/blob/main/API.md) has what's in it and a soft-dependency example you can copy.

## What's coming next

Planned features, known issues and past releases are on the public [Trello board](https://trello.com/b/zuv0rovF/hung-to-dry).

## Questions, ideas and showing off

Got a question, a suggestion, or a good Bob story? Join the [GitHub Discussions](https://github.com/Militus1/Hung_to_Dry/discussions), or join me on discord and share your issues or stories directly https://discord.gg/uFEHsZvPYF

## Found a bug?

[Open an issue on GitHub](https://github.com/Militus1/Hung_to_Dry/issues/new/choose) and attach your log (`BepInEx/LogOutput.log` in your r2modman profile folder). Tell me your version and whether you were hosting or joining.

## Credits

Made by Militus, with AI assistance (Claude) for the code, models, textures and art. Designed and tested by hand.
