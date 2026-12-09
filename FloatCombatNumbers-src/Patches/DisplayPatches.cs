using System;
using System.Collections.Generic;
using System.Reflection;
using FloatCombatNumbers.Core;
using HarmonyLib;
using MegaCrit.sts2.Core.Nodes.TopBar;
using MegaCrit.Sts2.addons.mega_text;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.TextEffects;
using MegaCrit.Sts2.Core.ValueProps;

namespace FloatCombatNumbers.Patches;

/// <summary>
/// Display side: HP labels, block label, card text numbers, floating damage numbers and enemy
/// intent damage. Integer values keep their original text; each writer is gated by
/// <see cref="ModConfig"/> so a player can turn a single surface off.
/// </summary>
internal static class DisplayPatches
{
    private static FieldInfo? _healthBarCreature;
    private static FieldInfo? _healthBarHpLabel;
    private static FieldInfo? _healthBarBlockLabel;
    private static FieldInfo? _damageNumText;
    private static FieldInfo? _topBarPlayer;
    private static FieldInfo? _topBarHpLabel;

    public static bool HpBarReady => _healthBarCreature != null && _healthBarHpLabel != null;
    public static bool BlockBarReady => _healthBarCreature != null && _healthBarBlockLabel != null;
    public static bool DamageNumReady => _damageNumText != null;
    public static bool TopBarReady => _topBarPlayer != null && _topBarHpLabel != null;

    public static void Init()
    {
        _healthBarCreature = AccessTools.Field(typeof(NHealthBar), "_creature");
        _healthBarHpLabel = AccessTools.Field(typeof(NHealthBar), "_hpLabel");
        _healthBarBlockLabel = AccessTools.Field(typeof(NHealthBar), "_blockLabel");
        _damageNumText = AccessTools.Field(typeof(NDamageNumVfx), "_text");
        _topBarPlayer = AccessTools.Field(typeof(NTopBarHp), "_player");
        _topBarHpLabel = AccessTools.Field(typeof(NTopBarHp), "_hpLabel");
    }

