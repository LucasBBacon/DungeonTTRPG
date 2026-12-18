using System.Collections.Immutable;
using Dungeon.Core.Content;
using Dungeon.Core.Damage;
using Dungeon.Core.Effects;
using Dungeon.Core.Items;
using Xunit;

namespace Dungeon.Core.Tests;

/// <summary>
/// The repository's weapon and focus families and their items (M1-16a Task 6): the 15 M1 families of W 17.1–17.7 with one
/// mundane item each, and the wave-gated M2 and Later stubs (owner rulings 3 and 9; plan call 3), on the real content
/// through the real loader. The rows below are the W 17 and W 13 tables, written out by hand; the content must match them.
/// </summary>
public class WeaponContentTests
{
    private static readonly ContentSet Content = Catalogue.Content;

    private static readonly RulesContext Rules = Catalogue.Rules;

    // --- The M1 families (W 17.1–17.7) ---

    [Theory]
    //          f                 Name              Training   Tags                     dice    versatile  Type           hands        light  finesse reach minReach range thrown loading strengthClass  verb            improvised haftStrike
    [InlineData("dagger",         "Dagger",         "simple",  "blade,thrown",          "1d4",  null,      "piercing",    "oneHanded", true,  false,  1,    1,       0,    5,     false,  "none",        "verb.nick",    "1d4",     false)]
    [InlineData("rapier",         "Rapier",         "martial", "blade",                 "1d8",  null,      "piercing",    "oneHanded", false, true,   1,    1,       0,    0,     false,  "none",        "verb.lunge",   "1d6",     false)]
    [InlineData("longsword",      "Longsword",      "martial", "blade",                 "1d8",  "1d10",    "slashing",    "versatile", false, false,  1,    1,       0,    0,     false,  "none",        "verb.parry",   "1d6",     false)]
    [InlineData("greatsword",     "Greatsword",     "martial", "blade",                 "2d6",  null,      "slashing",    "twoHanded", false, false,  1,    1,       0,    0,     false,  "heavy",       "verb.graze",   "2d4",     false)]
    [InlineData("handaxe",        "Handaxe",        "simple",  "axe,thrown",            "1d6",  null,      "slashing",    "oneHanded", true,  false,  1,    1,       0,    5,     false,  "none",        "verb.cleave",  "1d4",     false)]
    [InlineData("greataxe",       "Greataxe",       "martial", "axe",                   "1d12", null,      "slashing",    "twoHanded", false, false,  1,    1,       0,    0,     false,  "heavy",       "verb.cleave",  "1d10",    false)]
    [InlineData("mace",           "Mace",           "simple",  "impact",                "1d6",  null,      "bludgeoning", "oneHanded", false, false,  1,    1,       0,    0,     false,  "none",        "verb.topple",  "1d4",     false)]
    [InlineData("greatclub",      "Greatclub",      "simple",  "impact",                "1d8",  null,      "bludgeoning", "twoHanded", false, false,  1,    1,       0,    0,     false,  "none",        "verb.topple",  "1d6",     false)]
    [InlineData("warhammer",      "Warhammer",      "martial", "impact",                "1d8",  "1d10",    "bludgeoning", "versatile", false, false,  1,    1,       0,    0,     false,  "none",        "verb.push",    "1d6",     false)]
    [InlineData("flail",          "Flail",          "martial", "flexible",              "1d8",  null,      "bludgeoning", "oneHanded", false, false,  1,    1,       0,    0,     false,  "none",        "verb.pry",     "1d6",     false)]
    [InlineData("pike",           "Pike",           "martial", "polearm,spear",         "1d10", null,      "piercing",    "twoHanded", false, false,  2,    2,       0,    0,     false,  "heavy",       "verb.receive", "1d6",     true)]
    [InlineData("spear",          "Spear",          "simple",  "spear,thrown",          "1d6",  "1d8",     "piercing",    "versatile", false, false,  1,    1,       0,    5,     false,  "none",        "verb.skewer",  "1d4",     false)]
    [InlineData("longbow",        "Longbow",        "martial", "launcher,bow",          "1d8",  null,      "piercing",    "twoHanded", false, false,  0,    0,       14,   0,     false,  "longbow",     "verb.aim",     "1d4",     false)]
    [InlineData("light_crossbow", "Light Crossbow", "simple",  "launcher,crossbow",     "1d8",  null,      "piercing",    "twoHanded", false, false,  0,    0,       12,   0,     true,   "none",        "verb.skewer",  "1d4",     false)]
    [InlineData("sling",          "Sling",          "simple",  "launcher",              "1d4",  null,      "bludgeoning", "oneHanded", false, false,  0,    0,       8,    0,     false,  "none",        "verb.push",    "1d4",     false)]
    public void Every_M1_family_matches_W_17(
        string f, string name, string training, string tags, string dice, string? versatile, string type, string hands,
        bool light, bool finesse, int reach, int minReach, int range, int thrown, bool loading, string strengthClass,
        string verb, string improvised, bool haftStrike)
    {
        var family = Content.Find<FamilyDefinition>("family." + f)!;
        Assert.NotNull(family);

        Assert.Equal(FamiliesKind.File, family.File);
        Assert.Equal(ItemCategory.Weapon, family.Category);
        Assert.Equal(tags.Split(','), family.Tags.ToArray());
        Assert.Null(family.BasePrice);
        Assert.Equal(Wave.M1, family.Wave);
        Assert.Equal(training, Lower(family.Training!.Value));
        Assert.Equal(strengthClass, Lower(family.StrengthClass!.Value));
        Assert.Equal(verb, family.Verb);
        Assert.Equal([Die(improvised)], family.Improvised!.Dice.ToArray());
        Assert.Equal(haftStrike, family.Improvised.HaftStrike);
        Assert.Null(family.Focus);
        Assert.True(family.Srd);
        Assert.Equal(
            f == "longbow"
                ? "SRD 5.2.1, Weapons table (p. 91): Longbow; adapted: Heavy as Strength class longbow (10.1)"
                : "SRD 5.2.1, Weapons table (p. 91): " + name,
            family.SrdSource);
        Assert.Equal(f == "longbow", family.Adapted);

        var w = Content.Find<ItemDefinition>("item.weapon." + f)!.Weapon!;
        Assert.Equal([Die(dice)], w.Dice.ToArray());
        Assert.Equal(versatile is null ? null : Die(versatile), w.VersatileDice);
        Assert.Equal(type, Lower(w.DamageType));
        Assert.Null(w.AltDamageType);
        Assert.False(w.RiderFlag);
        Assert.Equal(hands, Lower(w.Hands));
        Assert.Equal(light, w.Light);
        Assert.Equal(finesse, w.Finesse);
        Assert.Equal(reach == 0 ? null : reach, w.Reach);
        Assert.Equal(minReach == 0 ? null : minReach, w.MinReach);
        Assert.Equal(range == 0 ? null : range, w.Range);
        Assert.Equal(thrown == 0 ? null : thrown, w.ThrownRange);
        Assert.Equal(loading, w.Loading);
        Assert.False(w.PointBlank);
        Assert.Equal(family.Verb, w.Verb);
    }

