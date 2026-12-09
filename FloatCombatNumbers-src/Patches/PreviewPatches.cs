using System;
using System.Collections.Generic;
using FloatCombatNumbers.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace FloatCombatNumbers.Patches;

/// <summary>
/// Card target preview. When a card is dragged onto a creature the game re-runs the damage
/// settlement and then sums two int properties
/// (<c>DamageResult.TotalDamage + DamageResult.OverkillDamage</c>), so a decimal like 4.2 or 6.6
/// becomes 4 or 6 on the card face. This happens in exactly three <c>UpdateCardPreview</c>
/// overrides, all with the same shape:
///
///  * <see cref="DamageVar"/>           - ordinary attack cards (Strike and friends)
///  * <see cref="CalculatedDamageVar"/> - attack cards whose damage is derived from another var
///  * <see cref="OstyDamageVar"/>       - cards that damage through Osty
///
/// Every other dynamic var (block, powers, hits, energy, summon, extra damage) stays decimal and
/// is deliberately not touched. The settlement itself is already exact, so the exact total of
/// each preview settlement is captured and written back to <c>PreviewValue</c>, which is a
/// decimal; only the later <c>ShownValue => (int)PreviewValue</c> truncates, and that is already
/// handled by the display patches.
///
/// Without a target (or without global hooks) the game never truncates, and non-fractional
/// numbers stay byte-identical to vanilla output.
/// </summary>
internal static class PreviewPatches
{
    /// <summary>Shared postfix body for the three preview overrides.</summary>
    internal static void ApplyExactTotal(DynamicVar var, Creature? target, bool runGlobalHooks, int sinceVersion, string where)
    {
        if (!ModConfig.Current.ShowFractionalNumbers || target == null || !runGlobalHooks)
        {
            return;
        }

        try
        {
            if (PreviewCapture.TryGetSince(sinceVersion, out decimal total))
            {
                var.PreviewValue = Math.Max(total, 0m);
            }
        }
        catch (Exception e)
        {
            ModEntry.Report(where, e);
        }
    }

    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.GetDamageResultsPreview))]
    internal static class PreviewCapturePatch
    {
        [HarmonyPostfix]
        private static void Postfix(List<DamageResult>? __result)
        {
            if (!ModConfig.Current.ShowFractionalNumbers)
            {
                return;
            }

            try
            {
                PreviewCapture.Record(__result);
            }
            catch (Exception e)
            {
                ModEntry.Report("PreviewCapture", e);
            }
        }
    }

    /// <summary>Ordinary attack cards (the common case: Strike, Bash, ...).</summary>
    [HarmonyPatch(typeof(DamageVar), nameof(DamageVar.UpdateCardPreview))]
    internal static class DamageVarPreviewPatch
    {
        [HarmonyPrefix]
        private static void Prefix(out int __state)
        {
            __state = PreviewCapture.Version;
        }

        [HarmonyPostfix]
        private static void Postfix(DamageVar __instance, Creature? target, bool runGlobalHooks, int __state)
        {
            ApplyExactTotal(__instance, target, runGlobalHooks, __state, "DamageVarPreview");
        }
    }

    /// <summary>Cards whose damage var is derived from another dynamic var.</summary>
    [HarmonyPatch(typeof(CalculatedDamageVar), nameof(CalculatedDamageVar.UpdateCardPreview))]
    internal static class CalculatedDamageVarPreviewPatch
    {
        [HarmonyPrefix]
        private static void Prefix(out int __state)
        {
            __state = PreviewCapture.Version;
        }

        [HarmonyPostfix]
        private static void Postfix(CalculatedDamageVar __instance, Creature? target, bool runGlobalHooks, int __state)
        {
            ApplyExactTotal(__instance, target, runGlobalHooks, __state, "CalculatedDamageVarPreview");
        }
    }

    /// <summary>Cards that deal damage through Osty.</summary>
    [HarmonyPatch(typeof(OstyDamageVar), nameof(OstyDamageVar.UpdateCardPreview))]
    internal static class OstyDamageVarPreviewPatch
    {
        [HarmonyPrefix]
        private static void Prefix(out int __state)
        {
            __state = PreviewCapture.Version;
        }

        [HarmonyPostfix]
        private static void Postfix(OstyDamageVar __instance, Creature? target, bool runGlobalHooks, int __state)
        {
            ApplyExactTotal(__instance, target, runGlobalHooks, __state, "OstyDamageVarPreview");
        }
    }
}