    [HarmonyPatch(typeof(NHealthBar), "RefreshText")]
    internal static class HpLabelPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NHealthBar __instance)
        {
            if (!ModConfig.Current.ShowFractionalHp)
            {
                return;
            }

            try
            {
                if (_healthBarCreature?.GetValue(__instance) is not Creature creature || creature.CurrentHp <= 0)
                {
                    return;
                }

                CreatureFraction state = Fractions.Get(creature);
                if (!NumberText.HasFraction(state.Hp))
                {
                    return;
                }

                if (_healthBarHpLabel?.GetValue(__instance) is MegaLabel label)
                {
                    label.SetTextAutoSize($"{NumberText.Format(state.Hp)}/{creature.MaxHp}");
                }
            }
            catch (Exception e)
            {
                ModEntry.Report("HpLabel", e);
            }
        }
    }

    [HarmonyPatch(typeof(NHealthBar), "RefreshBlockUi")]
    internal static class BlockLabelPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NHealthBar __instance)
        {
            if (!ModConfig.Current.ShowFractionalBlock)
            {
                return;
            }

            try
            {
                if (_healthBarCreature?.GetValue(__instance) is not Creature creature)
                {
                    return;
                }

                CreatureFraction state = Fractions.Get(creature);
                if (state.Block <= 0m || !NumberText.HasFraction(state.Block))
                {
                    return;
                }

                if (_healthBarBlockLabel?.GetValue(__instance) is MegaLabel label)
                {
                    label.SetTextAutoSize(NumberText.Format(state.Block));
                }
            }
            catch (Exception e)
            {
                ModEntry.Report("BlockLabel", e);
            }
        }
    }

    [HarmonyPatch(typeof(NTopBarHp), "UpdateHealth")]
    internal static class TopBarHpPatch
    {
        [HarmonyPostfix]
        private static void Postfix(NTopBarHp __instance)
        {
            if (!ModConfig.Current.ShowFractionalHp)
            {
                return;
            }

            try
            {
                if (_topBarPlayer?.GetValue(__instance) is not Player player)
                {
                    return;
                }

                Creature creature = player.Creature;
                if (creature == null || creature.CurrentHp <= 0)
                {
                    return;
                }

                CreatureFraction state = Fractions.Get(creature);
                if (!NumberText.HasFraction(state.Hp))
                {
                    return;
                }

                if (_topBarHpLabel?.GetValue(__instance) is MegaLabel label)
                {
                    label.SetTextAutoSize($"{NumberText.Format(state.Hp)}/{creature.MaxHp}");
                }
            }
            catch (Exception e)
            {
                ModEntry.Report("TopBarHp", e);
            }
        }
    }

    [HarmonyPatch(typeof(DynamicVar), nameof(DynamicVar.ToString), new Type[0])]
    internal static class DynamicVarToStringPatch
    {
        [HarmonyPostfix]
        private static void Postfix(DynamicVar __instance, ref string __result)
        {
            if (ModConfig.Current.ShowFractionalNumbers && NumberText.HasFraction(__instance.PreviewValue))
            {
                __result = NumberText.Format(__instance.PreviewValue);
            }
        }
    }

    [HarmonyPatch(typeof(DynamicVar), nameof(DynamicVar.ToHighlightedString))]
    internal static class DynamicVarHighlightPatch
    {
        [HarmonyPostfix]
        private static void Postfix(DynamicVar __instance, bool inverse, ref string __result)
        {
            if (!ModConfig.Current.ShowFractionalNumbers)
            {
                return;
            }

            decimal shown = NumberText.Round(__instance.PreviewValue);
            decimal enchanted = NumberText.Round(__instance.EnchantedValue);
            if (!NumberText.HasFraction(shown) && !NumberText.HasFraction(enchanted))
            {
                return;
            }

            int comparison = __instance.WasJustUpgraded
                ? 1
                : (inverse ? enchanted.CompareTo(shown) : shown.CompareTo(enchanted));
            __result = StsTextUtilities.HighlightChangeText(NumberText.Format(shown), comparison);
        }
    }

    [HarmonyPatch(typeof(NDamageNumVfx), nameof(NDamageNumVfx.Create), new[] { typeof(Creature), typeof(DamageResult) })]
    internal static class DamageNumPatch
    {
        [HarmonyPrefix]
        private static bool Prefix(Creature target, DamageResult result, ref NDamageNumVfx? __result)
        {
            if (!DamageNumReady || !ModConfig.Current.ShowFractionalNumbers)
            {
                return true;
            }

            try
            {
                int fallback = result.UnblockedDamage + result.OverkillDamage;
                decimal shown = fallback;
                if (ExactHits.TryGet(result, out ExactHit hit))
                {
                    shown = hit.Loss;
                    string monsterName = target.Monster?.GetType().Name ?? string.Empty;
                    if (monsterName != "Osty" && monsterName != "Wuppy")
                    {
                        shown += hit.Overkill;
                    }
                }

                NDamageNumVfx? node = NDamageNumVfx.Create(target, fallback);
                __result = node;
                if (node != null)
                {
                    _damageNumText!.SetValue(node, NumberText.Format(shown));
                }

                return false;
            }
            catch (Exception e)
            {
                ModEntry.Report("DamageNum", e);
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(SingleAttackIntent), nameof(SingleAttackIntent.GetIntentLabel))]
    internal static class SingleAttackLabelPatch
    {
        [HarmonyPostfix]
        private static void Postfix(SingleAttackIntent __instance, Creature owner, ref LocString __result)
        {
            AddIntentDamage(__instance, owner, __result, "SingleAttackLabel");
        }
    }

    [HarmonyPatch(typeof(MultiAttackIntent), nameof(MultiAttackIntent.GetIntentLabel))]
    internal static class MultiAttackLabelPatch
    {
        [HarmonyPostfix]
        private static void Postfix(MultiAttackIntent __instance, Creature owner, ref LocString __result)
        {
            AddIntentDamage(__instance, owner, __result, "MultiAttackLabel");
        }
    }

    [HarmonyPatch(typeof(AttackIntent), "GetIntentDescription")]
    internal static class IntentDamagePatch
    {
        [HarmonyPostfix]
        private static void Postfix(AttackIntent __instance, Creature owner, ref LocString __result)
        {
            AddIntentDamage(__instance, owner, __result, "IntentDamage");
        }
    }

    private static void AddIntentDamage(AttackIntent intent, Creature owner, LocString? result, string where)
    {
        if (result == null || !ModConfig.Current.ShowFractionalNumbers)
        {
            return;
        }

        try
        {
            result.Add("Damage", NumberText.Round(ComputeIntentDamage(intent, owner)));
        }
        catch (Exception e)
        {
            ModEntry.Report(where, e);
        }
    }

    /// <summary>Same computation as <c>AttackIntent.GetSingleDamage</c>, but without the int cast.</summary>
    private static decimal ComputeIntentDamage(AttackIntent intent, Creature owner)
    {
        Func<decimal>? calc = intent.DamageCalc;
        if (calc == null)
        {
            return 0m;
        }

        decimal amount = calc();
        Player? me = LocalContext.GetMe(owner.CombatState);
        if (me != null)
        {
            amount = Hook.ModifyDamage(
                me.RunState,
                me.Creature.CombatState,
                me.Creature,
                owner,
                calc(),
                ValueProp.Move,
                null,
                null,
                ModifyDamageHookType.All,
                CardPreviewMode.None,
                out IEnumerable<MegaCrit.Sts2.Core.Models.AbstractModel> _);
        }

        return amount < 0m ? 0m : amount;
    }
}
