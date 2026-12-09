using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using HarmonyLib;

namespace FloatCombatNumbers.Diagnostics;

/// <summary>
/// Startup audit: proves which patches really attached, and warns when another mod patches the
/// same game method (the most likely source of "the numbers are wrong" reports).
/// </summary>
internal static class PatchAudit
{
    public static void Report(Harmony harmony, int appliedClasses)
    {
        try
        {
            List<MethodBase> patched = harmony.GetPatchedMethods().ToList();
            GD.Print($"{ModEntry.LogPrefix} audit: {appliedClasses} patch classes applied, {patched.Count} game methods patched.");

            foreach (MethodBase method in patched)
            {
                var info = Harmony.GetPatchInfo(method);
                if (info == null)
                {
                    continue;
                }

                List<string> others = info.Owners.Where(owner => owner != harmony.Id).Distinct().ToList();
                if (others.Count > 0)
                {
                    GD.Print($"{ModEntry.LogPrefix} audit: {Describe(method)} is also patched by {string.Join(", ", others)}.");
                }
            }
        }
        catch (Exception e)
        {
            ModEntry.Report("PatchAudit", e);
        }
    }

    private static string Describe(MethodBase method)
    {
        return $"{method.DeclaringType?.Name}.{method.Name}";
    }
}
