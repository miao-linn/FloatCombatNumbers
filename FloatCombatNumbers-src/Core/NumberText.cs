using System;
using System.Globalization;

namespace FloatCombatNumbers.Core;

/// <summary>Number formatting shared by every display patch, driven by <see cref="ModConfig"/>.</summary>
internal static class NumberText
{
    /// <summary>Rounds to the configured precision so "almost integer" values do not print noise.</summary>
    public static decimal Round(decimal value)
    {
        return Math.Round(value, ModConfig.Current.DecimalPlaces, MidpointRounding.AwayFromZero);
    }

    public static bool HasFraction(decimal value)
    {
        decimal rounded = Round(value);
        return rounded != decimal.Truncate(rounded);
    }

    public static string Format(decimal value)
    {
        ModConfig config = ModConfig.Current;
        decimal rounded = Round(value);
        int places = config.DecimalPlaces;

        if (places <= 0)
        {
            return ((long)rounded).ToString(CultureInfo.InvariantCulture);
        }

        if (config.ShortenTrailingZeros)
        {
            if (rounded == decimal.Truncate(rounded))
            {
                return ((long)rounded).ToString(CultureInfo.InvariantCulture);
            }

            string pattern = "0." + new string('#', places);
            return rounded.ToString(pattern, CultureInfo.InvariantCulture);
        }

        return rounded.ToString("F" + places, CultureInfo.InvariantCulture);
    }
}
