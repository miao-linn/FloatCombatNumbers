using System;
using FloatCombatNumbers.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace FloatCombatNumbers.Patches;

/// <summary>
/// Carries the fractional part of HP across save / load. The run save stores
/// <c>SerializablePlayer.CurrentHp</c> as an int, so without this a creature at 4.3 HP is saved as
/// 5 and reloaded as 5. <see cref="SaveRemainder"/> keeps the exact value in a side-car file; these
/// three hooks record on write and restore on the two read paths.
///
/// Nothing here touches the game save format, and a record is only used when the net id, stored HP
/// and max HP all still match.
/// </summary>
internal static class SavePatches
{
    [HarmonyPatch(typeof(Player), nameof(Player.ToSerializable))]
    internal static class PlayerSavePatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player __instance, SerializablePlayer __result)
        {
            ServiceGuard.Run("PlayerSave", () => SaveRemainder.Record(__instance, __result));
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.FromSerializable))]
    internal static class PlayerLoadPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SerializablePlayer save, Player __result)
        {
            ServiceGuard.Run("PlayerLoad", () => SaveRemainder.Apply(__result, save));
        }
    }

    [HarmonyPatch(typeof(Player), nameof(Player.SyncWithSerializedPlayer))]
    internal static class PlayerSyncPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player __instance, SerializablePlayer player)
        {
            ServiceGuard.Run("PlayerSync", () => SaveRemainder.Apply(__instance, player));
        }
    }
}

/// <summary>Keeps a failing hook from ever propagating back into game code.</summary>
internal static class ServiceGuard
{
    public static void Run(string where, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            ModEntry.Report(where, e);
        }
    }
}