    [Theory]
    [InlineData("dagger", "Dagger", false)]
    [InlineData("rapier", "Rapier", false)]
    [InlineData("longsword", "Longsword", false)]
    [InlineData("greatsword", "Greatsword", true)]
    [InlineData("handaxe", "Handaxe", false)]
    [InlineData("greataxe", "Greataxe", true)]
    [InlineData("mace", "Mace", false)]
    [InlineData("greatclub", "Greatclub", true)]
    [InlineData("warhammer", "Warhammer", false)]
    [InlineData("flail", "Flail", false)]
    [InlineData("pike", "Pike", true)]
    [InlineData("spear", "Spear", false)]
    [InlineData("longbow", "Longbow", true)]
    [InlineData("light_crossbow", "Light Crossbow", true)]
    [InlineData("sling", "Sling", false)]
    public void Every_M1_family_has_one_mundane_item(string f, string name, bool twoHanded)
    {
        // M1-16e-1 Task 6: the notables. A notable shares its base's family; the mundane item is the one with no base.
        var items = Content.All<ItemDefinition>().Where(i => i.Family == "family." + f && i.Base is null).ToArray();

        var item = Assert.Single(items);
        Assert.Equal("item.weapon." + f, item.Id);
        Assert.Equal(ItemsKind.File, item.File);
        Assert.Equal(ItemCategory.Weapon, item.Category);
        Assert.Null(item.Kind);
        Assert.Equal(Rarity.Mundane, item.Rarity);
        Assert.Equal(twoHanded ? EquipSlot.TwoHand : EquipSlot.MainHand, item.Slot);
        Assert.Equal(twoHanded ? 2 : 1, item.Size);
        Assert.False(item.Beltable);
        Assert.Empty(item.Tags);
        Assert.Equal(twoHanded, item.Weapon!.Hands == WeaponHands.TwoHanded);
        Assert.Same(item, Rules.FindItem(item.Id));
        Assert.Equal(name, Content.Find<StringEntry>(item.Id + ".name")!.Text);
    }

