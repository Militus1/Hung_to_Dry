# Hung to Dry API

> **Good practice for mods using Hung to Dry**
>
> Thank you for supporting Hung to Dry! A few friendly requests that keep both our mods working well together:
>
> - **Use `HungToDryAPI`, not reflection on our internals.** Our internal classes and fields can change in any version. This API won't.
> - **Use a publicizer for the game's private members** (for example `BepInEx.AssemblyPublicizer.MSBuild`), not `System.Reflection`.
> - **Put `Update`, `OnDestroy` and other per-frame or teardown logic on your own `MonoBehaviour`**, never on your `BaseUnityPlugin` class.
>   The plugin's GameObject can be destroyed after loading (Thunderstore Code of Conduct, rule 3-B).

Hung to Dry has a small public API so other mods can react to cocoons without reaching into its private code.
Everything is in one class, `HungToDry.HungToDryAPI`, in `HungToDry.dll`. The jumping spider part is the nested class `HungToDryAPI.Jumper` and the tarantula's is `HungToDryAPI.Tarantula` (both below). These names are kept stable: later versions
only add to them, and `HungToDryAPI.ApiVersion` goes up by one when they do.

Hung to Dry's BepInEx GUID is `Militus.HungToDry`.

## What you can ask

All of these give the same answer on every player's game.

| Call | True when |
|---|---|
| `IsWrapped(player)` | the player is alive and wrapped: carried, hanging, lying where a spider dropped them, or buried |
| `IsHung(player)` | their cocoon is hanging up and the death timer is running |
| `IsOnGround(player)` | a spider dropped them (it was hit while carrying them) and they lie on the ground |
| `IsBuried(player)` | a trapdoor spider dragged them underground |
| `IsDormant(player)` | they died in the cocoon, and it still hangs there unopened |
| `GetCocoonPosition(player)` | gives the cocoon's position (the dig spot if buried), or `null` if they have no cocoon |
| `GetWrappedPlayers()` | gives a new list of every wrapped player |

## What you can do

`CutDown(player)` cuts the cocoon down, digs a buried player out, or opens a dormant cocoon, the same as a teammate
holding the cut-down key. It is sent to the host, which checks it like a player's own cut-down. A joiner's request
only goes through if the cocoon is the joiner's own, is held by a spider the joiner's game owns, or is close to the
joiner's player. The host may cut any cocoon. A cocoon with a mask trap springs its Masked instead, as usual.

It returns `false` when the player has no cocoon or there is no network session. `true` means the request was sent,
not that the host accepted it. Listen for `OnCutDown` to see the result.

## Events

These are raised on every player's game, on Unity's main thread. Each one passes the `PlayerControllerB`.

| Event | When |
|---|---|
| `OnWrapped` | a player was wrapped |
| `OnHung` | a wrapped player's cocoon was hung up |
| `OnCutDown` | a wrapped player got out alive: cut down, dug out, struggled free, or recovered because no spider came for them |
| `OnCocoonDied` | a wrapped player died in their cocoon |

If your handler throws, Hung to Dry logs it and carries on with the other listeners.

## The jumping spider: `HungToDryAPI.Jumper`

The jumping spider ("jumper") has its own nested class, `HungToDryAPI.Jumper`. A jumper is an `EnemyAI`, so every call takes
or gives an `EnemyAI`. The **pet** is the stowaway the crew has named (Bob, by default). Out on a moon it is a jumper like
any other. Aboard the ship it is not an enemy: it has a name and a position but no `EnemyAI`.

**Which side does it run on?** Queries and events work on every player's game. Requests (`HopOff`, `LeaveAlone`) work on the
**host only** and return `false` on a joiner's game. `AddNoLandingZone` is stored on any game but only has an effect on the host.

### Queries (every player's game)

