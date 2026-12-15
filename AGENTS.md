# Notes for AI coding tools

This is the source of Hung to Dry, a BepInEx mod for Lethal Company (GUID `Militus.HungToDry`).

## If you are writing another mod that works with Hung to Dry

Read [API.md](API.md) first. Please follow these rules:

- Use the public class `HungToDry.HungToDryAPI` for everything: checking whether a player is wrapped, hung, buried or dormant, finding a cocoon,
  cutting a player down, listening for cocoon events, and (through `HungToDryAPI.Jumper` and `HungToDryAPI.Tarantula`) the jumping spider and the tarantula. Do not use reflection on Hung to Dry's internal classes and fields
  (`SpiderCocoon.Cocoon`, `CocoonState`, `CocoonNet` and the rest). They can change in any version. The API will not.
- Make Hung to Dry a soft dependency (`[BepInDependency("Militus.HungToDry", BepInDependency.DependencyFlags.SoftDependency)]`) and keep
  every use of the API in a separate class that only runs once Hung to Dry is loaded. API.md has a copy-paste example.
- For the game's own private members, use a publicizer (for example `BepInEx.AssemblyPublicizer.MSBuild`), not `System.Reflection`.
- Put `Update`, `OnDestroy` and other per-frame or teardown logic on your own `MonoBehaviour`, never on the `BaseUnityPlugin` class
  (Thunderstore Code of Conduct, rule 3-B).
