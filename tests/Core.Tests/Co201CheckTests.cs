using System.Text.RegularExpressions;
using Dungeon.Core.Content;
using Dungeon.Core.Validation;
using Dungeon.Core.Validation.Checks;
using Xunit;
using static Dungeon.Core.Tests.ConditionFixtures;

namespace Dungeon.Core.Tests;

/// <summary>
/// M1-13a Task 9 (plan call 14; CO 20.1 on the M1 data): the production-only <c>content.CO201.*</c> checks, each with one
/// failing fixture and a pass on the repository's <c>content/</c>, and the README table that maps every CO 20.1 bullet
/// to a load refusal, a check or a named deferral.
/// </summary>
public class Co201CheckTests
{
    private const string ConditionsFile = "conditions/conditions.json";

    private static ContentSet Conds(params string[] records) => Load(EffectRecords, records);

    // The fixture record with the given id.
    private static string Rec(string id) => Records.Single(r => r.StartsWith($$"""{"id": "{{id}}",""", StringComparison.Ordinal));

    private static CheckFailure Fails(IStaticCheck check, ContentSet content)
    {
        var failure = Assert.Single(check.Run(content));
        Assert.Equal(check.Id, failure.Check);
        return failure;
    }

    public static TheoryData<string> NewChecks => new()
    {
        "content.CO201.StagedOnlyCalcifying",
        "content.CO201.SaveEndsNotAutoFailed",
        "content.CO201.InFightEnd",
        "content.CO201.ConditionBudget",
        "content.CO201.M1WaveLimits",
        "content.CO201.ConditionNames",
    };

    [Theory]
    [MemberData(nameof(NewChecks))]
    public void Each_check_is_registered_and_passes_on_the_repository_content(string id)
    {
        var check = Assert.Single(StaticChecks.All, c => c.Id.Value == id);
        Assert.NotNull(Catalogue.Content.Find<CheckRow>(id));
        Assert.Contains(ConditionsFile, check.Reads);
        Assert.Empty(check.Run(Catalogue.Content));
    }

    [Fact]
    public void Staged_on_any_record_but_Calcifying_fails()
    {
        // Calcify, then its `then` target Stun.
        var failure = Fails(new StagedOnlyCalcifyingCheck(), Conds(Rec(Calcify), Records[0]));
        Assert.Equal(ConditionsFile, failure.File);
        Assert.Equal("$.conditions[0].duration[0].staged", failure.Field);

        string renamed = Rec(Calcify).Replace(Calcify, "cond.calcifying");
        Assert.Empty(new StagedOnlyCalcifyingCheck().Run(Conds(renamed, Records[0])));
    }

    [Fact]
    public void A_save_ends_save_the_record_auto_fails_fails()
    {
        string record = """{"id": "test.x", "polarity": "harmful", "tier": "major", "flags": {"combatOnly": true}, "duration": [{"saveEnds": {"save": "fortitude", "cap": 3}}], "modifiers": [{"target": "unit", "flag": "autoFail.fortitude"}]}""";
        var failure = Fails(new SaveEndsNotAutoFailedCheck(), Conds(record));
        Assert.Equal("$.conditions[0].duration[0].saveEnds.save", failure.Field);

        Assert.Empty(new SaveEndsNotAutoFailedCheck().Run(Conds(record.Replace("autoFail.fortitude", "autoFail.will"))));
    }

    [Fact]
    public void A_save_ends_save_an_implied_record_auto_fails_fails()
    {
        // The flag sits on the implied record, not the saving one.
        string fumble = """{"id": "test.fumble", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}], "modifiers": [{"target": "unit", "flag": "autoFail.reflex"}]}""";
        string held = """{"id": "test.held", "polarity": "harmful", "tier": "hard", "flags": {"combatOnly": true}, "duration": [{"saveEnds": {"save": "reflex", "cap": 2}}], "implies": ["test.fumble"], "boss": {"downgrade": "none"}}""";
        var failure = Fails(new SaveEndsNotAutoFailedCheck(), Conds(fumble, held));
        Assert.Equal("$.conditions[1].duration[0].saveEnds.save", failure.Field);

        Assert.Empty(new SaveEndsNotAutoFailedCheck().Run(Conds(fumble.Replace("autoFail.reflex", "autoFail.will"), held)));
    }