| Call | Gives |
|---|---|
| `Jumper.IsJumper(enemy)` | true if the enemy is a jumping spider |
| `Jumper.GetAll()` | a new list of every jumper enemy right now, dead ones included |
| `Jumper.GetActivity(jumper)` | a `JumperActivity` (see below); `Idle` for anything that is not a jumper |
| `Jumper.GetRiddenPlayer(jumper)` | the player whose head this jumper is riding, or `null` |
| `Jumper.IsBeingRidden(player)` | true if a jumper rides this player: a wild one, or the pet leaving the airlock with them |
| `Jumper.GetRider(player)` | the jumper enemy riding this player, or `null` (also `null` for the pet's airlock ride after the crew is fired) |
| `Jumper.PetName` | the pet's name, or `""` when the crew has no named jumper |
| `Jumper.IsPet(enemy)` | true if the enemy is the named pet, out on the moon |
| `Jumper.GetPet()` | the pet's enemy on the moon; `null` when there is no pet or it is aboard the ship |
| `Jumper.IsPetAboard` | true if the pet is the stowaway aboard the ship (or on its short trips to and from it) |
| `Jumper.GetPetPosition()` | the pet's position on the moon or aboard, as `Vector3?`; `null` when there is no pet or it is out of sight in stealth |
| `Jumper.GetFavourite()` | the pet's favourite crew member (alive or dead), or `null` |
| `Jumper.IsMourning` | true while the pet is aboard the ship, sad that its favourite has died (added in `ApiVersion` 4) |
| `Jumper.GetThreatenedPlayer(jumper)` | the player this jumper is putting a threat display on (rearing up at someone who rushed it), or `null` (added in `ApiVersion` 4) |

`JumperActivity` values: `Idle`, `Greeting`, `Warning` (rearing up before a lunge), `Leaping` (a hop or climb, or just landed),
`Helping` (going to pull a tulip snake off a player), `Hunting`, `Eating`, `Riding` (on a player's head), `Perched`, `Dancing`,
`Hiding`, `Threatening`, `Annoyed`, `Dead`. New values are only ever added at the end, so don't assume the list is complete.

### Requests (host only)

| Call | What it does |
|---|---|
| `Jumper.HopOff(player)` | a jumper riding this player, or about to hop on, gets off, and stays away for a few minutes. The pet's airlock ride is not affected. Returns `false` on a joiner's game or when no jumper was involved. |
| `Jumper.LeaveAlone(creature, leave = true)` | jumpers stop hunting this creature (manticoils, snare fleas, and tulip snakes they would pull off a player). Pass `false` to allow it again. A pounce already in the air still lands. Returns `false` on a joiner's game. |
| `Jumper.AddNoLandingZone(test)` | jumpers will not choose to leap to any spot where `test(Vector3 landingSpot)` returns true. It covers hops, pounces and planned leaps, but not walking in or dropping off a player's head. Called often, so keep it cheap. A test that throws counts as "not here". Kept until removed. |
| `Jumper.RemoveNoLandingZone(test)` | takes away a test added with `AddNoLandingZone`. Keep the same delegate instance. |

`LeaveAlone` entries are forgotten when the lobby ends, and creatures from earlier moons are dropped on the next call.

### Events (every player's game, Unity's main thread)

They are raised once per change, checked once a frame. A handler that throws is logged, and the other listeners still run.

| Event | Passes | When |
|---|---|---|
| `Jumper.OnActivityChanged` | `EnemyAI`, `JumperActivity` | a jumper started doing something else |
| `Jumper.OnRideStarted` | `PlayerControllerB` | a jumper got on to that player's head |
| `Jumper.OnRideEnded` | `PlayerControllerB` | the jumper got off that player's head |
| `Jumper.OnPetNamed` | `string` name | the crew has a pet with this name: newly named, renamed, loaded from the save, or heard of on joining |
| `Jumper.OnPetLost` | `string` name | the pet is gone: it died or was left behind, or the crew was fired |
| `Jumper.OnFavouriteChanged` | `PlayerControllerB` | the pet has a new favourite (`null`: none now, or they are not in this game) |
| `Jumper.OnPounce` | `EnemyAI` jumper | a jumper crouched and launched itself at prey |
| `Jumper.OnThreatDisplay` | `EnemyAI` jumper, `PlayerControllerB` | a jumper started a threat display (rearing up) at this player, who rushed it |
| `Jumper.OnMourningStarted` | `PlayerControllerB` favourite | the pet is sad about its favourite's death and waits by the body or the doors |
| `Jumper.OnMourningEnded` | `PlayerControllerB` favourite, or `null` | the pet stopped mourning: it cheered up, the favourite was revived, or the crew was fired |

These four were added in `ApiVersion` 4 (check `HungToDryAPI.ApiVersion >= 4` before using them) and work on every player's game.

**Host-only events.** Two more events are raised on the **host's game only**, because only the host knows the prey or the fetched item. They never fire on a joiner's game:

| Event | Passes | When |
|---|---|---|
| `Jumper.OnPreyCaught` | `EnemyAI` jumper, `EnemyAI` prey | a jumper caught something: the prey it pounced on, or a tulip snake it pulled off a player. This is the moment of the catch, so the prey may take a moment to die. |
| `Jumper.OnFetchDelivered` | `GrabbableObject` item | the pet fetched something and left it in the ship |

There is no separate "mood changed" event: `OnActivityChanged` is the one for that.

### Example

```csharp
// Keep this in your soft-dependency support class (see the next section).
HungToDryAPI.Jumper.OnPetNamed += name => Debug.Log("The crew's jumper is " + name);
HungToDryAPI.Jumper.OnRideStarted += p => Debug.Log(p.playerUsername + " has a jumper on their head");

// Host only: make jumpers leave my custom enemy alone, and never land inside my no-go box.
if (HungToDryAPI.Jumper.LeaveAlone(myEnemy)) Debug.Log("jumpers will ignore it");
HungToDryAPI.Jumper.AddNoLandingZone(at => myBox.bounds.Contains(at));

// Any game: is somebody carrying a jumper right now?
foreach (PlayerControllerB p in StartOfRound.Instance.allPlayerScripts)
    if (HungToDryAPI.Jumper.IsBeingRidden(p)) Debug.Log(p.playerUsername + " is being ridden");
```

## The tarantula: `HungToDryAPI.Tarantula`

Added in `ApiVersion` 3. Check `HungToDryAPI.ApiVersion >= 3` before you use it, in a class of its own as shown below.

A tarantula is an `EnemyAI`. Its bite is venom, not web: a bitten player stumbles, collapses, is dragged to the burrow
and is eaten when the time there runs out. A collapsed player also counts for `IsWrapped` and `OnWrapped` above.

### What you can ask (same answer on every player's game)

| Call | Gives |
|---|---|
| `IsTarantula(enemy)` | whether this enemy is a tarantula |
| `GetAll()` | a new list of every tarantula, dead ones included |
| `GetActivity(tarantula)` | what it is doing, as a `TarantulaActivity` (below) |
| `GetHealth(tarantula)`, `FullHealth` | its health now, and an unhurt one's |
| `GetBurrowPosition(tarantula)` | where its burrow is, or `null` |
| `GetVictim(tarantula)` | the player in its jaws (dragged or held), or `null` |
| `GetCaptor(player)` | the tarantula that has them in its jaws, or `null` |
| `GetVenomState(player)` | `None`, `Stumbling`, `Collapsed`, `HeldAtBurrow`, `LetGo` or `PulledOut` |
| `GetBurrowSecondsLeft(player)` | seconds before they are eaten, or `-1` when not held |
| `IsTugOfWar(player)` | whether the last seconds tug of war over their head is on |
| `GetTugGrip(player)` | `1` = head in its fangs, `0` = torn free, `-1` when there is none |
| `TerritoryRadius` | how far round a burrow calm big predators keep out, in metres; `0` when switched off |
| `IsInTerritory(spot)` | whether that spot is inside a live tarantula's territory |

`TarantulaActivity` is one of `Idle`, `Lurking` (at its burrow), `Returning`, `Hunting`, `RearingUp`, `Leaping`,
`Fetching`, `Dragging`, `Holding`, `Retreating`, `Fighting` (a jumping spider) or `Dead`. New values of either list may
be added at the end, so give your `switch` a `default`. A player who joins in the middle of a bite is not told about it.

### What you can ask it to do (host only)

These return `false` on a joiner's game.

| Call | Does |
|---|---|
| `LetGo(player)` | the tarantula that bit them gives them up and backs off. The venom still has to wear off |
| `SendHome(tarantula)` | it drops what it is doing and goes home; it can set out again after a little while. `false` while it is dead or fighting |
| `LeaveAlone(player)` | tarantulas do not see, chase or pounce on them. `LeaveAlone(player, false)` allows it again. Forgotten when they leave the lobby |
| `AddNoHuntZone(test)` | `test` is a `Func<Vector3, bool>` given a player's position; no hunting of players where it returns `true`. `RemoveNoHuntZone(test)` takes it away. These two return nothing |

### Territory (call on every player's game)

Calm eyeless dogs, forest keepers, baboon hawks and feiopars walk round a tarantula's burrow. If your mod has one that
shouldn't, call `IgnoreTerritory(monster)`; `IgnoreTerritory(monster, false)` undoes it. A monster is steered by whichever
game owns it, and that can change, so call it on every player's game.

### Events (every player's game, main thread)

| Event | Passes | When |
|---|---|---|
| `OnActivityChanged` | `EnemyAI`, `TarantulaActivity` | it started doing something else |
| `OnBitten` | `PlayerControllerB` | they were bitten |
| `OnCollapsed` | `PlayerControllerB` | they went down |
| `OnHeld` | `PlayerControllerB` | they are held at a burrow and the time is running |
| `OnLetGo` | `PlayerControllerB` | it let them go |
| `OnPulledOut` | `PlayerControllerB` | a crewmate pulled them out |
| `OnRecovered` | `PlayerControllerB` | the bite is over and they are alive |
| `OnEaten` | `PlayerControllerB` | it ate them |
| `OnReprieved` | `PlayerControllerB` | they won the tug of war alone: still held, with more time (torn free by two fires `OnLetGo`) |
| `OnFlicked` | `PlayerControllerB` | a badly hurt tarantula flicked them flying; they get up where they land |

```csharp
HungToDryAPI.Tarantula.OnHeld += player =>
    UnityEngine.Debug.Log($"{player.playerUsername} has {HungToDryAPI.Tarantula.GetBurrowSecondsLeft(player):0} s left!");
```

## Using it as a soft dependency

With a soft dependency, your mod still loads when Hung to Dry isn't installed. Reference `HungToDry.dll` when you
compile, but don't ship it. Keep every use of the API in a class of its own, and only call into that class once
you know Hung to Dry is loaded. Then .NET never needs to load `HungToDry.dll` when it isn't there.

```xml
<!-- your .csproj -->
<Reference Include="path\to\HungToDry.dll" Private="false" />
```

```csharp
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Bootstrap;
using GameNetcodeStuff;
using HungToDry;

[BepInPlugin("you.YourMod", "Your Mod", "1.0.0")]
[BepInDependency("Militus.HungToDry", BepInDependency.DependencyFlags.SoftDependency)]
public class YourPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        if (Chainloader.PluginInfos.ContainsKey("Militus.HungToDry")) HungToDrySupport.Hook();
    }

    // Use this from your own code: it is false when Hung to Dry is missing.
    public static bool PlayerIsWrapped(PlayerControllerB p) => HungToDrySupport.Loaded && HungToDrySupport.IsWrapped(p);
}

// Every use of HungToDryAPI lives here.
internal static class HungToDrySupport
{
    internal static bool Loaded;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Hook()
    {
        Loaded = true;
        HungToDryAPI.OnWrapped += p => UnityEngine.Debug.Log(p.playerUsername + " was wrapped");
        HungToDryAPI.OnCutDown += p => UnityEngine.Debug.Log(p.playerUsername + " got out");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool IsWrapped(PlayerControllerB p) => HungToDryAPI.IsWrapped(p);
}
```

Write the GUID as the text `"Militus.HungToDry"` in the attributes. Don't use `HungToDryAPI.PluginGuid` there, so your
plugin class never mentions a Hung to Dry type.

## For mods that used the private names

Older compat code reflected on `SpiderCocoon.Cocoon.Active`, `CocoonState.Player/Hung/Buried`, `Cocoon.LyingOnGround`
and `CocoonNet.RequestRelease`. Those still work for now, but they are internal and may change without warning.
Please move to the calls above:

| Before | Now |
|---|---|
| `Cocoon.Active` contains the player | `IsWrapped(player)` |
| loop over `Cocoon.Active` | `GetWrappedPlayers()` |
| `CocoonState.Hung` | `IsHung(player)` |
| `CocoonState.Buried` | `IsBuried(player)` |
| `Cocoon.LyingOnGround(state)` | `IsOnGround(player)` |
| `CocoonNet.RequestRelease(id, true)` | `CutDown(player)` |
