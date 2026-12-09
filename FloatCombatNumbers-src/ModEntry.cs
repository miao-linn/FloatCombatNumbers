using System;
using System.Collections.Generic;
using System.IO;
using FloatCombatNumbers.Core;
using FloatCombatNumbers.Diagnostics;
using FloatCombatNumbers.Patches;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace FloatCombatNumbers;

/// <summary>
/// Entry point invoked by the host ModManager while it scans &lt;exe&gt;/mods, before
/// ModelDb.Init(). Responsibilities are deliberately small: load settings, apply each patch
/// class on its own (one failure must not take the rest down), then audit what attached.
/// </summary>
[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public const string Version = "0.2.4";

    internal const string LogPrefix = "[FloatCombatNumbers]";

    private static readonly HashSet<string> Reported = new();
    private static Harmony? _harmony;

    public static void Initialize()
    {
        try
        {
            ModConfig.Load(ResolveModDirectory());

            if (!Fractions.Ready)
            {
                GD.PrintErr($"{LogPrefix} could not bind Creature.CurrentHp / Creature.Block setters; mod disabled.");
                return;
            }

            DisplayPatches.Init();
            _harmony = new Harmony("mod.floatcombatnumbers");

            int applied = 0;

            applied += Apply(typeof(CreaturePatches.LoseHpInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.DamageBlockInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.GainBlockInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.LoseBlockInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.HealInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.SetCurrentHpInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.SetMaxHpInternalPatch), true);
            applied += Apply(typeof(CreaturePatches.CurrentHpSetterPatch), true);
            applied += Apply(typeof(CreaturePatches.BlockSetterPatch), true);

            applied += Apply(typeof(DamagePipelinePatches.GetDamageResultsPatch), true);
            applied += Apply(typeof(DamagePipelinePatches.ApplyDamageResultsPatch), true);
            applied += Apply(typeof(PreviewPatches.PreviewCapturePatch), true);
            applied += Apply(typeof(PreviewPatches.DamageVarPreviewPatch), true);
            applied += Apply(typeof(PreviewPatches.CalculatedDamageVarPreviewPatch), true);
            applied += Apply(typeof(PreviewPatches.OstyDamageVarPreviewPatch), true);

            applied += Apply(typeof(SavePatches.PlayerSavePatch), true);
            applied += Apply(typeof(SavePatches.PlayerLoadPatch), true);
            applied += Apply(typeof(SavePatches.PlayerSyncPatch), true);

            applied += Apply(typeof(DisplayPatches.HpLabelPatch), DisplayPatches.HpBarReady);
            applied += Apply(typeof(DisplayPatches.BlockLabelPatch), DisplayPatches.BlockBarReady);
            applied += Apply(typeof(DisplayPatches.TopBarHpPatch), DisplayPatches.TopBarReady);
            applied += Apply(typeof(DisplayPatches.DynamicVarToStringPatch), true);
            applied += Apply(typeof(DisplayPatches.DynamicVarHighlightPatch), true);
            applied += Apply(typeof(DisplayPatches.DamageNumPatch), DisplayPatches.DamageNumReady);
            applied += Apply(typeof(DisplayPatches.SingleAttackLabelPatch), true);
            applied += Apply(typeof(DisplayPatches.MultiAttackLabelPatch), true);
            applied += Apply(typeof(DisplayPatches.IntentDamagePatch), true);

            PatchAudit.Report(_harmony, applied);
            GD.Print($"{LogPrefix} v{Version} ready ({ModConfig.Current.DecimalPlaces} decimal places).");
        }
        catch (Exception e)
        {
            GD.PrintErr($"{LogPrefix} initialization failed: {e}");
        }
    }

    private static int Apply(Type patchClass, bool ready)
    {
        if (!ready)
        {
            GD.PrintErr($"{LogPrefix} skipped {patchClass.Name}: target members not found.");
            return 0;
        }

        try
        {
            _harmony!.CreateClassProcessor(patchClass).Patch();
            if (ModConfig.Current.VerboseLogging)
            {
                GD.Print($"{LogPrefix} patched {patchClass.Name}.");
            }

            return 1;
        }
        catch (Exception e)
        {
            GD.PrintErr($"{LogPrefix} failed to patch {patchClass.Name}: {e}");
            return 0;
        }
    }

    internal static void Report(string where, Exception e)
    {
        if (Reported.Add(where))
        {
            GD.PrintErr($"{LogPrefix} {where} failed: {e}");
        }
    }

    private static string ResolveModDirectory()
    {
        try
        {
            string? directory = Path.GetDirectoryName(typeof(ModEntry).Assembly.Location);
            if (!string.IsNullOrEmpty(directory))
            {
                return directory!;
            }
        }
        catch
        {
            // Assembly.Location is empty for some load contexts; fall through.
        }

        return Directory.GetCurrentDirectory();
    }
}
