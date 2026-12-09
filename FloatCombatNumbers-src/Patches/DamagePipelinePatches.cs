using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FloatCombatNumbers.Core;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;

namespace FloatCombatNumbers.Patches;

/// <summary>
/// <c>CreatureCmd.GetDamageResults</c> is the only place where the decimal damage / block /
/// hp-loss numbers are squeezed into <see cref="DamageResult"/>'s int properties, and
/// <c>ApplyDamageResults</c> applies exactly those ints. Both are replaced so the decimals
/// survive from the hook chain to the real HP / block change. The int properties are still
/// filled the same way, so history, VFX gating and every int reader keep working.
/// </summary>
internal static class DamagePipelinePatches
{
    [HarmonyPatch(typeof(CreatureCmd), "GetDamageResults")]
    internal static class GetDamageResultsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(
            IRunState runState,
            ICombatState? combatState,
            Creature target,
            decimal damage,
            ValueProp props,
            Creature? dealer,
            CardModel? cardSource,
            CardPlay? cardPlay,
            ref DamageResults __result)
        {
            Creature receiverOwner = target.PetOwner?.Creature ?? target;
            List<AbstractModel> beforeWuppy = new();
            List<AbstractModel> beforeOsty = new();
            List<AbstractModel> afterOsty = new();
            List<AbstractModel> afterOsty2 = new();
            DamageResult? preBlockRedirect = null;
            DamageResult? unblockedRedirect = null;
            DamageResult? blockRedirect = null;

            Creature? preBlockTarget = Hook.ModifyPreBlockDamageTarget(combatState, target, damage, props, dealer);
            decimal num = damage;
            if (preBlockTarget != null)
            {
                decimal preBlockAmount = Hook.ModifyHpLost(runState, combatState, target, num, props, dealer, cardSource, HpLossHookPhase.BeforeWuppy, out IEnumerable<AbstractModel> modifiers);
                beforeWuppy.AddRange(modifiers);
                HpLossResult preBlockResult = preBlockTarget.LoseHpInternal(preBlockAmount, dryRun: true);
                preBlockRedirect = new DamageResult(preBlockTarget, props)
                {
                    UnblockedDamage = preBlockResult.hpLost,
                    WasTargetKilled = preBlockResult.killed,
                    OverkillDamage = preBlockResult.overkillAmount,
                    IntendedHpLoss = (int)num,
                    OriginalTarget = target
                };
                ExactHits.SetHp(preBlockRedirect, preBlockAmount, Fractions.Get(preBlockTarget).Hp);
                num = preBlockResult.overkillAmount;
            }

            decimal blocked = receiverOwner.DamageBlockInternal(num, props, dryRun: true);
            num = Math.Max(num - blocked, 0m);
            decimal amount2 = Hook.ModifyHpLost(runState, combatState, target, num, props, dealer, cardSource, HpLossHookPhase.BeforeOsty, out IEnumerable<AbstractModel> modifiers2);
            beforeOsty.AddRange(modifiers2);
            Creature receiver = Hook.ModifyUnblockedDamageTarget(combatState, target, amount2, props, dealer);
            amount2 = Hook.ModifyHpLost(runState, combatState, receiver, amount2, props, dealer, cardSource, HpLossHookPhase.AfterOsty, out IEnumerable<AbstractModel> modifiers3);
            afterOsty.AddRange(modifiers3);
            HpLossResult hpLossResult = receiver.LoseHpInternal(amount2, dryRun: true);
            DamageResult damageResult = new DamageResult(receiver, props)
            {
                UnblockedDamage = hpLossResult.hpLost,
                WasTargetKilled = hpLossResult.killed,
                OverkillDamage = hpLossResult.overkillAmount,
                IntendedHpLoss = (int)num,
                OriginalTarget = target
            };
            num = hpLossResult.overkillAmount;

            decimal targetBlock = Fractions.Get(target).Block;
            bool wasBlockBroken = targetBlock <= blocked && blocked > 0m;
            bool wasFullyBlocked = !props.HasFlag(ValueProp.Unblockable) && (blocked > 0m || targetBlock > 0m) && (int)amount2 == 0;
            DamageResult original;

            if (target == receiver)
            {
                damageResult.BlockedDamage = (int)blocked;
                damageResult.WasBlockBroken = wasBlockBroken;
                damageResult.WasFullyBlocked = wasFullyBlocked;
                original = damageResult;
                ExactHits.SetBlocked(original, blocked);
                ExactHits.SetHp(original, amount2, Fractions.Get(receiver).Hp);

                if (original.Receiver != receiverOwner)
                {
                    blockRedirect = new DamageResult(receiverOwner, props)
                    {
                        UnblockedDamage = 0,
                        WasTargetKilled = false,
                        OverkillDamage = 0,
                        IntendedHpLoss = (int)num,
                        BlockedDamage = (int)blocked,
                        WasBlockBroken = wasBlockBroken,
                        WasFullyBlocked = wasFullyBlocked
                    };
                    ExactHits.SetBlocked(blockRedirect, blocked);
                }
            }
            else
            {
                unblockedRedirect = damageResult;
                ExactHits.SetBlocked(unblockedRedirect, blocked);
                ExactHits.SetHp(unblockedRedirect, amount2, Fractions.Get(receiver).Hp);

                decimal amount3 = Hook.ModifyHpLost(runState, combatState, target, num, props, dealer, cardSource, HpLossHookPhase.AfterOsty, out IEnumerable<AbstractModel> modifiers4);
                afterOsty2.AddRange(modifiers4);
                if (amount3 > 0m)
                {
                    HpLossResult redirectedResult = target.LoseHpInternal(amount3, dryRun: true);
                    original = new DamageResult(target, props)
                    {
                        UnblockedDamage = redirectedResult.hpLost,
                        WasTargetKilled = redirectedResult.killed,
                        OverkillDamage = redirectedResult.overkillAmount
                    };
                }
                else
                {
                    original = new DamageResult(target, props);
                }

                original.IntendedHpLoss = (int)num;
                original.BlockedDamage = (int)blocked;
                original.WasBlockBroken = wasBlockBroken;
                original.WasFullyBlocked = wasFullyBlocked;
                ExactHits.SetBlocked(original, blocked);
                ExactHits.SetHp(original, amount3, Fractions.Get(target).Hp);
            }

            __result = new DamageResults
            {
                original = original,
                preBlockRedirect = preBlockRedirect,
                unblockedRedirect = unblockedRedirect,
                blockRedirect = blockRedirect,
                beforeWuppyHpLossModifiers = beforeWuppy,
                beforeOstyHpLossModifiers = beforeOsty,
                afterOstyHpLossModifiers = afterOsty,
                afterOstyHpLossModifiers2 = afterOsty2
            };
            return false;
        }
    }

    [HarmonyPatch(typeof(CreatureCmd), "ApplyDamageResults")]
    internal static class ApplyDamageResultsPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(IRunState runState, ICombatState? combatState, DamageResults results, ref Task __result)
        {
            __result = Apply(runState, combatState, results);
            return false;
        }

        private static async Task Apply(IRunState runState, ICombatState? combatState, DamageResults results)
        {
            if (results.preBlockRedirect != null)
            {
                DamageResult preBlock = results.preBlockRedirect;
                preBlock.Receiver.LoseHpInternal(ExactHits.ApplyAmount(preBlock, preBlock.UnblockedDamage));
            }

            if (results.blockRedirect != null)
            {
                DamageResult redirect = results.blockRedirect;
                redirect.Receiver.DamageBlockInternal(ExactHits.Blocked(redirect, redirect.BlockedDamage), redirect.Props);
            }

            DamageResult target = results.original;
            target.Receiver.DamageBlockInternal(ExactHits.Blocked(target, target.BlockedDamage), target.Props);

            if (results.beforeOstyHpLossModifiers is { Count: > 0 })
            {
                await Hook.AfterModifyingHpLostBeforeOsty(runState, combatState, results.beforeOstyHpLossModifiers);
            }

            if (results.unblockedRedirect != null)
            {
                DamageResult unblocked = results.unblockedRedirect;
                unblocked.Receiver.LoseHpInternal(ExactHits.ApplyAmount(unblocked, unblocked.UnblockedDamage));
            }

            if (results.afterOstyHpLossModifiers is { Count: > 0 })
            {
                await Hook.AfterModifyingHpLostAfterOsty(runState, combatState, results.afterOstyHpLossModifiers);
            }

            target.Receiver.LoseHpInternal(ExactHits.ApplyAmount(target, target.UnblockedDamage));

            if (results.afterOstyHpLossModifiers2 is { Count: > 0 })
            {
                await Hook.AfterModifyingHpLostAfterOsty(runState, combatState, results.afterOstyHpLossModifiers2);
            }
        }
    }
}