    // --- The stubs (rulings 3 and 9; plan call 3) ---

    [Theory]
    //          f                 category  wave     training   tags                  improvised verb             srd    tradition   focusHands
    [InlineData("shortsword",     "weapon", "M2",    "martial", "blade",              "1d4",     "verb.vex",      false, null,       null)]
    [InlineData("sabre",          "weapon", "M2",    "martial", "blade",              "1d4",     "verb.flourish", false, null,       null)]
    [InlineData("sickle",         "weapon", "M2",    "simple",  "blade",              "1d4",     "verb.hook",     false, null,       null)]
    [InlineData("battleaxe",      "weapon", "M2",    "martial", "axe",                "1d6",     "verb.cleave",   false, null,       null)]
    [InlineData("maul",           "weapon", "M2",    "martial", "impact",             "2d4",     "verb.topple",   false, null,       null)]
    [InlineData("war_pick",       "weapon", "M2",    "martial", "impact",             "1d6",     "verb.puncture", false, null,       null)]
    [InlineData("whip",           "weapon", "M2",    "martial", "flexible",           "1d4",     "verb.hook",     false, null,       null)]
    [InlineData("bolas",          "weapon", "Later", "exotic",  "flexible,thrown",    "1d4",     "verb.topple",   false, null,       null)]
    [InlineData("glaive",         "weapon", "M2",    "martial", "polearm",            "1d8",     "verb.graze",    false, null,       null)]
    [InlineData("halberd",        "weapon", "M2",    "martial", "polearm,axe",        "1d8",     "verb.cleave",   false, null,       null)]
    [InlineData("trident",        "weapon", "M2",    "martial", "spear,thrown",       "1d4",     "verb.hook",     true,  null,       null)]
    [InlineData("javelin",        "weapon", "M2",    "simple",  "spear,thrown",       "1d4",     "verb.pry",      false, null,       null)]
    [InlineData("shortbow",       "weapon", "M2",    "simple",  "launcher,bow",       "1d4",     "verb.vex",      false, null,       null)]
    [InlineData("hand_crossbow",  "weapon", "M2",    "martial", "launcher,crossbow",  "1d4",     "verb.lunge",    false, null,       null)]
    [InlineData("heavy_crossbow", "weapon", "M2",    "martial", "launcher,crossbow",  "1d4",     "verb.puncture", true,  null,       null)]
    [InlineData("staff",          "focus",  "M2",    "simple",  "focus",              "1d4",     "verb.parry",    false, "any",      "two")]
    [InlineData("orb",            "focus",  "M2",    null,      "focus",              "1d4",     null,            false, "arcane",   "off")]
    [InlineData("rod",            "focus",  "M2",    null,      "focus",              "1d4",     null,            false, "arcane",   "main")]
    [InlineData("tome",           "focus",  "M2",    null,      "focus",              "1d4",     null,            false, "arcane",   "off")]
    [InlineData("holy_symbol",    "focus",  "M2",    null,      "focus",              "1d4",     null,            false, "divine",   "off")]
    [InlineData("tipstaff",       "focus",  "M2",    null,      "focus",              "1d4",     null,            false, "presence", "off")]
    [InlineData("instrument",     "focus",  "Later", null,      "focus",              "1d4",     null,            false, "presence", "two")]
    public void The_stubs_carry_the_listed_fields(
        string f, string category, string wave, string? training, string tags, string improvised, string? verb, bool srd,
        string? tradition, string? focusHands)
    {
        string id = "family." + f;
        var family = Content.Find<FamilyDefinition>(id)!;
        Assert.NotNull(family);

        Assert.Equal(category, Lower(family.Category));
        Assert.Equal(wave, family.Wave.ToString());
        Assert.True(family.Wave > Waves.Build);
        Assert.Equal(training, family.Training is { } t ? Lower(t) : null);
        Assert.Equal(tags.Split(','), family.Tags.ToArray());
        Assert.Null(family.BasePrice);
        Assert.Null(family.StrengthClass);
        Assert.Equal([Die(improvised)], family.Improvised!.Dice.ToArray());
        Assert.False(family.Improvised.HaftStrike);
        Assert.Equal(verb, family.Verb);
        Assert.Equal(tradition, family.Focus is { } ft ? Lower(ft.Tradition) : null);
        Assert.Equal(focusHands, family.Focus is { } fh ? Lower(fh.Hands) : null);
        Assert.Equal(srd, family.Srd);
        Assert.Equal(srd, family.Adapted);
        Assert.Equal(
            f switch
            {
                "trident" => "SRD 5.2.1, Weapons table (p. 91): Trident; adapted: one die step lower (9.3, Appendix A)",
                "heavy_crossbow" => "SRD 5.2.1, Weapons table (p. 91): Heavy Crossbow; adapted: Heavy checks Strength, not Dexterity (10.1)",
                _ => null,
            },
            family.SrdSource);
        Assert.DoesNotContain(Content.All<ItemDefinition>(), i => i.Family == id);
    }

