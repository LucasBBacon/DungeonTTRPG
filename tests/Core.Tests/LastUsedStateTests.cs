using System.Collections.Immutable;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-16b-2 Task 5 (WA-51, W 20.3): <see cref="Unit.LastUsed"/>, the turn id each key was last used on: its shape, save and
/// load checks, on states built by hand (Task 13 writes it at runtime: <c>ExploitTests</c>). The sort rule has no
/// test of its own until a second key exists (M1-16c verbs): with one key, "unsorted" cannot be built apart from
/// "duplicate".
/// </summary>
public class LastUsedStateTests
{
    private static GameState With(params TurnKeyUse[] uses) =>
        GameState.Create(GridMap.Parse("....."), [Fixtures.U(1, 0, 0) with { LastUsed = [.. uses] }], 7, hero: null);

    [Fact]
    public void LastUsed_round_trips()
    {
        var s = With(new TurnKeyUse("exploit", 3)) with { TurnId = 3 };
        var json = Snapshot.Save(s);
        Assert.Contains("\"lastUsed\":[{\"key\":\"exploit\",\"turnId\":3}]", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(new TurnKeyUse("exploit", 3), Assert.Single(loaded.Units[0].LastUsed));
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));
    }

    [Fact]
    public void A_verb_key_round_trips_and_reaches_the_digest()
    {
        var s = With(new TurnKeyUse("verb.graze", 3), new TurnKeyUse("verb.skewer", 2)) with { TurnId = 3 };
        var json = Snapshot.Save(s);
        Assert.Contains("\"lastUsed\":[{\"key\":\"verb.graze\",\"turnId\":3},{\"key\":\"verb.skewer\",\"turnId\":2}]", json);

        var loaded = Snapshot.Load(json);
        Assert.Equal(s.Units[0].LastUsed.ToArray(), loaded.Units[0].LastUsed.ToArray());
        Assert.Equal(StateDigest.Of(s), StateDigest.Of(loaded));
        Assert.Equal(json, Snapshot.Save(loaded));

        var changed = With(new TurnKeyUse("verb.graze", 3), new TurnKeyUse("verb.skewer", 1)) with { TurnId = 3 };
        Assert.NotEqual(StateDigest.Of(s), StateDigest.Of(changed));
    }

    [Fact]
    public void TurnKeys_are_sorted_and_named()
    {
        Assert.Equal(new[] { "exploit", "offHand", "verb.cleave", "verb.graze", "verb.skewer" }, TurnKeys.All.ToArray());
    }

    [Fact]
    public void RoundKeys_are_sorted_and_named()
    {
        Assert.Equal(new[] { "topple", "verbMoved" }, RoundKeys.All.ToArray());
    }

    [Fact]
    public void An_unset_LastUsed_is_empty_and_saved_as_an_empty_array()
    {
        var s = With();
        Assert.False(s.Units[0].LastUsed.IsDefault);
        Assert.Empty(s.Units[0].LastUsed);
        Assert.Contains("\"lastUsed\":[]", Snapshot.Save(s));
        Assert.False((Fixtures.U(1, 0, 0) with { LastUsed = default }).LastUsed.IsDefault);
    }

    [Fact]
    public void A_key_used_on_a_different_turn_changes_the_digest()
    {
        Assert.NotEqual(StateDigest.Of(With(new TurnKeyUse("exploit", 1))), StateDigest.Of(With(new TurnKeyUse("exploit", 2))));
        Assert.NotEqual(StateDigest.Of(With()), StateDigest.Of(With(new TurnKeyUse("exploit", 0))));
    }

    [Fact]
    public void A_duplicate_key_is_refused_at_Create()
    {
        Assert.Throws<ArgumentException>(() => With(new TurnKeyUse("exploit", 1), new TurnKeyUse("exploit", 2)));
    }

    [Fact]
    public void An_unknown_key_is_refused_at_Create()
    {
        Assert.Throws<ArgumentException>(() => With(new TurnKeyUse("graze", 1)));
    }

    [Fact]
    public void A_negative_turn_id_is_refused_at_Create()
    {
        Assert.Throws<ArgumentException>(() => With(new TurnKeyUse("exploit", -1)));
    }

    [Fact]
    public void A_turn_id_above_the_current_one_is_refused_on_load()
    {
        var json = Snapshot.Save(With(new TurnKeyUse("exploit", 3)) with { TurnId = 3 });
        var bad = json.Replace("\"lastUsed\":[{\"key\":\"exploit\",\"turnId\":3}]", "\"lastUsed\":[{\"key\":\"exploit\",\"turnId\":9}]");
        Assert.NotEqual(json, bad);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(bad));
    }

    [Fact]
    public void A_hand_edited_load_with_a_bad_LastUsed_is_refused()
    {
        var json = Snapshot.Save(With() with { TurnId = 3 });
        Assert.Contains("\"lastUsed\":[]", json);
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"lastUsed\":[]", "\"lastUsed\":[{\"key\":\"exploit\",\"turnId\":9}]")));
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"lastUsed\":[]", "\"lastUsed\":[{\"key\":\"graze\",\"turnId\":1}]")));
        Assert.Throws<SnapshotFormatException>(
            () => Snapshot.Load(json.Replace("\"lastUsed\":[]", "\"lastUsed\":[{\"key\":\"exploit\",\"turnId\":-1}]")));
    }

    [Fact]
    public void A_save_without_lastUsed_is_refused()
    {
        var json = Snapshot.Save(With());
        Assert.Contains(",\"lastUsed\":[]", json);
        Assert.Throws<SnapshotFormatException>(() => Snapshot.Load(json.Replace(",\"lastUsed\":[]", "")));
    }
}
