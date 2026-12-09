using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace FloatCombatNumbers.Core;

/// <summary>One player's fractional HP as it was at the moment the run was written to disk.</summary>
internal sealed class HpRemainder
{
    [JsonPropertyName("net_id")]
    public ulong NetId { get; set; }

    /// <summary>The int HP the game actually stored, used to detect a different save.</summary>
    [JsonPropertyName("saved_hp")]
    public int SavedHp { get; set; }

    [JsonPropertyName("max_hp")]
    public int MaxHp { get; set; }

    [JsonPropertyName("real_hp")]
    public decimal RealHp { get; set; }
}

/// <summary>
/// The run save only stores <c>SerializablePlayer.CurrentHp</c>, an int, so a creature sitting at
/// 4.3 HP is written as 5 and comes back as 5 after save / load. The game's own format cannot carry
/// the fraction, so the remainder is kept in a side-car file next to the DLL:
///
///  * <c>Player.ToSerializable</c>  -> remember (net id, stored int HP, max HP, exact HP)
///  * <c>Player.FromSerializable</c> / <c>Player.SyncWithSerializedPlayer</c> -> restore it
///
/// The game save itself is never modified, so a save written with this mod still loads in vanilla
/// (it just loses the fraction there). A record is only applied when the net id, the stored HP and
/// max HP all match, so an unrelated or newer save can never inherit a stale fraction.
/// </summary>
internal static class SaveRemainder
{
    private const string FileName = "hp-state.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true
    };

    private static List<HpRemainder> _records = new();
    private static bool _loaded;
    private static string _lastWritten = string.Empty;

    public static void Record(Player? player, SerializablePlayer? save)
    {
        if (!ModConfig.Current.PersistFractionalHp || player == null || save == null)
        {
            return;
        }

        try
        {
            Creature? creature = player.Creature;
            if (creature == null)
            {
                return;
            }

            decimal real = Fractions.Get(creature).Hp;
            Load();
            _records.RemoveAll(r => r.NetId == save.NetId);

            // Integer HP needs no record; a dead player must not be revived by a stale fraction.
            if (save.CurrentHp > 0 && NumberText.HasFraction(real))
            {
                _records.Add(new HpRemainder
                {
                    NetId = save.NetId,
                    SavedHp = save.CurrentHp,
                    MaxHp = save.MaxHp,
                    RealHp = real
                });
            }

            Flush();
        }
        catch (Exception e)
        {
            ModEntry.Report("SaveRemainderRecord", e);
        }
    }

    public static void Apply(Player? player, SerializablePlayer? save)
    {
        if (!ModConfig.Current.PersistFractionalHp || player == null || save == null || save.CurrentHp <= 0)
        {
            return;
        }

        try
        {
            Load();
            HpRemainder? record = _records.Find(r =>
                r.NetId == save.NetId && r.SavedHp == save.CurrentHp && r.MaxHp == save.MaxHp);

            if (record == null || !NumberText.HasFraction(record.RealHp))
            {
                return;
            }

            Creature? creature = player.Creature;
            if (creature == null)
            {
                return;
            }

            CreatureFraction state = Fractions.Get(creature);
            state.Hp = Math.Clamp(record.RealHp, 0m, creature.MaxHp);

            // Mirrors ceil(hp), which equals the int the save already restored: the game keeps
            // seeing "5 of 75" while the authoritative value is 4.3 again.
            Fractions.Mirror(creature, state);
        }
        catch (Exception e)
        {
            ModEntry.Report("SaveRemainderApply", e);
        }
    }

    private static void Load()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            string path = Path.Combine(ModConfig.Directory, FileName);
            if (File.Exists(path))
            {
                _records = JsonSerializer.Deserialize<List<HpRemainder>>(File.ReadAllText(path), Options)
                    ?? new List<HpRemainder>();
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"{ModEntry.LogPrefix} {FileName} could not be read, fractions are not restored: {e.Message}");
            _records = new List<HpRemainder>();
        }
    }

    private static void Flush()
    {
        string json = JsonSerializer.Serialize(_records, Options);
        if (json == _lastWritten)
        {
            return;
        }

        try
        {
            string path = Path.Combine(ModConfig.Directory, FileName);
            File.WriteAllText(path, json);
            _lastWritten = json;
        }
        catch (Exception e)
        {
            GD.PrintErr($"{ModEntry.LogPrefix} {FileName} could not be written: {e.Message}");
        }
    }
}