    [Fact]
    public void The_weapon_and_focus_families_are_exactly_the_W_17_catalogue()
    {
        string[] expected =
        [
            "battleaxe", "bolas", "dagger", "flail", "glaive", "greataxe", "greatclub", "greatsword", "halberd", "hand_crossbow",
            "handaxe", "heavy_crossbow", "holy_symbol", "instrument", "javelin", "light_crossbow", "longbow", "longsword", "mace",
            "maul", "orb", "pike", "rapier", "rod", "sabre", "shortbow", "shortsword", "sickle", "sling", "spear", "staff",
            "tipstaff", "tome", "trident", "war_pick", "warhammer", "whip",
        ];

        var actual = Content.All<FamilyDefinition>()
            .Where(f => f.Category is ItemCategory.Weapon or ItemCategory.Focus)
            .Select(f => f.Id)
            .ToArray();

        Assert.Equal(37, expected.Length);
        Assert.Equal(expected.Select(f => "family." + f).OrderBy(x => x, StringComparer.Ordinal), actual.OrderBy(x => x, StringComparer.Ordinal));
        // M1-17a Task 5 re-pin: the five M1 armour and shield families (AR 13.1) are M1 too, so the W 17 count is over the
        // weapon and focus families only.
        Assert.Equal(15, Content.All<FamilyDefinition>().Count(f => f.Wave == Wave.M1 && f.Category is ItemCategory.Weapon or ItemCategory.Focus));
        // M1-16e-1 Task 6: the notables. The 15 mundane items have no base; the 12 notables have one.
        Assert.Equal(15, Content.All<ItemDefinition>().Count(i => i.Category == ItemCategory.Weapon && i.Base is null));
        // M1-17d-1: the 11 armour and shield notables have a base too; this count is the weapon notables'.
        Assert.Equal(12, Content.All<ItemDefinition>().Count(i => i.Category == ItemCategory.Weapon && i.Base is not null));
    }

