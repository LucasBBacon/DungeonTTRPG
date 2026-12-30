using System.Collections.Immutable;
using Dungeon.Core.AbilityModel;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Dungeon.Sim.Tools;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The verb records, <c>items/verbs.json</c> (M1-16a Task 3, plan call 4): the 11 M1 verbs of W 7.1 and W 20.1, the 4
/// data-only M2 stub verbs the stub families name, their name and text strings, the load refusals and the rules-context
/// lookups. Verbs are data only in 16a: nothing reads them. Every refusal names its file and JSON path (MAIN 6.5).
/// </summary>
public class VerbRecordTests
{
    private const string StringsFile = "strings/en.json";

    private const string SrdPrefix = "SRD 5.2.1, Weapon Mastery Properties (p. 90): ";

    private static readonly string[] M1Verbs =
    [
        "verb.aim", "verb.cleave", "verb.graze", "verb.lunge", "verb.nick", "verb.parry",
        "verb.pry", "verb.push", "verb.receive", "verb.skewer", "verb.topple",
    ];

    private static readonly string[] StubVerbs = ["verb.flourish", "verb.hook", "verb.puncture", "verb.vex"];

    // One verb that passes every load rule, so each refusal case changes exactly one thing.
    private const string Fixture =
        """
        {"verbs": [{"id": "verb.test", "kind": "position", "wave": "M1", "oncePer": "round", "trigger": "onHit", "modes": ["melee", "thrown"], "previewHint": "landingSquare", "effectKinds": ["forcedMove"], "verbSourcedMove": true, "optional": true, "hook": "hook.verb.push"}]}
        """;

    private const string FixtureStrings =
        """{"strings": [{"key": "verb.test.name", "text": "Test", "field": "name"}, {"key": "verb.test.text", "text": "A test verb.", "field": "line"}]}""";

    // --- The repository content ---

    [Fact]
    public void Exactly_the_11_M1_verbs_and_the_4_stub_verbs_ship()
    {
        var content = ItemFixtures.Repository();
        var verbs = content.All<VerbDefinition>();
        string[] expected = [.. M1Verbs.Concat(StubVerbs).Order(StringComparer.Ordinal)];

        Assert.Equal(15, verbs.Length);
        Assert.Equal(expected, verbs.Select(v => v.Id).ToArray());

        // The file itself is ordinal by id.
        Assert.Equal(expected, content.RecordsIn(VerbsKind.File).Select(r => r.Id).ToArray());

        Assert.All(verbs, v => Assert.Equal(VerbsKind.File, v.File));
        Assert.All(verbs.Where(v => M1Verbs.Contains(v.Id)), v => Assert.Equal(Wave.M1, v.Wave));
        Assert.All(verbs.Where(v => StubVerbs.Contains(v.Id)), v => Assert.Equal(Wave.M2, v.Wave));
    }

    [Theory]
    [InlineData("verb.hook", VerbKind.Position, "melee,thrown,launcher", false, false)]
    [InlineData("verb.vex", VerbKind.Tempo, "melee,thrown,launcher", true, true)]
    [InlineData("verb.flourish", VerbKind.Tempo, "melee", false, false)]
    [InlineData("verb.puncture", VerbKind.Penetrate, "melee,thrown,launcher", false, false)]
    public void A_stub_verb_loads_and_carries_no_behaviour_fields_beyond_the_minimum(
        string id, VerbKind kind, string modes, bool srd, bool adapted)
    {
        var v = Verb(id);

        // The minimum: kind, wave, the placeholder trigger and modes, and the SRD flags.
        Assert.Equal(kind, v.Kind);
        Assert.Equal(Wave.M2, v.Wave);
        Assert.Equal(VerbTrigger.OnHit, v.Trigger);
        Assert.Equal(Modes(modes), v.Modes.ToArray());
        Assert.Equal((srd, adapted), (v.Srd, v.Adapted));
        Assert.Equal(srd ? SrdPrefix + "Vex" : null, v.SrdSource);

        // Every other field is its default.
        Assert.Equal(OncePer.None, v.OncePer);
        Assert.False(v.OwnTurnOnly);
        Assert.False(v.StrengthOnly);
        Assert.False(v.VerbSourcedMove);
        Assert.Equal(VerbPreviewHint.None, v.PreviewHint);
        Assert.Empty(v.ConditionsUsed);
        Assert.Empty(v.EffectKinds);
        Assert.False(v.IsReaction);
        Assert.Null(v.Policy);
        Assert.False(v.Optional);
        Assert.Null(v.Hook);
    }

