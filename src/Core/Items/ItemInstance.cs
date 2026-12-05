namespace Dungeon.Core.Items;

/// <summary>The channel an item instance came through (ITEMS 18.1).</summary>
public enum ItemChannel { Container, Carried, Boss, Camp, CampReward, Vendor, Kit, Boon }

/// <summary>Where and on which floor an item instance came into the run.</summary>
public readonly record struct ItemOrigin(ItemChannel Channel, int Floor);

/// <summary>
/// One item in the run (ITEMS 12.8, 18.1; M1-15a plan call 2). <see cref="Id"/> is the run-state counter's value at its
/// creation, never an RNG draw; <see cref="Record"/> its item record's content id. A stack is one instance:
/// <see cref="StackMax"/> is the stack size in force at its creation, <see cref="Spent"/> the stack pool's spent count
/// (M1 has no other pool), and <see cref="Count"/> what is left. <see cref="EverHeld"/> is whether the party has ever held it (ITEMS 18.1).
/// </summary>
public sealed record ItemInstance(
    int Id, string Record, ItemLocation Location, int StackMax, int Spent, bool EverHeld, ItemOrigin Origin)
{
    /// <summary>The doses or charges left: <see cref="StackMax"/> − <see cref="Spent"/>.</summary>
    public int Count => checked(StackMax - Spent);
}