    [Fact]
    public void A_harmful_record_longer_than_one_turn_with_no_in_fight_end_fails()
    {
        // Slow: minor, turns:3, no cure, trigger, sourceTied or repeat save.
        var failure = Fails(new InFightEndCheck(), Conds(Rec(Slow)));
        Assert.Equal("$.conditions[0].duration", failure.Field);

        // A cure, a trigger term, sourceTied or a 1-turn bound each pass, as does a lingering one.
        string Slowish(string extra, string duration = """[{"turns": 3}]""") =>
            $$"""{"id": "test.x", "polarity": "harmful", "tier": "minor", "duration": {{duration}}{{extra}}}""";
        var check = new InFightEndCheck();
        Assert.Empty(check.Run(Conds(Slowish(""", "cures": ["heal"]"""))));
        Assert.Empty(check.Run(Conds(Slowish(""", "flags": {"sourceTied": true}"""))));
        Assert.Empty(check.Run(Conds(Slowish("", """[{"turns": 3}, {"trigger": {"event": "unitMoved"}}]"""))));
        Assert.Empty(check.Run(Conds(Slowish("", """[{"turns": 1}]"""))));
        Assert.Empty(check.Run(Conds(Slowish(""", "tags": ["lingering"]"""))));
    }

    [Fact]
    public void More_than_32_families_fails()
    {
        // 31 families and core Steeled make 32: a pass. One more fails. Engine states and shared families do not count.
        string Minor(int i, string family) =>
            $$"""{"id": "test.b{{i}}", "family": "{{family}}", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""";
        var at32 = Enumerable.Range(0, 31).Select(i => Minor(i, $"f{i}")).ToList();
        at32.Add(Minor(31, "f0"));
        at32.Add("""{"id": "cond.incapacitated", "polarity": "harmful", "tier": "hard", "tags": ["engineState"], "duration": [{"turns": 1}]}""");
        Assert.Empty(new ConditionBudgetCheck().Run(Conds([.. at32])));

        var failure = Fails(new ConditionBudgetCheck(), Conds([.. at32, Minor(40, "f40")]));
        Assert.Equal(ConditionsFile, failure.File);
        Assert.Contains("33", failure.Problem);
    }

    [Fact]
    public void A_wave_limited_duration_or_relation_fails()
    {
        // Venom has a decay term; Soak a cancel, an override and a transform (and Scorch, Chill and Haste cancels).
        var decay = Fails(new M1WaveLimitsCheck(), Conds(Rec(Venom)));
        Assert.Equal("$.conditions[0].duration[0].decay", decay.Field);

        var relations = new M1WaveLimitsCheck().Run(ConditionFixtures.Content);
        Assert.Contains(relations, f => f.Field.EndsWith(".kind", StringComparison.Ordinal) && f.Problem.Contains("cancel"));
        Assert.Contains(relations, f => f.Problem.Contains("suppress"));
        Assert.Contains(relations, f => f.Problem.Contains("charges"));
        Assert.Contains(relations, f => f.Problem.Contains("saveEnds"));

        // Each remaining kind on its own, at its path: Calcify's staged term, Soak's override and transform.
        var staged = Fails(new M1WaveLimitsCheck(), Conds(Rec(Calcify), Rec(Stun).Replace(Daze, Slow), Rec(Slow)));
        Assert.Equal("$.conditions[0].duration[0].staged", staged.Field);
        Assert.Contains("staged", staged.Problem);

        var soak = new M1WaveLimitsCheck().Run(ConditionFixtures.Content).Where(f => f.Problem.Contains($"\"{Soak}\"")).ToArray();
        int soakAt = Records.IndexOf(Rec(Soak));
        Assert.Equal(
            [
                ($"$.conditions[{soakAt}].relations[0].kind", "cancel"),
                ($"$.conditions[{soakAt}].relations[1].kind", "override"),
                ($"$.conditions[{soakAt}].relations[2].kind", "transform"),
            ],
            soak.Select(f => (f.Field, new[] { "cancel", "override", "transform" }.Single(k => f.Problem.Contains($"a {k} relation")))).ToArray());
    }

    // --- Ability duration overrides (final-review finding C1) ---

    private const string AbilitiesFile = "abilities/abilities.json";

