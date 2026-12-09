using System;
using System.IO;
using System.Text.Json;
using Godot;

namespace FloatCombatNumbers.Core;

/// <summary>
/// Player-editable settings, read once at startup from <c>config.json</c> next to the mod DLL.
/// A missing file is created with the defaults so the options are discoverable.
/// </summary>
internal sealed class ModConfig
{
    private const string FileName = "config.json";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };

    /// <summary>Decimals kept for HP, block, damage and damage numbers (0-4).</summary>
    public int DecimalPlaces { get; set; } = 2;

    /// <summary>Drop trailing zeros ("89.5" instead of "89.50").</summary>
    public bool ShortenTrailingZeros { get; set; } = true;

    /// <summary>Show fractional HP in the health bar and the top bar.</summary>
    public bool ShowFractionalHp { get; set; } = true;

    /// <summary>Show fractional block on the block badge.</summary>
    public bool ShowFractionalBlock { get; set; } = true;

    /// <summary>Show fractional numbers on damage popups, enemy intents and card text.</summary>
    public bool ShowFractionalNumbers { get; set; } = true;

    /// <summary>Log every patched target and per-operation failures.</summary>
    public bool VerboseLogging { get; set; }

    /// <summary>Keep the fractional part of HP across save / load (see <see cref="SaveRemainder"/>).</summary>
    public bool PersistFractionalHp { get; set; } = true;

    public static ModConfig Current { get; private set; } = new();

    /// <summary>Directory the mod was loaded from, used for the optional side-car state file.</summary>
    public static string Directory { get; private set; } = string.Empty;

    public static void Load(string directory)
    {
        Directory = directory;

        try
        {
            string path = Path.Combine(directory, FileName);
            if (File.Exists(path))
            {
                ModConfig? loaded = JsonSerializer.Deserialize<ModConfig>(File.ReadAllText(path), Options);
                if (loaded != null)
                {
                    Current = loaded.Normalize();
                }
            }
            else
            {
                Current.WriteDefault(path);
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"{ModEntry.LogPrefix} config.json could not be loaded, using defaults: {e.Message}");
        }
    }

    private ModConfig Normalize()
    {
        DecimalPlaces = Math.Clamp(DecimalPlaces, 0, 4);
        return this;
    }

    private void WriteDefault(string path)
    {
        try
        {
            File.WriteAllText(path, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception e)
        {
            GD.PrintErr($"{ModEntry.LogPrefix} could not write a default config.json: {e.Message}");
        }
    }
}