    [Theory]
    [InlineData("verb.push", VerbKind.Position, OncePer.Round, VerbTrigger.OnHit, "melee,thrown,launcher", false, false, true, VerbPreviewHint.LandingSquare, "", "forcedMove", "", true, true, true)]
    [InlineData("verb.topple", VerbKind.Position, OncePer.Round, VerbTrigger.OnHit, "melee,thrown,launcher", false, false, false, VerbPreviewHint.None, "cond.prone", "condition", "", true, true, true)]
    [InlineData("verb.cleave", VerbKind.ReachOut, OncePer.Turn, VerbTrigger.OnHit, "melee", false, false, false, VerbPreviewHint.SecondTarget, "", "secondTarget", "", true, true, true)]
    [InlineData("verb.skewer", VerbKind.ReachOut, OncePer.Turn, VerbTrigger.OnHit, "melee,thrown,launcher", false, false, false, VerbPreviewHint.SecondTarget, "", "secondTarget", "", false, false, false)]
    [InlineData("verb.nick", VerbKind.Tempo, OncePer.Turn, VerbTrigger.OffHandAttack, "melee,thrown", false, false, false, VerbPreviewHint.None, "", "extraAttack", "", false, true, false)]
    [InlineData("verb.lunge", VerbKind.Tempo, OncePer.Turn, VerbTrigger.OnAttack, "melee,thrown,launcher", true, false, false, VerbPreviewHint.QualifyingSquares, "", "advantage", "", false, false, false)]
    [InlineData("verb.aim", VerbKind.Tempo, OncePer.Turn, VerbTrigger.OnAttack, "melee,thrown,launcher", true, false, false, VerbPreviewHint.PlantedBadge, "", "advantage", "", false, false, false)]
    [InlineData("verb.parry", VerbKind.Guard, OncePer.None, VerbTrigger.EnemyMeleeRoll, "melee", false, false, false, VerbPreviewHint.WardAc, "", "reaction", "ifItChangesOutcome", false, false, false)]
    [InlineData("verb.receive", VerbKind.Guard, OncePer.None, VerbTrigger.EnemyEntersZone, "melee,thrown,launcher", false, false, false, VerbPreviewHint.ZoneRing, "", "reaction", "always", false, false, false)]
    [InlineData("verb.graze", VerbKind.Penetrate, OncePer.Turn, VerbTrigger.OnMiss, "melee,thrown,launcher", false, true, false, VerbPreviewHint.None, "", "missDamage", "", false, true, true)]
    [InlineData("verb.pry", VerbKind.Penetrate, OncePer.None, VerbTrigger.OnAttack, "melee,thrown,launcher", false, false, false, VerbPreviewHint.None, "", "acIgnore", "", false, false, false)]
    public void Each_verb_matches_W_7_1(
        string id,
        VerbKind kind,
        OncePer oncePer,
        VerbTrigger trigger,
        string modes,
        bool ownTurnOnly,
        bool strengthOnly,
        bool verbSourcedMove,
        VerbPreviewHint previewHint,
        string conditionsUsed,
        string effectKinds,
        string policy,
        bool optional,
        bool srd,
        bool adapted)
    {
        var v = Verb(id);

        Assert.Equal(kind, v.Kind);
        Assert.Equal(Wave.M1, v.Wave);
        Assert.Equal(oncePer, v.OncePer);
        Assert.Equal(trigger, v.Trigger);
        Assert.Equal(Modes(modes), v.Modes.ToArray());
        Assert.Equal(ownTurnOnly, v.OwnTurnOnly);
        Assert.Equal(strengthOnly, v.StrengthOnly);
        Assert.Equal(verbSourcedMove, v.VerbSourcedMove);
        Assert.Equal(previewHint, v.PreviewHint);
        Assert.Equal(Split(conditionsUsed), v.ConditionsUsed.ToArray());
        Assert.Equal(Split(effectKinds).Select(Effect).ToArray(), v.EffectKinds.ToArray());

        // A reaction verb carries its policy, with the nonMinion target filter (W 7.1); no other verb has either.
        bool isReaction = policy.Length > 0;
        Assert.Equal(isReaction, v.IsReaction);
        Assert.Equal(
            isReaction ? new VerbPolicy(Enum.Parse<ReactionMode>(policy, ignoreCase: true), VerbTargetFilter.NonMinion) : null,
            v.Policy);

        Assert.Equal(optional, v.Optional);
        Assert.Equal((srd, adapted), (v.Srd, v.Adapted));
        Assert.Equal(srd ? SrdPrefix + Capitalised(id) : null, v.SrdSource);
    }

