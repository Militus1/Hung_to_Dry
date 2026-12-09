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
Everything is in one class, `HungToDry.HungToDryAPI`, in `HungToDry.dll`. These names are kept stable: later versions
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