    [Theory]
    [InlineData("blade", 7)]
    [InlineData("axe", 4)]
    [InlineData("impact", 5)]
    [InlineData("flexible", 3)]
    [InlineData("polearm", 3)]
    [InlineData("spear", 4)]
    [InlineData("launcher", 6)]
    [InlineData("thrown", 6)]
    [InlineData("focus", 7)]
    public void Top_level_group_tags_count_across_waves(string tag, int count)
    {
        // Review Focus 4: every wave counts, a family with two top-level tags counts under each, and bow and crossbow are
        // subtags, never counted.
        Assert.Contains(tag, FamiliesKind.TopLevelGroupTags);
        Assert.DoesNotContain("bow", FamiliesKind.TopLevelGroupTags);
        Assert.DoesNotContain("crossbow", FamiliesKind.TopLevelGroupTags);

        Assert.Equal(count, Content.All<FamilyDefinition>().Count(f => f.Tags.Contains(tag, StringComparer.Ordinal)));
    }

    [Fact]
    public void The_srd_flags_follow_the_W_19_check()
    {
        var families = Content.All<FamilyDefinition>().Where(f => f.Category is ItemCategory.Weapon or ItemCategory.Focus).ToArray();

        foreach (var f in families.Where(f => f.Wave == Wave.M1))
        {
            Assert.True(f.Srd, f.Id);
            Assert.StartsWith("SRD 5.2.1, Weapons table (p. 91): ", f.SrdSource, StringComparison.Ordinal);
        }

        Assert.Equal(
            ["family.heavy_crossbow", "family.longbow", "family.trident"],
            families.Where(f => f.Adapted).Select(f => f.Id).OrderBy(x => x, StringComparer.Ordinal));
        Assert.Equal(
            ["family.heavy_crossbow", "family.trident"],
            families.Where(f => f.Wave > Waves.Build && f.Srd).Select(f => f.Id).OrderBy(x => x, StringComparer.Ordinal));
        Assert.All(families.Where(f => !f.Srd), f => Assert.Null(f.SrdSource));
    }

    // --- The improvised dice (W 13; plan call 6's review-checklist values) ---

    [Theory]
    // f, its W 17 one-handed dice, launcher
    [InlineData("dagger", "1d4", false)]
    [InlineData("shortsword", "1d6", false)]
    [InlineData("sabre", "1d6", false)]
    [InlineData("rapier", "1d8", false)]
    [InlineData("longsword", "1d8", false)]
    [InlineData("greatsword", "2d6", false)]
    [InlineData("sickle", "1d4", false)]
    [InlineData("handaxe", "1d6", false)]
    [InlineData("battleaxe", "1d8", false)]
    [InlineData("greataxe", "1d12", false)]
    [InlineData("mace", "1d6", false)]
    [InlineData("greatclub", "1d8", false)]
    [InlineData("warhammer", "1d8", false)]
    [InlineData("maul", "2d6", false)]
    [InlineData("war_pick", "1d8", false)]
    [InlineData("flail", "1d8", false)]
    [InlineData("whip", "1d4", false)]
    [InlineData("bolas", "1d4", false)]
    [InlineData("pike", "1d10", false)]
    [InlineData("glaive", "1d10", false)]
    [InlineData("halberd", "1d10", false)]
    [InlineData("spear", "1d6", false)]
    [InlineData("trident", "1d6", false)]
    [InlineData("javelin", "1d6", false)]
    [InlineData("longbow", "1d8", true)]
    [InlineData("light_crossbow", "1d8", true)]
    [InlineData("shortbow", "1d6", true)]
    [InlineData("sling", "1d4", true)]
    [InlineData("hand_crossbow", "1d6", true)]
    [InlineData("heavy_crossbow", "1d10", true)]
    public void Improvised_dice_follow_W_13(string f, string dice, bool launcher)
    {
        var family = Content.Find<FamilyDefinition>("family." + f)!;
        Assert.Equal(ItemCategory.Weapon, family.Category);
        Assert.Equal(launcher, family.Tags.Contains("launcher", StringComparer.Ordinal));

        // The M1 items carry the W 17 dice this row derives from.
        if (family.Wave == Wave.M1)
        {
            Assert.Equal([Die(dice)], Content.Find<ItemDefinition>("item.weapon." + f)!.Weapon!.Dice.ToArray());
        }

        var d = Die(dice);
        var expected = f == "pike" ? new WeaponDice(1, 6)
            : launcher ? new WeaponDice(1, 4)
            : new WeaponDice(d.Count, d.Sides == 4 ? 4 : d.Sides - 2);
        Assert.Equal([expected], family.Improvised!.Dice.ToArray());
        Assert.Equal(f == "pike", family.Improvised.HaftStrike);
    }

