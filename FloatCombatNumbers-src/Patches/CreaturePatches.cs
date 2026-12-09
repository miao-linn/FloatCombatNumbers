using System;
using FloatCombatNumbers.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.ValueProps;

namespace FloatCombatNumbers.Patches;

/// <summary>
/// Replaces the integer truncation of creature HP / block with the authoritative decimal values.
/// Every method here is a prefix that skips the original body, so the decimal amounts the game
/// already computes are the ones that actually land.
/// </summary>
internal static class CreaturePatches
{
    [HarmonyPatch(typeof(Creature), nameof(Creature.LoseHpInternal))]
    internal static class LoseHpInternalPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, decimal amount, bool dryRun, ref HpLossResult __result)
        {
            CreatureFraction state = Fractions.Get(__instance);
            decimal current = state.Hp;
            decimal damage = Math.Clamp(amount, 0m, 999999999m);
            bool killed = current > 0m && amount >= current;
            decimal newHp = Math.Max(current - damage, 0m);

            if (!dryRun)
            {
                state.Hp = newHp;
                Fractions.Mirror(__instance, state);
            }

            __result = new HpLossResult
            {
                hpLost = (int)Math.Max(current - newHp, 0m),
                killed = killed,
                overkillAmount = killed ? (int)Math.Max(damage - current, 0m) : 0
            };
            return false;
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.DamageBlockInternal))]
    internal static class DamageBlockInternalPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, decimal amount, ValueProp props, bool dryRun, ref decimal __result)
        {
            CreatureFraction state = Fractions.Get(__instance);
            decimal blocked = props.HasFlag(ValueProp.Unblockable) ? 0m : Math.Min(state.Block, amount);
            if (blocked < 0m)
            {
                blocked = 0m;
            }

            if (!dryRun)
            {
                state.Block = Math.Max(state.Block - blocked, 0m);
                Fractions.Mirror(__instance, state);
            }

            __result = blocked;
            return false;
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.GainBlockInternal))]
    internal static class GainBlockInternalPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, decimal amount)
        {
            if (amount < 0m)
            {
                throw new ArgumentException("amount must be positive. Use LoseBlock for block loss.");
            }

            CreatureFraction state = Fractions.Get(__instance);
            state.Block = Math.Min(state.Block + amount, 999999999m);
            Fractions.Mirror(__instance, state);
            return false;
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.LoseBlockInternal))]
    internal static class LoseBlockInternalPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, decimal amount)
        {
            if (amount < 0m)
            {
                throw new ArgumentException("amount must be positive. Use GainBlock for block gain.");
            }

            CreatureFraction state = Fractions.Get(__instance);
            state.Block = Math.Max(state.Block - amount, 0m);
            Fractions.Mirror(__instance, state);
            return false;
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.HealInternal))]
    internal static class HealInternalPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, decimal amount)
        {
            bool wasDead = __instance.IsDead;
            CreatureFraction state = Fractions.Get(__instance);

            // "Heal to full" effects pass MaxHp - CurrentHp, and CurrentHp is the ceil mirror of
            // the real value, so that request is up to 1 point short of the true gap. Whenever the
            // request covers the whole remaining gap, heal to the actual maximum instead.
            decimal missing = Math.Max(__instance.MaxHp - __instance.CurrentHp, 0m);
            decimal target = amount > 0m && amount >= missing
                ? __instance.MaxHp
                : state.Hp + amount;

            state.Hp = Math.Clamp(target, 0m, __instance.MaxHp);
            Fractions.Mirror(__instance, state);

            if (wasDead && !__instance.IsDead)
            {
                __instance.Player?.ActivateHooks();
                Fractions.RaiseRevived(__instance);
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.SetCurrentHpInternal))]
    internal static class SetCurrentHpInternalPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature __instance, decimal amount)
        {
            CreatureFraction state = Fractions.Get(__instance);
            state.Hp = Math.Clamp(amount, 0m, __instance.MaxHp);
            Fractions.Mirror(__instance, state);
            return false;
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.SetMaxHpInternal))]
    internal static class SetMaxHpInternalPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature __instance)
        {
            CreatureFraction state = Fractions.Get(__instance);
            if (state.Hp > __instance.MaxHp)
            {
                state.Hp = __instance.MaxHp;
                Fractions.Mirror(__instance, state);
            }
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.CurrentHp), MethodType.Setter)]
    internal static class CurrentHpSetterPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature __instance, int value)
        {
            Fractions.OnHpSet(__instance, value);
        }
    }

    [HarmonyPatch(typeof(Creature), nameof(Creature.Block), MethodType.Setter)]
    internal static class BlockSetterPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Creature __instance, int value)
        {
            Fractions.OnBlockSet(__instance, value);
        }
    }
}