    [Fact]
    public void Each_built_verb_names_its_hook()
    {
        foreach (string id in M1Verbs)
        {
            var v = Verb(id);
            Assert.Equal("hook." + id, v.Hook);

            // The hook's trigger is the record's own.
            Assert.Equal(v.Trigger, VerbHooks.TriggerOf(v.Hook!));
        }

        Assert.Equal(M1Verbs.Select(id => "hook." + id).Order(StringComparer.Ordinal).ToArray(), VerbHooks.Known.ToArray());
        Assert.Null(VerbHooks.TriggerOf("hook.verb.test"));
        Assert.All(StubVerbs, id => Assert.Null(Verb(id).Hook));
    }

    // W 21.2 box 3 (M1-16c-2 Task 15): each built verb's previewHint, and the reader that shows it. A hint read by a
    // later milestone is pinned here so that milestone finds it unchanged.
    [Theory]
    [InlineData("verb.aim", VerbPreviewHint.PlantedBadge)] // M1-25: the badge; the preview already shows ExploitDice.
    [InlineData("verb.cleave", VerbPreviewHint.SecondTarget)] // VerbPreview.Second.
    [InlineData("verb.graze", VerbPreviewHint.None)] // No reader: the line's chance and parts say it all.
    [InlineData("verb.lunge", VerbPreviewHint.QualifyingSquares)] // M1-25: the qualifying-square overlay.
    [InlineData("verb.nick", VerbPreviewHint.None)] // No reader: Nick shows as the off-hand attack's cost.
    [InlineData("verb.parry", VerbPreviewHint.WardAc)] // VerbPreview with Verb == "verb.parry": its Setup the plain one, the target's the warded (M1-16d-1).
    [InlineData("verb.pry", VerbPreviewHint.None)] // VerbPreview with Verb == "verb.pry" (M1-17b): no hint; its Setup is the visible-AC setup.
    [InlineData("verb.push", VerbPreviewHint.LandingSquare)] // VerbPreview.Landing.
    [InlineData("verb.receive", VerbPreviewHint.ZoneRing)] // Queries.ReceiveRing (M1-16d-2); drawn in M1-25.
    [InlineData("verb.skewer", VerbPreviewHint.SecondTarget)] // VerbPreview.Second.
    [InlineData("verb.topple", VerbPreviewHint.None)] // No reader: the line's save setup is the preview.
    public void Each_built_verbs_preview_hint_has_a_reader(string id, VerbPreviewHint hint) =>
        Assert.Equal(hint, Verb(id).PreviewHint);

    [Fact]
    public void The_preview_hint_rows_are_the_M1_verbs()
    {
        var rows = typeof(VerbRecordTests).GetMethod(nameof(Each_built_verbs_preview_hint_has_a_reader))!
            .GetCustomAttributes(typeof(InlineDataAttribute), false).Cast<InlineDataAttribute>()
            .Select(a => (string)a.GetData(null!).Single()[0]).ToArray();
        Assert.Equal(M1Verbs, rows);
    }

