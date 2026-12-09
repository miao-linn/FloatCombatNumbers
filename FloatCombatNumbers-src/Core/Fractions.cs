using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;

namespace FloatCombatNumbers.Core;

/// <summary>Authoritative fractional combat values of one creature.</summary>
internal sealed class CreatureFraction
{
    public decimal Hp;
    public decimal Block;
}

/// <summary>
/// The game keeps HP and block in <c>int</c> properties, so those become integer mirrors of the
/// values here: <c>CurrentHp = ceil(hp)</c>, <c>Block = ceil(block)</c>. Ceiling keeps
/// <c>IsAlive =&gt; CurrentHp &gt; 0</c> and "has block" checks on the safe side, so a creature
/// sitting at 0.4 HP is still alive and 0.4 block still counts as block.
/// </summary>
internal static class Fractions
{
    private const decimal Cap = 999999999m;

    private static readonly ConditionalWeakTable<Creature, CreatureFraction> States = new();
    private static readonly MethodInfo? HpSetter = SetterFor(nameof(Creature.CurrentHp));
    private static readonly MethodInfo? BlockSetter = SetterFor(nameof(Creature.Block));

    [ThreadStatic]
    private static bool _mirroring;

    public static bool Ready => HpSetter != null && BlockSetter != null;

    public static CreatureFraction Get(Creature creature)
    {
        return States.GetValue(creature, static key => new CreatureFraction
        {
            Hp = key.CurrentHp,
            Block = key.Block
        });
    }

    /// <summary>Pushes the authoritative values into the game's integer properties.</summary>
    public static void Mirror(Creature creature, CreatureFraction state)
    {
        if (HpSetter == null || BlockSetter == null)
        {
            return;
        }

        _mirroring = true;
        try
        {
            int maxHp = creature.MaxHp;
            int hp = (int)Math.Clamp(Math.Ceiling(state.Hp), 0m, maxHp > 0 ? maxHp : 0m);
            if (creature.CurrentHp != hp)
            {
                HpSetter.Invoke(creature, new object[] { hp });
            }

            int block = (int)Math.Clamp(Math.Ceiling(state.Block), 0m, Cap);
            if (creature.Block != block)
            {
                BlockSetter.Invoke(creature, new object[] { block });
            }
        }
        finally
        {
            _mirroring = false;
        }
    }

    /// <summary>
    /// From the patched CurrentHp setter. A genuine write from the game wins, but the game also
    /// "writes" the value it just read back to itself, e.g.
    /// <c>Creature.SetMaxHpInternal</c> does <c>CurrentHp = Math.Min(CurrentHp, MaxHp)</c> on every
    /// max-HP change (relics that raise max HP, for instance). That value is this mirror's own
    /// <c>ceil(hp)</c>, so treating it as authoritative would silently round 4.3 up to 5. Writing
    /// the same ceiling back is therefore ignored and the fraction survives.
    /// </summary>
    public static void OnHpSet(Creature creature, int value)
    {
        if (_mirroring)
        {
            return;
        }

        CreatureFraction state = Get(creature);
        if ((int)Math.Ceiling(state.Hp) == value)
        {
            return;
        }

        state.Hp = value;
    }

    /// <summary>Block counterpart of <see cref="OnHpSet"/>.</summary>
    public static void OnBlockSet(Creature creature, int value)
    {
        if (_mirroring)
        {
            return;
        }

        CreatureFraction state = Get(creature);
        if ((int)Math.Ceiling(state.Block) == value)
        {
            return;
        }

        state.Block = value;
    }

    /// <summary>Raises the game's <c>Revived</c> event through its backing field.</summary>
    public static void RaiseRevived(Creature creature)
    {
        FieldInfo? field = AccessTools.Field(typeof(Creature), "Revived");
        (field?.GetValue(creature) as Action<Creature>)?.Invoke(creature);
    }

    private static MethodInfo? SetterFor(string property)
    {
        return AccessTools.PropertySetter(typeof(Creature), property)
            ?? AccessTools.DeclaredMethod(typeof(Creature), "set_" + property, Array.Empty<Type>());
    }
}
