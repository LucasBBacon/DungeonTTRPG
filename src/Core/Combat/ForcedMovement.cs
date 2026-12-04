using Dungeon.Core.Canonical;

namespace Dungeon.Core.Combat;

/// <summary>The kinds of forced movement (CO 10.1). <see cref="Drag"/> is made by the grapple (CO 18.4), never named in data.</summary>
public enum ForcedKind
{
    /// <summary>Away from the source.</summary>
    Push,

    /// <summary>Toward the source.</summary>
    Pull,

    /// <summary>A free choice of square; never collides.</summary>
    Shift,

    /// <summary>The held unit following the grappler; never valid in data.</summary>
    Drag,
}

/// <summary>
/// One part of an ability's forced movement (M1-13b plan call 6): <paramref name="Squares"/> (1 to 3) of
/// <paramref name="Kind"/>, <paramref name="VerbSourced"/> when it comes from a verb rather than the ability's own effect.
/// </summary>
public sealed record ForcedPart(ForcedKind Kind, int Squares, bool VerbSourced) : ICanonical
{
    /// <inheritdoc />
    public void WriteCanonical(CanonicalWriter w)
    {
        w.BeginRecord(3);
        w.Enum(0, Kind);
        w.Int32(1, Squares);
        w.Bool(2, VerbSourced);
        w.EndRecord();
    }
}