    [Theory]
    [InlineData("verb.push", "Push", "On a hit, you may push the target 1 square straight away. It cannot push a unit more than one size larger than you.")]
    [InlineData("verb.hook", "Hook", "On a hit, you may pull the target 1 square toward you. If it is already adjacent, you may instead shift it up to 2 squares around you, to another unoccupied square adjacent to you. Same size limit.")]
    [InlineData("verb.topple", "Topple", "On a hit, you may have the target make a Fortitude save against your ability difficulty or fall Prone.")]
    [InlineData("verb.cleave", "Cleave", "Once per turn, after a melee hit, you may make one attack roll against a different hostile adjacent to the first target and within your reach. Damage is the weapon's dice only (Strength only if negative).")]
    [InlineData("verb.skewer", "Skewer", "Once per turn, on a hit, the unit on the next square beyond the target along your line also takes the weapon's dice if the same roll meets its AC. Allies are never hit; the effect stops at them.")]
    [InlineData("verb.nick", "Nick", "The off-hand attack made with this weapon is part of the Attack action instead of a bonus action, once per turn. It may be a throw.")]
    [InlineData("verb.vex", "Vex", "Once per turn, on a damaging hit made without advantage (net roll mode normal or disadvantage), gain Helped. It ends at the end of your next turn.")]
    [InlineData("verb.lunge", "Lunge", "On your own turn: if you moved at least 2 squares this turn and are adjacent to a target you were not adjacent to at turn start, your first attack against it after that movement has advantage.")]
    [InlineData("verb.flourish", "Flourish", "On your own turn, once per turn, after a melee hit, you may step 1 square without spending speed. The unit you hit makes no opportunity attack for that step; other units do.")]
    [InlineData("verb.aim", "Aim", "On your own turn, your first attack made before you move counts as having advantage for Exploit (it does not gain advantage).")]
    [InlineData("verb.parry", "Parry", "Reaction: +2 AC against one melee attack roll. By default, used only when it changes the outcome. Not against minions.")]
    [InlineData("verb.receive", "Receive", "Reaction: when a hostile enters your threatened zone from outside it by its own movement, make one attack with this weapon. Used every time by default. Not against minions.")]
    [InlineData("verb.graze", "Graze", "Once per turn, when a Strength attack with this weapon misses, the target takes your Strength modifier (if positive) as the weapon's damage type. No rider, no verb. Never on a miss caused by a reaction (Parry, Interpose or any reaction AC bonus). A natural 1 allows it. Minions take none.")]
    [InlineData("verb.pry", "Pry", "This attack ignores the target's shield bonus and Interpose.")]
    [InlineData("verb.puncture", "Puncture", "This attack doubles piercing's armour reduction.")]
    public void Each_verb_has_its_name_and_W_7_1_text(string id, string name, string text)
    {
        var content = ItemFixtures.Repository();

        var nameEntry = content.Find<StringEntry>(id + ".name")!;
        Assert.Equal((name, StringField.Name), (nameEntry.Text, nameEntry.Field));

        var textEntry = content.Find<StringEntry>(id + ".text")!;
        Assert.Equal((text, StringField.Line), (textEntry.Text, textEntry.Field));

        // No spec marker survives the stripping rule.
        Assert.DoesNotContain("(W-", textEntry.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("AR-42", textEntry.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("7.6", textEntry.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("*", textEntry.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("`", textEntry.Text, StringComparison.Ordinal);

        // Player-facing English: no record field or enum value (Parry's and Receive's W 7.1 policy and filter are
        // reworded).
        foreach (string code in new[] { "policy", "ifItChangesOutcome", "nonMinion", "always", "isReaction" })
        {
            Assert.DoesNotContain(code, textEntry.Text, StringComparison.Ordinal);
        }
    }

    // --- The load refusals ---

    [Theory]
    [InlineData("\"id\": \"verb.test\"", "\"id\": \"push\"", "$.verbs[0].id")]
    [InlineData("\"optional\": true", "\"optional\": true, \"policy\": {\"kind\": \"always\", \"filter\": \"nonMinion\"}", "$.verbs[0].policy")]
    [InlineData("\"optional\": true", "\"optional\": true, \"isReaction\": true", "$.verbs[0].isReaction")]
    [InlineData("\"trigger\": \"onHit\"", "\"trigger\": \"enemyMeleeRoll\"", "$.verbs[0].trigger")]
    [InlineData("\"trigger\": \"onHit\"", "\"trigger\": \"enemyEntersZone\"", "$.verbs[0].trigger")]
    [InlineData("\"optional\": true", "\"optional\": true, \"isReaction\": true, \"policy\": {\"kind\": \"always\", \"filter\": \"nonMinion\"}", "$.verbs[0].trigger")]
    [InlineData("\"modes\": [\"melee\", \"thrown\"]", "\"modes\": []", "$.verbs[0].modes")]
    [InlineData("\"modes\": [\"melee\", \"thrown\"]", "\"modes\": [\"melee\", \"melee\"]", "$.verbs[0].modes[1]")]
    [InlineData("\"modes\": [\"melee\", \"thrown\"], ", "", "$.verbs[0].modes")]
    [InlineData("\"modes\": [\"melee\", \"thrown\"]", "\"modes\": [\"reach\"]", "$.verbs[0].modes[0]")]
    [InlineData("\"trigger\": \"onHit\"", "\"trigger\": \"onMiss\"", "$.verbs[0].optional")]
    [InlineData("\"effectKinds\": [\"forcedMove\"]", "\"effectKinds\": [\"selfMove\"]", "$.verbs[0].verbSourcedMove")]
    [InlineData("\"effectKinds\": [\"forcedMove\"]", "\"effectKinds\": [\"stun\"]", "$.verbs[0].effectKinds[0]")]
    [InlineData("\"wave\": \"M1\"", "\"wave\": \"m1\"", "$.verbs[0].wave")]
    [InlineData("\"kind\": \"position\"", "\"kind\": \"Position\"", "$.verbs[0].kind")]
    [InlineData("\"hook\": \"hook.verb.push\"", "\"hook\": \"hook.verb.test\"", "$.verbs[0].hook")]
    [InlineData("\"wave\": \"M1\"", "\"wave\": \"M2\"", "$.verbs[0].hook")]
    [InlineData(", \"hook\": \"hook.verb.push\"", "", "$.verbs[0].hook")]
    [InlineData("hook.verb.push", "hook.verb.graze", "$.verbs[0].hook")]
    [InlineData("\"optional\": true", "\"optional\": true, \"mastery\": \"push\"", "$.verbs[0].mastery")]
    [InlineData(OnHitBody, ParryBody + "askMe" + ParryTail, "$.verbs[0].policy.kind")]
    [InlineData(OnHitBody, ParryBody + "whilePoolAtLeastHalf" + ParryTail, "$.verbs[0].policy.kind")]
    [InlineData(OnHitBody, ReceiveBody + "ifItChangesOutcome" + ReceiveTail, "$.verbs[0].policy.kind")]
    public void Verb_file_refusals(string from, string to, string field)
    {
        Assert.Contains(from, Fixture, StringComparison.Ordinal);
        string text = Fixture.Replace(from, to, StringComparison.Ordinal);
        Assert.NotEqual(Fixture, text);

        var ex = Assert.Throws<ContentLoadException>(() => Load(text));

        Assert.Equal((VerbsKind.File, field), (ex.File, ex.Field));
    }

    // The fixture's body from its trigger to its hook, and a Parry-shaped and a Receive-shaped reaction body to put in its
    // place, each split at its policy kind (M1-16d-1 Task 7: the loader refuses a policy no verb can follow).
    private const string OnHitBody =
        "\"trigger\": \"onHit\", \"modes\": [\"melee\", \"thrown\"], \"previewHint\": \"landingSquare\", \"effectKinds\": [\"forcedMove\"], \"verbSourcedMove\": true, \"optional\": true, \"hook\": \"hook.verb.push\"";

    private const string ParryBody =
        "\"trigger\": \"enemyMeleeRoll\", \"modes\": [\"melee\"], \"previewHint\": \"wardAc\", \"effectKinds\": [\"reaction\"], \"isReaction\": true, \"policy\": {\"kind\": \"";

    private const string ParryTail = "\", \"filter\": \"nonMinion\"}, \"hook\": \"hook.verb.parry\"";

    private const string ReceiveBody =
        "\"trigger\": \"enemyEntersZone\", \"modes\": [\"melee\"], \"previewHint\": \"zoneRing\", \"effectKinds\": [\"reaction\"], \"isReaction\": true, \"policy\": {\"kind\": \"";

    private const string ReceiveTail = "\", \"filter\": \"nonMinion\"}, \"hook\": \"hook.verb.receive\"";

    [Theory]
    [InlineData(ParryBody + "ifItChangesOutcome" + ParryTail, ReactionMode.IfItChangesOutcome)]
    [InlineData(ParryBody + "always" + ParryTail, ReactionMode.Always)]
    [InlineData(ParryBody + "never" + ParryTail, ReactionMode.Never)]
    [InlineData(ReceiveBody + "always" + ReceiveTail, ReactionMode.Always)]
    [InlineData(ReceiveBody + "never" + ReceiveTail, ReactionMode.Never)]
    public void A_reaction_verb_with_a_policy_it_can_follow_loads(string body, ReactionMode kind)
    {
        // The controls for the policy-kind refusals: the same bodies, with a kind the verb can follow.
        string text = Fixture.Replace(OnHitBody, body, StringComparison.Ordinal);
        Assert.NotEqual(Fixture, text);

        Assert.Equal(new VerbPolicy(kind, VerbTargetFilter.NonMinion), Load(text).All<VerbDefinition>().Single().Policy);
    }

    [Fact]
    public void The_fixture_loads() =>
        Assert.Equal("verb.test", Load(Fixture).All<VerbDefinition>().Single().Id);

    [Theory]
    [InlineData("verb.test.name")]
    [InlineData("verb.test.text")]
    public void A_verb_without_a_name_or_text_string_is_refused(string missing)
    {
        string strings = missing == "verb.test.name"
            ? """{"strings": [{"key": "verb.test.text", "text": "A test verb.", "field": "line"}]}"""
            : """{"strings": [{"key": "verb.test.name", "text": "Test", "field": "name"}]}""";

        var ex = Assert.Throws<ContentLoadException>(() => Load(Fixture, strings));

        Assert.Equal((VerbsKind.File, "$.verbs[0].id"), (ex.File, ex.Field));
        Assert.Contains(missing, ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_second_target_rate_naming_no_verb_is_refused()
    {
        var files = ContentDirectory.Read(Path.Combine(RepoRoot.Find(), "content"))
            .Select(f => f.Name != WeaponsKind.File ? f : f with { Text = f.Text.Replace("\"verb.skewer\"", "\"verb.none\"", StringComparison.Ordinal) })
            .ToArray();
        Assert.Contains("verb.none", files.Single(f => f.Name == WeaponsKind.File).Text, StringComparison.Ordinal);

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((WeaponsKind.File, "$.validation.secondTargetRatePermille.verb.none"), (ex.File, ex.Field));
    }

    // M1-17a lead's call 3: Fight is an armour-verb limit only (ArmourVerbOncePer), so the weapon verbs' OncePer stays
    // None, Turn and Round. Pin: passes at HEAD; its positive control is
    // ArmourVerbRecordTests.The_three_M1_armour_verbs_load_with_their_fields (Ringed's "fight").
    [Fact]
    public void A_weapon_verb_refuses_oncePer_fight()
    {
        const string From = "{\"id\": \"verb.cleave\", \"kind\": \"reachOut\", \"wave\": \"M1\", \"oncePer\": \"turn\"";
        var files = ItemFixtures.EditedRepository((VerbsKind.File, text =>
        {
            Assert.Contains(From, text, StringComparison.Ordinal);
            return text.Replace(From, From.Replace("\"turn\"", "\"fight\"", StringComparison.Ordinal), StringComparison.Ordinal);
        }));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((VerbsKind.File, "$.verbs[1].oncePer"), (ex.File, ex.Field));
    }

    // VG 6.4 rule 6 (M1-21a): the one count of saves to knock Prone that a target has each round.
    [Fact]
    public void Topple_and_no_other_verb_shares_its_count() =>
        Assert.Equal(["verb.topple"], ItemFixtures.Repository().All<VerbDefinition>().Where(v => v.SharesToppleCount).Select(v => v.Id));

    [Fact]
    public void Topples_count_is_refused_on_a_verb_that_applies_no_condition() =>
        ClassRecordKit.RefusedSaying(
            VerbsKind.File, "$.verbs[1].sharesToppleCount", "only a verb with conditionsUsed, such as Topple, shares Topple's count (VG 6.4 rule 6).",
            ClassRecordKit.Swap(VerbsKind.File, "\"id\": \"verb.cleave\"", "\"id\": \"verb.cleave\", \"sharesToppleCount\": true"));

    // M1-17f-1 Task 3 (lead's call 9): chargedAc is a shield property's kind; VerbsKind.EffectKinds refuses it on every
    // weapon verb (and every armour verb, which shares it).
    [Fact]
    public void ChargedAc_is_refused_on_a_weapon_verb()
    {
        const string From = "\"previewHint\": \"landingSquare\", \"effectKinds\": [\"forcedMove\"], \"optional\": true, \"srd\": true";
        var files = ItemFixtures.EditedRepository((VerbsKind.File, text =>
        {
            Assert.Contains(From, text, StringComparison.Ordinal);
            return text.Replace(From, From.Replace("[\"forcedMove\"]", "[\"forcedMove\", \"chargedAc\"]", StringComparison.Ordinal), StringComparison.Ordinal);
        }));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal(VerbsKind.File, ex.File);
        Assert.EndsWith(".effectKinds[1]", ex.Field, StringComparison.Ordinal);
        Assert.Contains("never a verb's", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Condition_ids_are_not_resolved_at_load()
    {
        // Rule 2 (content.W211.VerbWave, Task 7a) owns the condition ids, so its failing fixture must load.
        string text = Fixture.Replace("\"optional\": true", "\"optional\": true, \"conditionsUsed\": [\"cond.none\"]", StringComparison.Ordinal);
        Assert.NotEqual(Fixture, text);

        var content = Load(text);
        Assert.Equal(["cond.none"], content.All<VerbDefinition>().Single().ConditionsUsed.ToArray());
        Assert.Equal(["cond.none"], RulesContext.Create(content).FindVerb("verb.test")!.ConditionsUsed.ToArray());
    }

    // --- The canonical bytes ---

    [Fact]
    public void Every_field_is_in_the_canonical_bytes()
    {
        var d = Verb("verb.parry");
        VerbDefinition[] changed =
        [
            d with { Id = "verb.parrz" },
            d with { Kind = VerbKind.Tempo },
            d with { Wave = Wave.M2 },
            d with { OncePer = OncePer.Turn },
            d with { Trigger = VerbTrigger.EnemyEntersZone },
            d with { Modes = [VerbDelivery.Melee, VerbDelivery.Thrown] }, // M1-16d-1: Parry's modes are melee only
            d with { OwnTurnOnly = true },
            d with { StrengthOnly = true },
            d with { VerbSourcedMove = true },
            d with { PreviewHint = VerbPreviewHint.ZoneRing },
            d with { ConditionsUsed = ["cond.prone"] },
            d with { EffectKinds = [EffectKind.Reaction, EffectKind.Advantage] },
            d with { IsReaction = false },
            d with { Policy = null },
            d with { Policy = new VerbPolicy(ReactionMode.Always, VerbTargetFilter.NonMinion) },
            d with { Policy = new VerbPolicy(ReactionMode.IfItChangesOutcome, VerbTargetFilter.None) },
            d with { Optional = true },
            d with { Srd = true },
            d with { SrdSource = "x" },
            d with { Adapted = true },
            d with { Hook = null },
            d with { SharesToppleCount = true },
            d with { Hook = "hook.verb.receive" },
        ];

        byte[] bytes = CanonicalWriter.Serialize(d);
        Assert.All(changed, c => Assert.NotEqual(bytes, CanonicalWriter.Serialize(c)));

        // The file is not a rules field.
        Assert.Equal(bytes, CanonicalWriter.Serialize(d with { File = "elsewhere.json" }));
    }

    // --- The rules context and the kind ---

    [Theory]
    [InlineData(VerbIds.Aim, false)]
    [InlineData(VerbIds.Lunge, false)]
    [InlineData(VerbIds.Nick, false)]
    [InlineData(VerbIds.Push, false)]
    [InlineData(VerbIds.Topple, false)]
    [InlineData(VerbIds.Parry, true)]
    [InlineData(VerbIds.Receive, true)]
    public void Each_verb_id_names_a_shipped_verb(string id, bool reaction)
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());

        Assert.NotNull(rules.FindVerb(id));
        Assert.Equal(reaction, rules.FindVerb(id)!.IsReaction);
    }

    [Fact]
    public void AttackRole_members_are_in_order()
    {
        Assert.Equal(
            [AttackRole.Primary, AttackRole.OffHand, AttackRole.Cleave, AttackRole.Opportunity, AttackRole.Receive],
            Enum.GetValues<AttackRole>());
        Assert.False(WeaponAttack.IsReaction(AttackRole.Primary));
        Assert.False(WeaponAttack.IsReaction(AttackRole.OffHand));
        Assert.False(WeaponAttack.IsReaction(AttackRole.Cleave));
        Assert.True(WeaponAttack.IsReaction(AttackRole.Opportunity));
        Assert.True(WeaponAttack.IsReaction(AttackRole.Receive));
    }

    [Fact]
    public void FindVerb_and_Verbs()
    {
        var rules = RulesContext.Create(ItemFixtures.Repository());

        Assert.Equal(VerbKind.Position, rules.FindVerb("verb.push")!.Kind);
        Assert.Null(rules.FindVerb("verb.none"));
        Assert.Equal(M1Verbs.Concat(StubVerbs).Order(StringComparer.Ordinal).ToArray(), rules.Verbs.Select(v => v.Id).ToArray());

        Assert.Empty(RulesContext.Empty.Verbs);
        Assert.Null(RulesContext.Empty.FindVerb("verb.push"));
    }

    [Fact]
    public void The_verbs_kind_is_a_content_id_kind_not_read_by_generation()
    {
        var kind = new VerbsKind();

        Assert.Equal("items/verbs.json", kind.FileName);
        Assert.Equal("verbs", kind.ArrayName);
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);
        Assert.Contains(ContentKinds.All, k => k is VerbsKind);

        var names = ContentKinds.All.Select(k => k.FileName).ToArray();
        Assert.Equal(names.Order(StringComparer.Ordinal).ToArray(), names);
    }

    private static VerbDefinition Verb(string id) => ItemFixtures.Repository().Find<VerbDefinition>(id)!;

    private static ContentSet Load(string verbs, string strings = FixtureStrings) =>
        ContentLoader.Load([new ContentFile(VerbsKind.File, verbs), new ContentFile(StringsFile, strings)], [new VerbsKind(), new StringsKind()]);

    private static string[] Split(string list) =>
        list.Length == 0 ? [] : list.Split(',');

    private static VerbDelivery[] Modes(string list) =>
        [.. Split(list).Select(m => Enum.Parse<VerbDelivery>(m, ignoreCase: true))];

    private static EffectKind Effect(string name) => Enum.Parse<EffectKind>(name, ignoreCase: true);

    private static string Capitalised(string id)
    {
        string name = id["verb.".Length..];
        return char.ToUpperInvariant(name[0]) + name[1..];
    }
}
