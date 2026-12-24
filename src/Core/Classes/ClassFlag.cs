using System.Text.Json.Serialization;
using Dungeon.Core.Canonical;

namespace Dungeon.Core.ClassModel;

/// <summary>Where a class state flag is held (VG 9.2).</summary>
public enum FlagHolder
{
    /// <summary>On the unit whose feature, stance or option it is.</summary>
    Source,

    /// <summary>In the turn pipeline.</summary>
    TurnPipeline,
}

/// <summary>How the display shows a class state flag (VG 9.2).</summary>
public enum FlagDisplay
{
    /// <summary>A glint on what the flag readies.</summary>
    Glint,

    /// <summary>A row of its own.</summary>
    Row,
}

/// <summary>
/// The <c>flag</c> block of a class record whose effect kinds leave a state flag, which is not a condition (VG 9.2, VG-11):
/// <paramref name="HeldBy"/> says where the flag is held and <paramref name="Display"/> how it is shown. A flag has no save,
/// tier or cure, so the block has no field for one.
/// </summary>
public sealed record ClassFlag(FlagHolder HeldBy, FlagDisplay Display) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(2);
        w.Enum(0, HeldBy);
        w.Enum(1, Display);
        w.EndRecord();
    }
}

/// <summary>The JSON object <c>{"heldBy", "display"}</c>, read by <see cref="ClassJson.Flag"/>.</summary>
internal sealed class FlagDto
{
    [JsonPropertyName("heldBy")] public string? HeldBy { get; set; }
    [JsonPropertyName("display")] public string? Display { get; set; }
}