    [Fact]
    public void Every_weapon_family_is_in_the_improvised_theory()
    {
        Assert.Equal(30, Content.All<FamilyDefinition>().Count(f => f.Category == ItemCategory.Weapon));
    }

    [Fact]
    public void No_two_M1_launchers_share_a_verb()
    {
        // W 17.7: Aim, Skewer, Push.
        var verbs = Content.All<FamilyDefinition>()
            .Where(f => f.Wave == Wave.M1 && f.Tags.Contains("launcher", StringComparer.Ordinal))
            .Select(f => f.Verb!)
            .OrderBy(v => v, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(["verb.aim", "verb.push", "verb.skewer"], verbs);
    }

    [Fact]
    public void No_reach_weapon_carries_Topple()
    {
        // W 8: a reach attack at distance 2 or more against a Prone target has disadvantage, so reach weapons carry no
        // Topple. A review-checklist value under the README W 21.1 table; no check pins it.
        var reachItems = Content.All<ItemDefinition>()
            .Where(i => i.Weapon is { Reach: >= 2 })
            .ToArray();

        Assert.NotEmpty(reachItems);
        foreach (var item in reachItems)
        {
            Assert.NotEqual("verb.topple", item.Weapon!.Verb);
            Assert.NotEqual("verb.topple", Content.Find<FamilyDefinition>(item.Family)!.Verb);
        }
    }

    // --- W 11.1 on the real records (Review Focus 1) ---

    [Fact]
    public void The_repository_content_keeps_every_W_11_1_verdict()
    {
        foreach (string f in new[] { "sling", "rapier", "longsword" })
        {
            Assert.Equal(CommandError.WrongHand, Inventory.CheckSet(Rules, null, Item(f)));
        }

        Assert.Equal(CommandError.None, Inventory.CheckSet(Rules, Item("dagger"), Item("handaxe")));
        Assert.Equal(CommandError.None, Inventory.CheckSet(Rules, Item("handaxe"), Item("dagger")));
        Assert.Equal(CommandError.HandBlocked, Inventory.CheckSet(Rules, Item("pike"), Item("dagger")));
    }

    private static ItemDefinition Item(string f) => Rules.FindItem("item.weapon." + f)!;

    private static WeaponDice Die(string text)
    {
        int d = text.IndexOf('d', StringComparison.Ordinal);
        return new WeaponDice(
            int.Parse(text[..d], System.Globalization.CultureInfo.InvariantCulture),
            int.Parse(text[(d + 1)..], System.Globalization.CultureInfo.InvariantCulture));
    }

    private static string Lower<T>(T value)
        where T : struct, Enum
    {
        string s = value.ToString();
        return char.ToLowerInvariant(s[0]) + s[1..];
    }
}
