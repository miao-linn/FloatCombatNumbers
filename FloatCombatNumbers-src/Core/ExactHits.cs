using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace FloatCombatNumbers.Core;

/// <summary>
/// Exact decimal numbers behind one <see cref="DamageResult"/>, whose own properties are ints.
/// <see cref="Apply"/> is the raw amount the settlement path must use (it clamps itself);
/// <see cref="Loss"/> / <see cref="Overkill"/> are the display split the game uses for the
/// floating damage number.
/// </summary>
internal sealed class ExactHit
{
    public decimal Apply;
    public decimal Loss;
    public decimal Overkill;
    public bool HasHp;

    public decimal Blocked;
    public bool HasBlocked;
}

internal static class ExactHits
{
    private static readonly ConditionalWeakTable<DamageResult, ExactHit> Table = new();

    public static void SetHp(DamageResult result, decimal apply, decimal hpBefore)
    {
        decimal hp = Math.Max(hpBefore, 0m);
        ExactHit hit = Table.GetValue(result, static _ => new ExactHit());
        hit.Apply = apply;
        hit.Loss = Math.Min(apply, hp);
        hit.Overkill = Math.Max(apply - hp, 0m);
        hit.HasHp = true;
    }

    public static void SetBlocked(DamageResult result, decimal blocked)
    {
        ExactHit hit = Table.GetValue(result, static _ => new ExactHit());
        hit.Blocked = blocked;
        hit.HasBlocked = true;
    }

    public static decimal ApplyAmount(DamageResult result, int fallback)
    {
        return Table.TryGetValue(result, out ExactHit? hit) && hit.HasHp ? hit.Apply : fallback;
    }

    public static decimal Blocked(DamageResult result, int fallback)
    {
        return Table.TryGetValue(result, out ExactHit? hit) && hit.HasBlocked ? hit.Blocked : fallback;
    }

    /// <summary>
    /// The decimal counterpart of <c>result.TotalDamage + result.OverkillDamage</c>, i.e. exactly
    /// what the card target preview sums up (blocked + hp lost + overkill) before it truncates.
    /// </summary>
    public static decimal DisplayTotal(DamageResult result)
    {
        if (!Table.TryGetValue(result, out ExactHit? hit))
        {
            return result.TotalDamage + result.OverkillDamage;
        }

        decimal blocked = hit.HasBlocked ? hit.Blocked : result.BlockedDamage;
        decimal lost = hit.HasHp ? hit.Loss : result.UnblockedDamage;
        decimal overkill = hit.HasHp ? hit.Overkill : result.OverkillDamage;
        return blocked + lost + overkill;
    }

    public static bool TryGet(DamageResult result, out ExactHit hit)
    {
        if (Table.TryGetValue(result, out ExactHit? found) && found.HasHp)
        {
            hit = found;
            return true;
        }

        hit = new ExactHit();
        return false;
    }
}
