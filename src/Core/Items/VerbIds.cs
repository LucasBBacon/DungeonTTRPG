namespace Dungeon.Core.Items;

/// <summary>The ids of the weapon verbs (M1-16c-2). 16c-1's <c>TurnKeys.Skewer</c> and <c>MonsterWeapons.GrazeVerb</c> stay where they are.</summary>
internal static class VerbIds
{
    internal const string Aim = "verb.aim";
    internal const string Lunge = "verb.lunge";
    internal const string Nick = "verb.nick";
    internal const string Push = "verb.push";
    internal const string Topple = "verb.topple";
    internal const string Parry = "verb.parry";
    internal const string Pry = "verb.pry";
    internal const string Receive = "verb.receive";
}

/// <summary>
/// The ids of the armour verbs a runtime reader names (M1-17f-1 lead's call 17), each read through
/// <see cref="Armour.VerbOn"/>: Sure-Footed since M1-17f-1; Supple since M1-17f-2 (<see cref="Armour.GearRollMode"/>); Ringed since M1-17g-1 (<c>Armour.GearPreventionOf</c>).
/// </summary>
internal static class ArmourVerbIds
{
    internal const string Ringed = "averb.ringed";
    internal const string Supple = "averb.supple";
    internal const string SureFooted = "averb.sure_footed";
}
