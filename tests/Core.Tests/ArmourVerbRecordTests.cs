using System.Collections.Immutable;
using Dungeon.Core.Canonical;
using Dungeon.Core.Content;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The armour verb records, <c>items/averbs.json</c> (M1-17a Task 1; AR 16.1, AR 8.1 rules 1 and 4; lead's calls 3, 12
/// and 14): Supple, Sure-Footed and Ringed, their name and text strings, the load refusals and the canonical bytes. The
/// armour verbs are inert in 17a: nothing outside the loader and the checks reads them; switched off by
/// <c>Armour.VerbStatus</c> since M1-17c. Every refusal names its file and JSON path (MAIN 6.5).
/// </summary>
public class ArmourVerbRecordTests
{
    private const string StringsFile = "strings/en.json";

    // --- The repository content ---

    [Fact]
    public void The_three_M1_armour_verbs_load_with_their_fields()
    {
        var content = ItemFixtures.Repository();
        string[] ids = ["averb.ringed", "averb.supple", "averb.sure_footed"];

        // The file is ordinal by id.
        Assert.Equal(ids, content.RecordsIn(ArmourVerbsKind.File).Select(r => r.Id).ToArray());
        Assert.Equal(ids, content.All<ArmourVerbDefinition>().Select(v => v.Id).ToArray());

        var ringed = content.Find<ArmourVerbDefinition>("averb.ringed")!;
        Assert.Equal(ArmourVerbsKind.File, ringed.File);
        Assert.Equal(Wave.M1, ringed.Wave);
        Assert.Equal(ArmourVerbOncePer.Fight, ringed.OncePer);
        Assert.Equal(["cond.bleeding"], ringed.ConditionsUsed.ToArray());
        Assert.Equal([EffectKind.PreventCondition], ringed.EffectKinds.ToArray());
        Assert.Empty(ringed.Negates);
        Assert.Equal(ArmourVerbPreviewHint.Prevention, ringed.PreviewHint);
        Assert.Equal("hook.averb.ringed", ringed.Hook);

        var supple = content.Find<ArmourVerbDefinition>("averb.supple")!;
        Assert.Equal(Wave.M1, supple.Wave);
        Assert.Equal(ArmourVerbOncePer.None, supple.OncePer);
        Assert.Empty(supple.ConditionsUsed);
        Assert.Equal([EffectKind.IncomingDisadvantage], supple.EffectKinds.ToArray());
        Assert.Equal(["opportunityAttackZones"], supple.Negates.ToArray());
        Assert.Equal(ArmourVerbPreviewHint.RollMode, supple.PreviewHint);
        Assert.Equal("hook.averb.supple", supple.Hook);

        var sureFooted = content.Find<ArmourVerbDefinition>("averb.sure_footed")!;
        Assert.Equal(Wave.M1, sureFooted.Wave);
        Assert.Equal(ArmourVerbOncePer.None, sureFooted.OncePer);
        Assert.Equal(["cond.prone"], sureFooted.ConditionsUsed.ToArray());
        Assert.Equal([EffectKind.IncomingDisadvantage, EffectKind.SaveAdvantage], sureFooted.EffectKinds.ToArray());
        Assert.Equal(["prone", "shove"], sureFooted.Negates.ToArray());
        Assert.Equal(ArmourVerbPreviewHint.RollMode, sureFooted.PreviewHint);
        Assert.Equal("hook.averb.sure_footed", sureFooted.Hook);

        // Each built averb's hook is in the closed table, and the table is exactly those hooks, ordinal.
        Assert.Equal(ids.Select(id => "hook." + id).ToArray(), ArmourVerbHooks.Known.ToArray());
    }

    [Theory]
    [InlineData("averb.ringed", "Ringed", "The first time each fight that Bleeding would land on you, it does not.")]
    [InlineData("averb.supple", "Supple", "Opportunity attacks against you have disadvantage.")]
    [InlineData("averb.sure_footed", "Sure-Footed", "Shove attempts against you have disadvantage, and you have advantage on saves against falling Prone.")]
    public void Each_armour_verb_has_its_name_and_AR_13_1_text(string id, string name, string text)
    {
        var content = ItemFixtures.Repository();

        var nameEntry = content.Find<StringEntry>(id + ".name")!;
        Assert.Equal((name, StringField.Name), (nameEntry.Text, nameEntry.Field));

        var textEntry = content.Find<StringEntry>(id + ".text")!;
        Assert.Equal((text, StringField.Line), (textEntry.Text, textEntry.Field));
    }

    // --- The load refusals ---

    [Theory]
    [InlineData("\"id\": \"averb.supple\"", "\"id\": \"supple\"", "$.averbs[1].id")]
    [InlineData("\"oncePer\": \"fight\"", "\"oncePer\": \"week\"", "$.averbs[0].oncePer")]
    [InlineData(", \"previewHint\": \"prevention\"", "", "$.averbs[0].previewHint")]
    [InlineData("\"previewHint\": \"prevention\"", "\"previewHint\": \"landingSquare\"", "$.averbs[0].previewHint")]
    [InlineData(", \"hook\": \"hook.averb.ringed\"", "", "$.averbs[0].hook")]
    [InlineData("\"hook\": \"hook.averb.ringed\"", "\"hook\": \"hook.verb.push\"", "$.averbs[0].hook")]
    [InlineData("\"id\": \"averb.ringed\", \"wave\": \"M1\"", "\"id\": \"averb.ringed\", \"wave\": \"M2\"", "$.averbs[0].hook")]
    [InlineData("\"hook\": \"hook.averb.ringed\"", "\"hook\": \"hook.averb.ringed\", \"isReaction\": false", "$.averbs[0].isReaction")]
    [InlineData("\"hook\": \"hook.averb.ringed\"", "\"hook\": \"hook.averb.ringed\", \"srd\": true", "$.averbs[0].srd")]
    [InlineData("\"hook\": \"hook.averb.ringed\"", "\"hook\": \"hook.averb.ringed\", \"text\": \"x\"", "$.averbs[0].text")]
    [InlineData("\"conditionsUsed\": [\"cond.bleeding\"]", "\"conditionsUsed\": [\"cond.bleeding\", \"cond.bleeding\"]", "$.averbs[0].conditionsUsed[1]")]
    [InlineData("\"negates\": [\"prone\", \"shove\"]", "\"negates\": [\"prone\", \"prone\"]", "$.averbs[2].negates[1]")]
    [InlineData("\"effectKinds\": [\"preventCondition\"]", "\"effectKinds\": [\"reach\"]", "$.averbs[0].effectKinds[0]")]
    public void Armour_verb_refusals(string from, string to, string field)
    {
        var files = ItemFixtures.EditedRepository((ArmourVerbsKind.File, text =>
        {
            Assert.Contains(from, text, StringComparison.Ordinal);
            return ReplaceOnce(text, from, to);
        }));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((ArmourVerbsKind.File, field), (ex.File, ex.Field));
    }

    // M1-17f-1 Task 3 (critique grants-raise/F8): chargedAc is refused on an armour verb, through the shared
    // VerbsKind.EffectKinds.
    [Fact]
    public void ChargedAc_is_refused_on_an_armour_verb()
    {
        const string From = "\"effectKinds\": [\"incomingDisadvantage\"], \"negates\": [\"opportunityAttackZones\"]";
        var files = ItemFixtures.EditedRepository((ArmourVerbsKind.File, text =>
        {
            Assert.Contains(From, text, StringComparison.Ordinal);
            return ReplaceOnce(text, From, From.Replace("[\"incomingDisadvantage\"]", "[\"chargedAc\"]", StringComparison.Ordinal));
        }));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((ArmourVerbsKind.File, "$.averbs[1].effectKinds[0]"), (ex.File, ex.Field));
        Assert.Contains("never a verb's", ex.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("averb.ringed.name")]
    [InlineData("averb.ringed.text")]
    public void A_missing_name_or_text_string_is_refused(string missing)
    {
        var files = ItemFixtures.EditedRepository((StringsFile, text =>
        {
            string line = text.Split('\n').Single(l => l.Contains("\"key\": \"" + missing + "\"", StringComparison.Ordinal));
            return text.Replace(line + "\n", string.Empty, StringComparison.Ordinal);
        }));

        var ex = Assert.Throws<ContentLoadException>(() => ContentLoader.Load(files));

        Assert.Equal((ArmourVerbsKind.File, "$.averbs[0].id"), (ex.File, ex.Field));
        Assert.Contains(missing, ex.Message, StringComparison.Ordinal);
    }

    // --- The canonical bytes ---

    [Theory]
    [InlineData("wave")]
    [InlineData("oncePer")]
    [InlineData("conditionsUsed")]
    [InlineData("effectKinds")]
    [InlineData("negates")]
    [InlineData("previewHint")]
    [InlineData("hook")]
    public void Each_field_is_in_the_canonical_bytes(string field)
    {
        var d = ItemFixtures.Repository().Find<ArmourVerbDefinition>("averb.sure_footed")!;
        var changed = field switch
        {
            "wave" => d with { Wave = Wave.M2 },
            "oncePer" => d with { OncePer = ArmourVerbOncePer.Fight },
            "conditionsUsed" => d with { ConditionsUsed = ["cond.prone", "cond.bleeding"] },
            "effectKinds" => d with { EffectKinds = [EffectKind.IncomingDisadvantage] },
            "negates" => d with { Negates = ["prone"] },
            "previewHint" => d with { PreviewHint = ArmourVerbPreviewHint.Prevention },
            "hook" => d with { Hook = null },
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };

        byte[] bytes = CanonicalWriter.Serialize(d);
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(changed));

        // The id is in the bytes; the file is not a rules field.
        Assert.NotEqual(bytes, CanonicalWriter.Serialize(d with { Id = "averb.sure_footez" }));
        Assert.Equal(bytes, CanonicalWriter.Serialize(d with { File = "elsewhere.json" }));
    }

    // --- The kind ---

    [Fact]
    public void The_kind_is_registered_in_ordinal_order()
    {
        var kind = new ArmourVerbsKind();

        Assert.Equal("items/averbs.json", kind.FileName);
        Assert.Equal("averbs", kind.ArrayName);
        Assert.True(kind.IdsAreContentIds);
        Assert.False(kind.ReadByGeneration);

        // After the armour tuning kind, before the families kind. Re-pinned by M1-17a Task 2: ArmourKind
        // (items/armour.json) now sits between the effects kind and this one.
        var all = ContentKinds.All;
        int at = all.IndexOf(all.Single(k => k is ArmourVerbsKind));
        Assert.IsType<ArmourKind>(all[at - 1]);
        Assert.IsType<FamiliesKind>(all[at + 1]);

        var names = all.Select(k => k.FileName).ToArray();
        Assert.Equal(names.Order(StringComparer.Ordinal).ToArray(), names);
    }

    private static string ReplaceOnce(string text, string from, string to)
    {
        int at = text.IndexOf(from, StringComparison.Ordinal);
        return text[..at] + to + text[(at + from.Length)..];
    }
}
