using System;
using Dungeon.Core.Stats;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary><see cref="Bands.Of"/>: the b1/b2/b3 index every band-scaled number reads (ITEMS 12.4).</summary>
public sealed class BandTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(4, 0)]
    [InlineData(5, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(12, 2)]
    public void Levels_0_to_4_are_b1_5_to_8_b2_9_to_12_b3(int level, int band)
    {
        Assert.Equal(band, Bands.Of(level));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(13)]
    public void Outside_0_to_12_throws(int level)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Bands.Of(level));
    }
}
