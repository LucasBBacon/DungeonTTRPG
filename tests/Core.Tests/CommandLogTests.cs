using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The command log's <c>moveItem</c> line (M1-15a Task 6, plan call 6): its fields, written only for a moveItem, with
/// <c>set</c>, <c>hand</c> and <c>index</c> written exactly when they differ from A, Main and 0.
/// </summary>
public class CommandLogTests
{
    private static readonly UnitId Hero = new(1);
    private static readonly UnitId Ally = new(2);

    private static string Log(string command) => SaveText.Log(command);

    [Fact]
    public void A_moveItem_command_round_trips()
    {
        Command[] commands =
        [
            new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Hero)),
            new MoveItemCommand(2, new ItemPlace(PlaceKind.WeaponSet, Ally, WeaponSetId.B, Hand.Off)),
            new MoveItemCommand(3, new ItemPlace(PlaceKind.Armour, Hero)),
            new MoveItemCommand(4, new ItemPlace(PlaceKind.Belt, Hero)),
            new MoveItemCommand(5, new ItemPlace(PlaceKind.Belt, Ally, Index: 2)),
            new MoveItemCommand(6, new ItemPlace(PlaceKind.Pack, Hero)),

            // A field the kind does not read is still written when set; the engine refuses it, not the log.
            new MoveItemCommand(7, new ItemPlace(PlaceKind.Pack, Hero, WeaponSetId.B, Hand.Off, 3)),
        ];
        var log = new CommandLog(7, [.. commands]);

        string json = log.Save();

        Assert.Contains("{\"type\":\"moveItem\",\"item\":1,\"place\":\"weaponSet\",\"owner\":1}", json);
        Assert.Contains("{\"type\":\"moveItem\",\"item\":2,\"place\":\"weaponSet\",\"owner\":2,\"set\":\"B\",\"hand\":\"Off\"}", json);
        Assert.Contains("{\"type\":\"moveItem\",\"item\":3,\"place\":\"armour\",\"owner\":1}", json);
        Assert.Contains("{\"type\":\"moveItem\",\"item\":4,\"place\":\"belt\",\"owner\":1}", json);
        Assert.Contains("{\"type\":\"moveItem\",\"item\":5,\"place\":\"belt\",\"owner\":2,\"index\":2}", json);
        Assert.Contains("{\"type\":\"moveItem\",\"item\":6,\"place\":\"pack\",\"owner\":1}", json);
        Assert.Contains("{\"type\":\"moveItem\",\"item\":7,\"place\":\"pack\",\"owner\":1,\"set\":\"B\",\"hand\":\"Off\",\"index\":3}", json);

        var loaded = CommandLog.Load(json);
        Assert.Equal(commands, loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());
    }

    [Fact]
    public void A_moveItem_with_an_undefined_enum_is_not_saved()
    {
        Assert.Throws<InvalidOperationException>(
            () => new CommandLog(7, [new MoveItemCommand(1, new ItemPlace((PlaceKind)9, Hero))]).Save());
        Assert.Throws<InvalidOperationException>(
            () => new CommandLog(7, [new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Hero, (WeaponSetId)9))]).Save());
        Assert.Throws<InvalidOperationException>(
            () => new CommandLog(7, [new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Hero, Hand: (Hand)9))]).Save());
    }

    [Theory]
    [InlineData("{\"type\":\"moveItem\",\"place\":\"pack\",\"owner\":1}")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"owner\":1}")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"pack\"}")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"partyKeys\",\"owner\":1}")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"Pack\",\"owner\":1}")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"weaponSet\",\"owner\":1,\"set\":\"C\"}")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"weaponSet\",\"owner\":1,\"hand\":\"Left\"}")]
    public void A_moveItem_missing_or_misspelling_a_field_is_refused(string command) =>
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(command)));

    [Theory]
    [InlineData("\"item\":1")]
    [InlineData("\"place\":\"pack\"")]
    [InlineData("\"owner\":1")]
    [InlineData("\"set\":\"B\"")]
    [InlineData("\"hand\":\"Off\"")]
    [InlineData("\"index\":1")]
    public void MoveItem_fields_on_another_command_are_refused(string field)
    {
        foreach (var command in new[]
        {
            "{\"type\":\"move\",\"unit\":1,\"dir\":\"E\"," + field + "}",
            "{\"type\":\"answer\",\"decision\":1,\"option\":0," + field + "}",
            "{\"type\":\"endTurn\",\"unit\":1," + field + "}",
            "{\"type\":\"stand\",\"unit\":1," + field + "}",
            "{\"type\":\"release\",\"unit\":1," + field + "}",
            "{\"type\":\"escape\",\"unit\":1,\"skill\":\"Athletics\"," + field + "}",
            "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"a.x\",\"self\":true," + field + "}",
            "{\"type\":\"setReactionPolicy\",\"unit\":1,\"ability\":\"a.x\",\"mode\":\"Always\"," + field + "}",
            "{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"Always\"," + field + "}",
        })
        {
            // The line itself loads without the field.
            CommandLog.Load(Log(command.Replace("," + field, "", StringComparison.Ordinal)));
            Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(command)));
        }
    }

    [Theory]
    [InlineData("\"unit\":1")]
    [InlineData("\"dir\":\"E\"")]
    [InlineData("\"decision\":1")]
    [InlineData("\"option\":0")]
    [InlineData("\"ability\":\"a.x\"")]
    [InlineData("\"targets\":[1]")]
    [InlineData("\"point\":{\"x\":1,\"y\":1}")]
    [InlineData("\"mode\":\"Always\"")]
    [InlineData("\"drag\":true")]
    [InlineData("\"self\":true")]
    [InlineData("\"skill\":\"Athletics\"")]
    [InlineData("\"attackMode\":\"throw\"")]
    [InlineData("\"declineVerb\":true")]
    public void Another_commands_fields_on_moveItem_are_refused(string field)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log("{\"type\":\"moveItem\",\"item\":1,\"place\":\"pack\",\"owner\":1}"));

        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"moveItem\",\"item\":1,\"place\":\"pack\",\"owner\":1," + field + "}")));
    }

    [Theory]
    [InlineData(AttackMode.Melee, "melee")]
    [InlineData(AttackMode.Throw, "throw")]
    [InlineData(AttackMode.Improvised, "improvised")]
    [InlineData(AttackMode.Unarmed, "unarmed")]
    [InlineData(AttackMode.Bash, "bash")]
    public void An_attack_mode_round_trips_through_the_log(AttackMode mode, string name)
    {
        var command = new UseAbilityCommand(Hero, "act.attack", new UnitsTarget([Ally]), mode);
        string json = new CommandLog(7, [command]).Save();

        Assert.Contains("{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2],\"attackMode\":\"" + name + "\"}", json);
        var loaded = CommandLog.Load(json);
        var back = Assert.IsType<UseAbilityCommand>(Assert.Single(loaded.Commands));
        Assert.Equal(mode, back.Mode);
        Assert.Equal(Ally, Assert.Single(Assert.IsType<UnitsTarget>(back.Target).Units));
        Assert.Equal(json, loaded.Save());
    }

    [Fact]
    public void A_plain_use_line_is_unchanged()
    {
        string json = new CommandLog(7, [new UseAbilityCommand(Hero, "act.attack", new UnitsTarget([Ally]))]).Save();

        Assert.Contains("{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2]}", json);
        Assert.DoesNotContain("attackMode", json);
        Assert.DoesNotContain("declineVerb", json);
        Assert.DoesNotContain("cure", json);
        var back = Assert.IsType<UseAbilityCommand>(Assert.Single(CommandLog.Load(json).Commands));
        Assert.Null(back.Mode);
        Assert.False(back.DeclineVerb);
        Assert.Null(back.Cure);
    }

    // --- The verb opt-out (M1-16c-2 Task 4, lead's call 6) ---

    [Theory]
    [InlineData(null, "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2],\"declineVerb\":true}")]
    [InlineData(AttackMode.Melee, "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2],\"attackMode\":\"melee\",\"declineVerb\":true}")]
    [InlineData(AttackMode.Bash, "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2],\"attackMode\":\"bash\",\"declineVerb\":true}")]
    public void A_verb_opt_out_round_trips_through_the_log(AttackMode? mode, string line)
    {
        var command = new UseAbilityCommand(Hero, "act.attack", new UnitsTarget([Ally]), mode, DeclineVerb: true);
        string json = new CommandLog(7, [command]).Save();

        Assert.Contains(line, json);
        var loaded = CommandLog.Load(json);
        var back = Assert.IsType<UseAbilityCommand>(Assert.Single(loaded.Commands));
        Assert.True(back.DeclineVerb);
        Assert.Equal(mode, back.Mode);
        Assert.Equal(json, loaded.Save());
    }

    [Fact]
    public void A_false_opt_out_is_refused()
    {
        string line = "{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2],\"declineVerb\":true}";
        CommandLog.Load(Log(line));

        var ex = Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log(line.Replace("\"declineVerb\":true", "\"declineVerb\":false", StringComparison.Ordinal))));
        Assert.Contains("declineVerb", ex.Message);
    }

    [Theory]
    [InlineData("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\"")]
    [InlineData("{\"type\":\"answer\",\"decision\":1,\"option\":0")]
    [InlineData("{\"type\":\"endTurn\",\"unit\":1")]
    [InlineData("{\"type\":\"stand\",\"unit\":1")]
    [InlineData("{\"type\":\"release\",\"unit\":1")]
    [InlineData("{\"type\":\"escape\",\"unit\":1,\"skill\":\"Athletics\"")]
    [InlineData("{\"type\":\"setReactionPolicy\",\"unit\":1,\"ability\":\"a.x\",\"mode\":\"Always\"")]
    [InlineData("{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"Always\"")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"pack\",\"owner\":1")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1")]
    [InlineData("{\"type\":\"shortRest\"")]
    public void Verb_opt_out_or_a_cure_on_another_command_is_refused(string open)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log(open + "}"));

        var ex = Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(open + ",\"declineVerb\":true}")));
        Assert.Contains("verb opt-out", ex.Message);

        // The condition a heal is to end (M1-21b) belongs to a use alone too.
        ex = Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(open + ",\"cure\":\"cond.dazed\"}")));
        Assert.Contains("carries a cure", ex.Message);
    }

    // --- The condition a talent on a heal is to end (M1-21b Task 4) ---

    [Fact]
    public void A_named_cure_round_trips_through_the_log()
    {
        string json = new CommandLog(7, [new UseAbilityCommand(Hero, "a.x", new SelfTarget(), Cure: "cond.dazed")]).Save();

        Assert.Contains("{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"a.x\",\"self\":true,\"cure\":\"cond.dazed\"}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal("cond.dazed", Assert.IsType<UseAbilityCommand>(Assert.Single(loaded.Commands)).Cure);
        Assert.Equal(json, loaded.Save());
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(json.Replace("\"cond.dazed\"", "1", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("\"Throw\"")]
    [InlineData("\"0\"")]
    [InlineData("0")]
    [InlineData("\"reach\"")]
    [InlineData("\"launcher\"")]
    [InlineData("\"\"")]
    public void A_bad_attack_mode_is_refused(string value) =>
        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"useAbility\",\"unit\":1,\"ability\":\"act.attack\",\"targets\":[2],\"attackMode\":" + value + "}")));

    [Theory]
    [InlineData("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\"")]
    [InlineData("{\"type\":\"answer\",\"decision\":1,\"option\":0")]
    [InlineData("{\"type\":\"endTurn\",\"unit\":1")]
    [InlineData("{\"type\":\"stand\",\"unit\":1")]
    [InlineData("{\"type\":\"release\",\"unit\":1")]
    [InlineData("{\"type\":\"escape\",\"unit\":1,\"skill\":\"Athletics\"")]
    [InlineData("{\"type\":\"setReactionPolicy\",\"unit\":1,\"ability\":\"a.x\",\"mode\":\"Always\"")]
    [InlineData("{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"Always\"")]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"pack\",\"owner\":1")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1")]
    [InlineData("{\"type\":\"shortRest\"")]
    public void Attack_mode_on_another_command_is_refused(string open)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log(open + "}"));

        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(open + ",\"attackMode\":\"throw\"}")));
    }

    [Theory]
    [InlineData(OnHitPolicy.Always)]
    [InlineData(OnHitPolicy.IfKills)]
    public void SetOnHitPolicy_round_trips(OnHitPolicy policy)
    {
        var command = new SetOnHitPolicyCommand(Hero, policy);
        string json = new CommandLog(7, [command]).Save();

        Assert.Contains($"{{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"{policy}\"}}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal<Command>([command], loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());

        var never = new SetOnHitPolicyCommand(Ally, OnHitPolicy.Never);
        Assert.Equal<Command>([never], CommandLog.Load(new CommandLog(7, [never]).Save()).Commands.ToArray());
    }

    [Theory]
    [InlineData("\"dir\":\"E\"")]
    [InlineData("\"decision\":1")]
    [InlineData("\"option\":0")]
    [InlineData("\"ability\":\"a.x\"")]
    public void Another_commands_fields_on_setOnHitPolicy_are_refused(string field)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log("{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"Always\"}"));

        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"Always\"," + field + "}")));
    }

    [Fact]
    public void A_mode_on_a_move_is_still_refused() =>
        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\",\"mode\":\"Always\"}")));

    // The mode is read per type: "AskMe" is a ReactionMode name, not an OnHitPolicy one.
    [Theory]
    [InlineData("Sometimes")]
    [InlineData("Ask")]
    [InlineData("AskMe")]
    public void A_bad_onHit_policy_is_refused(string name) =>
        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"setOnHitPolicy\",\"unit\":1,\"mode\":\"" + name + "\"}")));

    [Fact]
    public void Saving_an_undefined_onHit_policy_throws() =>
        Assert.Throws<InvalidOperationException>(
            () => new CommandLog(7, [new SetOnHitPolicyCommand(Hero, (OnHitPolicy)7)]).Save());

    [Fact]
    public void An_undefined_mode_refuses_to_save() =>
        Assert.Throws<InvalidOperationException>(
            () => new CommandLog(7, [new UseAbilityCommand(Hero, "act.attack", new UnitsTarget([Ally]), (AttackMode)99)]).Save());

    [Fact]
    public void A_moveItem_replays_to_the_same_digest()
    {
        var rules = ItemFixtures.Rules();
        var start = ItemFixtures.Seed(
            rules,
            GameState.Create(GridMap.Parse(".."), [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0)], 7),
            (ItemFixtures.Longsword, new PackSlot(Hero, 0), 1),
            (ItemFixtures.HealingPotion, new BeltSlot(Hero, 0), 2),
            (ItemFixtures.HealingPotion, new PackSlot(Hero, 1), 3),
            (ItemFixtures.Dagger, new WeaponSetSlot(Hero, WeaponSetId.A, Hand.Main), 1)).State;
        Command[] commands =
        [
            new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Hero)),
            new MoveItemCommand(3, new ItemPlace(PlaceKind.Belt, Hero)),
            new MoveItemCommand(4, new ItemPlace(PlaceKind.Pack, Ally)),
            new MoveItemCommand(2, new ItemPlace(PlaceKind.Belt, Ally, Index: 1)),
            new MoveItemCommand(1, new ItemPlace(PlaceKind.WeaponSet, Ally, WeaponSetId.B)),
        ];

        var live = start;
        foreach (var command in commands)
        {
            var r = Engine.Apply(live, command, rules);
            Assert.True(r.Ok, $"{command} was refused with {r.Error}.");
            live = r.State;
        }

        var loaded = CommandLog.Load(new CommandLog(7, [.. commands]).Save());
        var replayed = Replay.Run(start, loaded.Commands, rules);

        Assert.Equal(StateDigest.Of(live), StateDigest.Of(replayed));
        Assert.NotEqual(StateDigest.Of(start), StateDigest.Of(replayed));
        Assert.Equal(new WeaponSetSlot(Ally, WeaponSetId.B, Hand.Main), Inventory.Find(replayed, 1)!.Location);
    }

    // --- swapWeaponSets (M1-15b Task 4, plan call 4) ---

    [Fact]
    public void swapWeaponSets_round_trips()
    {
        var log = new CommandLog(7, [new SwapWeaponSetsCommand(Hero), new SwapWeaponSetsCommand(Ally)]);
        string json = log.Save();

        Assert.Contains("{\"type\":\"swapWeaponSets\",\"unit\":1}", json);
        Assert.Contains("{\"type\":\"swapWeaponSets\",\"unit\":2}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal<Command>([new SwapWeaponSetsCommand(Hero), new SwapWeaponSetsCommand(Ally)], loaded.Commands);
        Assert.Equal(json, loaded.Save());

        // The unit is required.
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log("{\"type\":\"swapWeaponSets\"}")));
    }

    [Theory]
    [InlineData("\"dir\":\"E\"")]
    [InlineData("\"decision\":1")]
    [InlineData("\"option\":0")]
    [InlineData("\"ability\":\"a.x\"")]
    [InlineData("\"targets\":[1]")]
    [InlineData("\"point\":{\"x\":1,\"y\":1}")]
    [InlineData("\"mode\":\"Always\"")]
    [InlineData("\"drag\":true")]
    [InlineData("\"self\":true")]
    [InlineData("\"skill\":\"Athletics\"")]
    [InlineData("\"attackMode\":\"throw\"")]
    [InlineData("\"declineVerb\":true")]
    public void Another_commands_fields_on_swapWeaponSets_are_refused(string field)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log("{\"type\":\"swapWeaponSets\",\"unit\":1}"));

        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"swapWeaponSets\",\"unit\":1," + field + "}")));
    }

    // --- swapHands (M1-16c-2 Task 14, lead's call 11) ---

    [Fact]
    public void swapHands_round_trips()
    {
        var log = new CommandLog(7, [new SwapHandsCommand(Hero), new SwapHandsCommand(Ally)]);
        string json = log.Save();

        Assert.Contains("{\"type\":\"swapHands\",\"unit\":1}", json);
        Assert.Contains("{\"type\":\"swapHands\",\"unit\":2}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal<Command>([new SwapHandsCommand(Hero), new SwapHandsCommand(Ally)], loaded.Commands);
        Assert.Equal(json, loaded.Save());
    }

    [Fact]
    public void A_swapHands_line_without_a_unit_is_refused() =>
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log("{\"type\":\"swapHands\"}")));

    [Theory]
    [InlineData("\"dir\":\"E\"")]
    [InlineData("\"decision\":1")]
    [InlineData("\"option\":0")]
    [InlineData("\"ability\":\"a.x\"")]
    [InlineData("\"targets\":[1]")]
    [InlineData("\"point\":{\"x\":1,\"y\":1}")]
    [InlineData("\"mode\":\"Always\"")]
    [InlineData("\"drag\":true")]
    [InlineData("\"self\":true")]
    [InlineData("\"skill\":\"Athletics\"")]
    [InlineData("\"attackMode\":\"throw\"")]
    [InlineData("\"declineVerb\":true")]
    [InlineData("\"item\":1")]
    public void Another_commands_fields_on_swapHands_are_refused(string field)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log("{\"type\":\"swapHands\",\"unit\":1}"));

        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"swapHands\",\"unit\":1," + field + "}")));
    }

    /// <summary>
    /// The per-type allow-list of item fields: each item command accepts exactly its own fields, and every other type
    /// refuses all of them. Tasks 5 and 6 add <c>unit</c> on <c>retrieve</c> and <c>decision</c> on <c>pickUp</c>.
    /// </summary>
    [Theory]
    [InlineData("{\"type\":\"moveItem\",\"item\":1,\"place\":\"pack\",\"owner\":1}", "\"unit\":1")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"item\":1")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"dir\":\"E\"")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"place\":\"pack\"")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"owner\":1")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"set\":\"B\"")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"hand\":\"Off\"")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"index\":1")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1}", "\"unit\":1")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1}", "\"dir\":\"E\"")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1}", "\"decision\":1")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1}", "\"option\":0")]
    [InlineData("{\"type\":\"swapWeaponSets\",\"unit\":1}", "\"place\":\"belt\"")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1}", "\"item\":1")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1}", "\"place\":\"pack\"")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1}", "\"owner\":1")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1}", "\"set\":\"B\"")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1}", "\"hand\":\"Off\"")]
    [InlineData("{\"type\":\"swapHands\",\"unit\":1}", "\"index\":1")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"place\":\"belt\"")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"owner\":1")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"set\":\"B\"")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"hand\":\"Off\"")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"index\":1")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"dir\":\"E\"")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"decision\":1")]
    [InlineData("{\"type\":\"pickUp\",\"unit\":1,\"item\":1}", "\"option\":0")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"place\":\"belt\"")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"owner\":1")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"set\":\"B\"")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"hand\":\"Off\"")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"index\":1")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"dir\":\"E\"")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"decision\":1")]
    [InlineData("{\"type\":\"drink\",\"unit\":1,\"item\":1}", "\"option\":0")]
    [InlineData("{\"type\":\"shortRest\"}", "\"item\":1")]
    [InlineData("{\"type\":\"shortRest\"}", "\"place\":\"belt\"")]
    [InlineData("{\"type\":\"shortRest\"}", "\"owner\":1")]
    [InlineData("{\"type\":\"shortRest\"}", "\"set\":\"B\"")]
    [InlineData("{\"type\":\"shortRest\"}", "\"hand\":\"Off\"")]
    [InlineData("{\"type\":\"shortRest\"}", "\"index\":1")]
    [InlineData("{\"type\":\"shortRest\"}", "\"dir\":\"E\"")]
    [InlineData("{\"type\":\"shortRest\"}", "\"decision\":1")]
    [InlineData("{\"type\":\"shortRest\"}", "\"option\":0")]
    [InlineData("{\"type\":\"shortRest\"}", "\"unit\":1")]
    [InlineData("{\"type\":\"endTurn\",\"unit\":1}", "\"item\":1")]
    public void Item_fields_are_refused_on_other_types(string line, string field)
    {
        // The line itself loads without the field.
        CommandLog.Load(Log(line));

        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(line[..^1] + "," + field + "}")));
    }

    // --- retrieve (M1-15b Task 5, plan call 5) ---

    [Fact]
    public void retrieve_round_trips()
    {
        Command[] commands =
        [
            new RetrieveCommand(1, new ItemPlace(PlaceKind.Belt, Hero)),
            new RetrieveCommand(2, new ItemPlace(PlaceKind.Belt, Ally, Index: 1)),
            new RetrieveCommand(3, new ItemPlace(PlaceKind.WeaponSet, Hero)),
            new RetrieveCommand(4, new ItemPlace(PlaceKind.WeaponSet, Ally, WeaponSetId.B, Hand.Off)),

            // A field or kind the command does not read is still written; the engine refuses it, not the log.
            new RetrieveCommand(5, new ItemPlace(PlaceKind.Pack, Hero, WeaponSetId.B, Hand.Off, 3)),
        ];
        var log = new CommandLog(7, [.. commands]);

        string json = log.Save();

        Assert.Contains("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\",\"owner\":1}", json);
        Assert.Contains("{\"type\":\"retrieve\",\"item\":2,\"place\":\"belt\",\"owner\":2,\"index\":1}", json);
        Assert.Contains("{\"type\":\"retrieve\",\"item\":3,\"place\":\"weaponSet\",\"owner\":1}", json);
        Assert.Contains("{\"type\":\"retrieve\",\"item\":4,\"place\":\"weaponSet\",\"owner\":2,\"set\":\"B\",\"hand\":\"Off\"}", json);
        Assert.Contains("{\"type\":\"retrieve\",\"item\":5,\"place\":\"pack\",\"owner\":1,\"set\":\"B\",\"hand\":\"Off\",\"index\":3}", json);

        var loaded = CommandLog.Load(json);
        Assert.Equal(commands, loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());

        // An undefined enum is not saved.
        Assert.Throws<InvalidOperationException>(
            () => new CommandLog(7, [new RetrieveCommand(1, new ItemPlace((PlaceKind)9, Hero))]).Save());
    }

    [Theory]
    [InlineData("{\"type\":\"retrieve\",\"place\":\"belt\",\"owner\":1}")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"owner\":1}")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"belt\"}")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"Belt\",\"owner\":1}")]
    [InlineData("{\"type\":\"retrieve\",\"item\":1,\"place\":\"weaponSet\",\"owner\":1,\"set\":\"C\"}")]
    public void A_retrieve_missing_or_misspelling_a_field_is_refused(string command) =>
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(command)));

    [Fact]
    public void A_logged_retrieve_replays()
    {
        var rules = ItemFixtures.Rules();
        var start = ItemFixtures.Seed(
            rules,
            GameState.Create(GridMap.Parse("...."), [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0)], 7),
            (ItemFixtures.HealingPotion, new PackSlot(Hero, 0), 2),
            (ItemFixtures.Longsword, new PackSlot(Ally, 0), 1)).State;
        Command[] commands =
        [
            new RetrieveCommand(1, new ItemPlace(PlaceKind.Belt, Hero, Index: 1)),
            new RetrieveCommand(2, new ItemPlace(PlaceKind.WeaponSet, Ally, WeaponSetId.B)),
        ];

        var live = start;
        foreach (var command in commands)
        {
            var r = Engine.Apply(live, command, rules);
            Assert.True(r.Ok, $"{command} was refused with {r.Error}.");
            live = r.State;
        }

        var replayed = Replay.Run(start, CommandLog.Load(new CommandLog(7, [.. commands]).Save()).Commands, rules);

        Assert.Equal(StateDigest.Of(live), StateDigest.Of(replayed));
        Assert.Equal(new BeltSlot(Hero, 1), Inventory.Find(replayed, 1)!.Location);
        Assert.Equal(new WeaponSetSlot(Ally, WeaponSetId.B, Hand.Main), Inventory.Find(replayed, 2)!.Location);
    }

    // --- pickUp (M1-15b Task 6, plan call 6) ---

    [Fact]
    public void pickUp_round_trips()
    {
        Command[] commands = [new PickUpCommand(Hero, 4), new PickUpCommand(Ally, 1)];
        var log = new CommandLog(7, [.. commands]);

        string json = log.Save();

        Assert.Contains("{\"type\":\"pickUp\",\"unit\":1,\"item\":4}", json);
        Assert.Contains("{\"type\":\"pickUp\",\"unit\":2,\"item\":1}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal(commands, loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());

        // The unit and the item are required.
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log("{\"type\":\"pickUp\",\"item\":1}")));
        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log("{\"type\":\"pickUp\",\"unit\":1}")));
    }

    [Fact]
    public void A_logged_pickUp_replays()
    {
        var rules = ItemFixtures.Rules();
        var start = ItemFixtures.Fight(
            GameState.Create(
                GridMap.Parse("...."),
                [Fixtures.U(1, 0, 0), Fixtures.U(2, 1, 0), new Unit(new UnitId(3), new GridPos(3, 0), Faction.Enemy, [], Fixtures.EnemyStats, 12)],
                7),
            Hero,
            Ally,
            new UnitId(3));
        start = ItemFixtures.Seed(
            rules, start, (ItemFixtures.HealingPotion, new GroundSpot(new GridPos(1, 0), 1), 2), (ItemFixtures.Shield, new GroundSpot(new GridPos(0, 0), 1), 1)).State;
        Command[] commands = [new PickUpCommand(Hero, 1), new EndTurnCommand(Hero), new PickUpCommand(Ally, 2)];

        var live = start;
        foreach (var command in commands)
        {
            var r = Engine.Apply(live, command, rules);
            Assert.True(r.Ok, $"{command} was refused with {r.Error}.");
            live = r.State;
        }

        var replayed = Replay.Run(start, CommandLog.Load(new CommandLog(7, [.. commands]).Save()).Commands, rules);

        Assert.Equal(StateDigest.Of(live), StateDigest.Of(replayed));
        Assert.Equal(new BeltSlot(Hero, 0), Inventory.Find(replayed, 1)!.Location);
        Assert.Equal(new ClaimedBy(Ally, 1), Inventory.Find(replayed, 2)!.Location);
    }

    // --- shortRest (M1-18b Task 5) ---

    [Fact]
    public void shortRest_round_trips()
    {
        string json = new CommandLog(7, [new ShortRestCommand()]).Save();

        Assert.Contains("{\"type\":\"shortRest\"}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal(new ShortRestCommand(), Assert.Single(loaded.Commands));
        Assert.Equal(json, loaded.Save());
    }

    // --- drink (M1-18a Task 6) ---

    [Fact]
    public void drink_round_trips()
    {
        Command[] commands = [new DrinkCommand(Hero, 3), new DrinkCommand(Ally, 1)];
        string json = new CommandLog(7, [.. commands]).Save();

        Assert.Contains("{\"type\":\"drink\",\"unit\":1,\"item\":3}", json);
        Assert.Contains("{\"type\":\"drink\",\"unit\":2,\"item\":1}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal(commands, loaded.Commands.ToArray());
        Assert.Equal(json, loaded.Save());
    }

    [Theory]
    [InlineData("{\"type\":\"drink\",\"item\":1}", "unit")]
    [InlineData("{\"type\":\"drink\",\"unit\":1}", "item")]
    public void A_drink_line_missing_a_field_is_refused(string line, string field)
    {
        var ex = Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(line)));
        Assert.Contains($"drink {field}", ex.Message);
    }

    // --- lunging (M1-16e-4 Task 7, lead's call 15) ---

    [Fact]
    public void A_lunging_line_round_trips()
    {
        var command = new LungingCommand(new UnitId(1), new UnitId(3));
        string json = new CommandLog(7, [command]).Save();

        Assert.Contains("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3]}", json);
        var loaded = CommandLog.Load(json);
        Assert.Equal<Command>([command], loaded.Commands);
        Assert.Equal(json, loaded.Save());
    }

    [Theory]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3,4]}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[]}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"point\":{\"x\":0,\"y\":0}}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"dir\":\"E\"}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"self\":true}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"decision\":1}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"option\":0}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"item\":1}")]
    [InlineData("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3],\"ability\":\"a.x\"}")]
    [InlineData("{\"type\":\"lunging\",\"targets\":[3]}")]
    public void Bad_lunging_lines_are_refused(string line)
    {
        // The good line loads.
        CommandLog.Load(Log("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3]}"));

        Assert.Throws<SnapshotFormatException>(() => CommandLog.Load(Log(line)));
    }

    [Fact]
    public void A_lunging_line_with_two_targets_names_the_rule()
    {
        var ex = Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"lunging\",\"unit\":1,\"targets\":[3,4]}")));
        Assert.Contains("a lunging command names exactly one target", ex.Message);
    }

    [Fact]
    public void A_move_line_with_targets_is_still_refused()
    {
        // pin: passes at HEAD. The ability-use guard now lets targets through on lunging only; its positive control is
        // A_lunging_line_round_trips, which fails without the change.
        CommandLog.Load(Log("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\"}"));

        Assert.Throws<SnapshotFormatException>(
            () => CommandLog.Load(Log("{\"type\":\"move\",\"unit\":1,\"dir\":\"E\",\"targets\":[3]}")));
    }
}
