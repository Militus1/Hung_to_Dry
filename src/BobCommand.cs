// The "bob" terminal command: type BOB at the ship's terminal to see the crew's named jumping spider at a glance (name, mood,
// favourite, hat). It only reads what the mod already tracks on every player's game; it changes nothing and has no settings.
using System;
using HarmonyLib;
using HungToDry;
using UnityEngine;

namespace SpiderCocoon
{
    internal static class BobCommand
    {
        internal const string Word = "bob";
        private static TerminalNode node;

        // true if the line the player just typed (the last textAdded characters on the screen) is exactly this command
        internal static bool IsTyped(Terminal t)
        {
            if (t == null || t.screenText == null) return false;
            if (t.currentNode != null && t.currentNode.acceptAnything) return false;    // a prompt that takes any answer: leave it alone
            string all = t.screenText.text;
            int n = t.textAdded;
            if (all == null || n <= 0 || n > all.Length) return false;
            return all.Substring(all.Length - n).Trim().ToLowerInvariant() == Word;
        }

        internal static TerminalNode Node()
        {
            if (node == null)
            {
                node = ScriptableObject.CreateInstance<TerminalNode>();
                node.name = "HungToDryBob";
                node.clearPreviousText = true;
            }
            node.displayText = Text() + "\n\n";
            return node;
        }

        internal static string Text()
        {
            if (!SpiderPet.Named) return "No jumping spider has been named yet.";
            string favourite = SpiderFavourite.Has && SpiderFavourite.Who.Length > 0 ? SpiderFavourite.Who : "nobody yet";
            string hat = HatWear.WornName;
            return "BOB, THE JUMPING SPIDER\n\n"
                + "Species:    Bobidippus regius\n"
                + "Mood:       " + Mood() + "\n"
                + "Favourite:  " + favourite + "\n"
                + "Hat:        " + (hat.Length > 0 ? hat : "none")
                + LearntText();
        }

        // the "Learnt:" part: what Bob has learnt by watching the crew (BobLearnt.cs). Left out when no kind of learning is switched on.
        private static string LearntText()
        {
            BobLearnt.Refresh();
            if (!BobLearnt.Any) return "";
            var lines = BobLearnt.Lines();
            if (lines.Count == 0) return "\nLearnt:     nothing yet";
            const int show = 8;   // about what the terminal screen holds
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < lines.Count && i < show; i++) sb.Append(i == 0 ? "\nLearnt:     " : "\n            ").Append(lines[i]);
            if (lines.Count > show) sb.Append("\n            ...and ").Append(lines.Count - show).Append(" more");
            return sb.ToString();
        }

        private static string Mood()
        {
            if (HungToDryAPI.Jumper.IsMourning) return "mourning" + (SpiderFavourite.Who.Length > 0 ? " " + SpiderFavourite.Who : "");
            EnemyAI pet = HungToDryAPI.Jumper.GetPet();
            if (pet != null) return Describe(HungToDryAPI.Jumper.GetActivity(pet));
            return HungToDryAPI.Jumper.IsPetAboard ? "settled in aboard the ship" : "out of sight";
        }

        private static string Describe(JumperActivity a)
        {
            switch (a)
            {
                case JumperActivity.Idle: return "calm, out exploring";
                case JumperActivity.Greeting: return "greeting someone";
                case JumperActivity.Warning: return "warning off a threat";
                case JumperActivity.Leaping: return "leaping about";
                case JumperActivity.Helping: return "helping a crew mate";
                case JumperActivity.Hunting: return "hunting";
                case JumperActivity.Eating: return "eating";
                case JumperActivity.Riding: return "riding on someone's head";
                case JumperActivity.Perched: return "perched up high";
                case JumperActivity.Dancing: return "dancing";
                case JumperActivity.Hiding: return "hiding";
                case JumperActivity.Threatening: return "rearing up at someone";
                case JumperActivity.Annoyed: return "annoyed";
                case JumperActivity.Dead: return "dead";
            }
            return "calm";
        }
    }

    // The terminal reads each typed line in ParsePlayerSentence: for exactly "bob" it gets this page instead of "unknown command".
    [HarmonyPatch(typeof(Terminal), nameof(Terminal.ParsePlayerSentence))]
    internal static class BobCommandPatch
    {
        private static bool Prefix(Terminal __instance, ref TerminalNode __result)
        {
            try
            {
                if (!BobCommand.IsTyped(__instance)) return true;
                __result = BobCommand.Node();
                return false;
            }
            catch (Exception e) { Plugin.Log.LogWarning("BOB terminal command failed: " + e.Message); return true; }
        }
    }
}
