using System.Collections.Immutable;
using Dungeon.Core.Validation.Checks;

namespace Dungeon.Core.Validation;

/// <summary>The registered static checks; each has a phase-<c>s</c> row in <c>registry/checks.json</c>.</summary>
public static class StaticChecks
{
    /// <summary>Every registered static check.</summary>
    public static ImmutableArray<IStaticCheck> All { get; } =
        [
            new ContentLoadCheck(),
            new ClassDeclaredCheck(),
            new NameRegistryCheck(),
            new R1ExactEqualityCheck(),
            new R2RetiredReusedCheck(),
            new R6InternalByKeyCheck(),
            new GreyedReasonKeysCheck(),
            new StreamRowsCheck(),
            new DomainDisjointCheck(),
            new LabelCollisionCheck(),
            new PartyInstantDeathCheck(),
            new ReactionHasPolicyCheck(),
            new AreaCapByLevelCheck(),
            new StagedOnlyCalcifyingCheck(),
            new SaveEndsNotAutoFailedCheck(),
            new InFightEndCheck(),
            new ConditionBudgetCheck(),
            new M1WaveLimitsCheck(),
            new ConditionNamesCheck(),
            new OneVerbCheck(),
            new VerbWaveCheck(),
            new ReachCheck(),
            new LauncherRangeCheck(),
            new StrainedNamedCheck(),
            new ImprovisedCheck(),
            new FocusShapeCheck(),
            new PropertyCopyCheck(),
            new QuickdrawTypeCheck(),
            new AltTypeCapCheck(),
            new StrictDominanceCheck(),
            new GroupTagFamiliesCheck(),
            new SrdSourceCheck(),
            new ArmourOneVerbCheck(),
            new ArmourVerbWaveCheck(),
            new ArmourVerbPriceCheck(),
            new ArmourVerbNameCheck(),
            new ArmourPropertyNameCheck(),
            new ArmourSrdCheck(),
            new ArmourOneTableCheck(),
            new MissingRestDefensiveToolCheck(),
            new CapOfEightCheck(),
            new ClassPoolsCheck(),
            new ClassAtWillsCheck(),
            new ForbiddenClassGrantCheck(),
            new ClassGatedContentCheck(),
            new ClassNamesCheck(),
            new KitMundaneCheck(),
            new KitHealingCheck(),
            new KitNoTrinketCheck(),
            new KitCoinCheck(),
            new KitSetLegalCheck(),
            new KitTrainedCheck(),
            new KitTwoTypesCheck(),
            new KitVerbPerSetCheck(),
            new KitHasFallbackDamageCheck(),
            new KitAcFloorCheck(),
        ];
}
