using System;
using System.Globalization;

namespace Dungeon.Core.Effects;

/// <summary>
/// A command, or one tick or the completion of a short rest (M1-18b), fired more than
/// <see cref="Effects.MaxTriggerFirings"/> triggers (M1-07 plan call 7): a trigger chain that does not end, such as a
/// trigger that re-applies its own effect. Class <c>defect</c>: content or a hook is wrong, and the command's result is
/// discarded.
/// </summary>
public sealed class TriggerLoopException : Exception
{
    /// <summary>Creates the loop report.</summary>
    /// <param name="eventIndex">The index, in the dispatch pass's event list, of the event whose trigger passed the bound.</param>
    /// <param name="firings">The triggers already fired by the command, or by the one tick or the completion of a short rest.</param>
    public TriggerLoopException(int eventIndex, int firings)
        : base(string.Create(
            CultureInfo.InvariantCulture,
            $"TriggerLoop{{{eventIndex}, {firings}}}: a command, or one tick or the completion of a short rest, "
            + $"may fire at most {Effects.MaxTriggerFirings} triggers."))
    {
        EventIndex = eventIndex;
        Firings = firings;
    }

    /// <summary>The index, in the dispatch pass's event list, of the event whose trigger passed the bound.</summary>
    public int EventIndex { get; }

    /// <summary>
    /// The triggers fired before the one refused: the command's, or in a short rest those of the one tick or the completion.
    /// </summary>
    public int Firings { get; }
}
