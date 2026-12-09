using System.Collections.Generic;
using System.Threading;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace FloatCombatNumbers.Core;

/// <summary>
/// Hand-off between the damage-preview settlement and the card target preview.
///
/// <c>CalculatedDamageVar.UpdateCardPreview</c> asks <c>CreatureCmd.GetDamageResultsPreview</c>
/// for the result list and then sums the int fields
/// (<c>TotalDamage + OverkillDamage</c>), which truncates 4.2 into 4. The settlement itself is
/// already exact (see <see cref="DamagePipelinePatches"/>), so this class records the decimal
/// total of each preview call and lets the card preview pick it up afterwards.
///
/// A version counter (not just a value) is used so a stale earlier capture can never leak into a
/// preview that did not run a settlement of its own.
/// </summary>
internal static class PreviewCapture
{
    private static int _version;
    private static decimal _total;

    public static int Version => Volatile.Read(ref _version);

    public static void Record(List<DamageResult>? results)
    {
        if (results == null)
        {
            return;
        }

        decimal total = 0m;
        foreach (DamageResult result in results)
        {
            if (result != null)
            {
                total += ExactHits.DisplayTotal(result);
            }
        }

        _total = total;
        Interlocked.Increment(ref _version);
    }

    public static bool TryGetSince(int version, out decimal total)
    {
        total = _total;
        return Volatile.Read(ref _version) != version;
    }
}