    // A combat-only major record, `extra` spliced in, and a limited ability applying it with the duration `duration`.
    private static ContentSet WithAbility(string duration, string extra = "")
    {
        string record = $$"""{"id": "test.fear", "polarity": "harmful", "tier": "major", "flags": {"combatOnly": true}, "duration": [{"turns": 2}], "cures": ["rally"]{{extra}}}""";
        string ability = $$"""{"id": "test.a", "kind": "limited", "cost": "action", "pool": {"id": "pool.camp", "count": 1}, "target": {"shape": "single", "range": 1}, "effects": ["test.plain", {"condition": "test.fear", "duration": {{duration}}}]}""";
        return ContentLoader.Load(
            [new ContentFile(AbilitiesFile, "{\"abilities\": [" + ability + "]}"), EffectsFile([.. EffectRecords]), ConditionsFile(record)],
            [new Dungeon.Core.AbilityModel.AbilitiesKind(), new Dungeon.Core.Effects.EffectsKind(), new Dungeon.Core.Conditions.ConditionsKind()]);
    }

    [Fact]
    public void A_wave_limited_duration_in_an_ability_override_fails()
    {
        Assert.Contains(AbilitiesFile, new M1WaveLimitsCheck().Reads);
        var failure = Fails(new M1WaveLimitsCheck(), WithAbility("""[{"saveEnds": {"save": "will", "cap": 3}}]"""));
        Assert.Equal(AbilitiesFile, failure.File);
        Assert.Equal("$.abilities[0].effects[1].duration[0].saveEnds", failure.Field);
        Assert.Contains("saveEnds", failure.Problem);

        Assert.Empty(new M1WaveLimitsCheck().Run(WithAbility("""[{"turns": 1}]""")));
    }

    [Fact]
    public void A_save_ends_save_an_ability_override_repeats_and_the_condition_auto_fails_fails()
    {
        Assert.Contains(AbilitiesFile, new SaveEndsNotAutoFailedCheck().Reads);
        string autoFailsWill = """, "modifiers": [{"target": "unit", "flag": "autoFail.will"}]""";
        var failure = Fails(new SaveEndsNotAutoFailedCheck(), WithAbility("""[{"saveEnds": {"save": "will", "cap": 3}}]""", autoFailsWill));
        Assert.Equal(AbilitiesFile, failure.File);
        Assert.Equal("$.abilities[0].effects[1].duration[0].saveEnds.save", failure.Field);
        Assert.Contains("test.fear", failure.Problem);

        Assert.Empty(new SaveEndsNotAutoFailedCheck().Run(WithAbility("""[{"saveEnds": {"save": "fortitude", "cap": 3}}]""", autoFailsWill)));
    }

    [Fact]
    public void An_onApply_duration_override_with_no_in_fight_end_fails_against_the_applied_record()
    {
        // A beneficial parent gives a harmful child a 3-turn override; the child has no in-fight end.
        string parent = """{"id": "test.parent", "polarity": "beneficial", "duration": [{"turns": 1}], "relations": [{"kind": "onApply", "apply": "test.child", "to": "holder", "duration": [{"turns": 3}]}]}""";
        string child = """{"id": "test.child", "polarity": "harmful", "tier": "minor", "duration": [{"turns": 1}]}""";
        var failure = Fails(new InFightEndCheck(), Conds(parent, child));
        Assert.Equal("$.conditions[0].relations[0].duration", failure.Field);
        Assert.Contains("test.child", failure.Problem);

        // With a cure on the child, the override passes.
        Assert.Empty(new InFightEndCheck().Run(Conds(parent, child.Replace("\"duration\"", "\"cures\": [\"heal\"], \"duration\""))));
    }

    // Slow and the core states, with the given name strings and a name list approving `approved`.
    private static ContentSet Named((string Key, string Text, string Field)[] strings, params string[] approved)
    {
        string Entry(string name, int i) =>
            $$"""{"id": "test:{{i}}", "doc": "test", "name": "{{name}}", "category": "condition", "status": "approved-final", "outcome": "final as written", "outcomeKind": "final"}""";
        string unapproved = """{"id": "test:99", "doc": "test", "name": "Sluggish", "category": "condition", "status": "placeholder", "outcome": "final as written", "outcomeKind": "final"}""";
        return ContentLoader.Load(
            [
                EffectsFile([.. EffectRecords]),
                ConditionsFile(Rec(Slow)),
                new ContentFile("naming/name_list.json", "{\"entries\": [" + string.Join(", ", [.. approved.Select(Entry), unapproved]) + "]}"),
                new ContentFile("strings/en.json", "{\"strings\": [" + string.Join(", ", strings.Select(t => $$"""{"key": "{{t.Key}}", "text": "{{t.Text}}", "field": "{{t.Field}}"}""")) + "]}"),
            ],
            [new Dungeon.Core.Effects.EffectsKind(), new Dungeon.Core.Conditions.ConditionsKind(), new NameListKind(), new StringsKind()]);
    }

