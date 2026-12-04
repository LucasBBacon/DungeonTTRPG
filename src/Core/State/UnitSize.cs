namespace Dungeon.Core;

/// <summary>
/// A unit's size (AB 7.2: a Shove or grapple "cannot target a unit more than one size larger than the user"; M1-14a plan
/// call 1). Ordered smallest to largest; <see cref="Medium"/> is the default.
/// </summary>
public enum UnitSize { Tiny, Small, Medium, Large, Huge, Gargantuan }