    private static readonly string[] ApprovedNames = ["Party composure", "Slow", "Steeled", "Unyielding"];

    private static (string, string, string)[] AllNamed(string slowText = "Slow", string slowField = "name") =>
    [
        ($"{Slow}.name", slowText, slowField),
        ("cond.composed.name", "Party composure", "name"),
        ("cond.steeled.name", "Steeled", "name"),
        ("cond.unyielding.name", "Unyielding", "name"),
    ];

    [Fact]
    public void Approved_names_for_every_condition_pass()
    {
        Assert.Empty(new ConditionNamesCheck().Run(Named(AllNamed(), ApprovedNames)));
    }

    [Fact]
    public void A_core_state_with_no_name_string_fails()
    {
        var failure = Fails(new ConditionNamesCheck(), Named(AllNamed().Where(t => t.Item1 != "cond.unyielding.name").ToArray(), ApprovedNames));
        Assert.Equal("strings/en.json", failure.File);
        Assert.Contains("cond.unyielding.name", failure.Problem);
    }

    [Fact]
    public void A_content_record_with_no_name_string_fails_at_its_id()
    {
        var failure = Fails(new ConditionNamesCheck(), Named(AllNamed().Where(t => t.Item1 != $"{Slow}.name").ToArray(), ApprovedNames));
        Assert.Equal(ConditionsFile, failure.File);
        Assert.Equal("$.conditions[0].id", failure.Field);
    }

    [Fact]
    public void A_name_string_with_another_field_fails()
    {
        var failure = Fails(new ConditionNamesCheck(), Named(AllNamed(slowField: "label"), ApprovedNames));
        Assert.Equal("$.conditions[0].id", failure.Field);
        Assert.Contains("not a name", failure.Problem);
    }

    [Theory]
    [InlineData("Slowed")] // in no entry
    [InlineData("Sluggish")] // in an entry that is not approved-final
    public void A_name_that_is_not_an_approved_final_name_fails(string text)
    {
        var failure = Fails(new ConditionNamesCheck(), Named(AllNamed(slowText: text), ApprovedNames));
        Assert.Equal("$.conditions[0].id", failure.Field);
        Assert.Contains("approved-final", failure.Problem);
    }

    // --- The README table ---

    [Fact]
    public void Every_CO_20_1_bullet_is_a_refusal_a_check_or_a_named_deferral()
    {
        var lines = File.ReadAllLines(Path.Combine(RepoRoot.Find(), "docs", "roadmap", "README.md"));
        int start = Array.FindIndex(lines, l => l.StartsWith("### CO 20.1 on the M1 data", StringComparison.Ordinal));
        Assert.True(start >= 0, "The README has no CO 20.1 table.");

        var rows = lines
            .Skip(start + 1)
            .TakeWhile(l => !l.StartsWith('#'))
            .Where(l => l.StartsWith("| ", StringComparison.Ordinal))
            .Skip(1)
            .Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToArray())
            .ToArray();

        Assert.Equal(19, rows.Length);
        var checkIds = StaticChecks.All.Select(c => c.Id.Value).ToHashSet(StringComparer.Ordinal);
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            Assert.Equal(4, row.Length);
            Assert.All(row, cell => Assert.False(string.IsNullOrWhiteSpace(cell)));
            Assert.Contains(row[2], new[] { "refusal", "check", "deferral" });
            switch (row[2])
            {
                case "check":
                    var ids = Regex.Matches(row[3], @"`(content\.CO201\.[A-Za-z0-9]+)`").Select(m => m.Groups[1].Value).ToArray();
                    Assert.NotEmpty(ids);
                    Assert.All(ids, id => Assert.Contains(id, checkIds));
                    named.UnionWith(ids);
                    break;
                case "deferral":
                    Assert.Matches(@"M1-2[2-5]|M2", row[3]);
                    break;
            }
        }

        // Every new CO 20.1 check is named by a check row, but the wave limits and names, which back other rows.
        Assert.Contains("content.CO201.StagedOnlyCalcifying", named);
        Assert.Contains("content.CO201.SaveEndsNotAutoFailed", named);
        Assert.Contains("content.CO201.InFightEnd", named);
        Assert.Contains("content.CO201.ConditionBudget", named);
    }
}
