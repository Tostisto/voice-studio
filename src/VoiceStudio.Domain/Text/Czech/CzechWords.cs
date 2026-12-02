namespace VoiceStudio.Domain.Text.Czech;

internal sealed record CzechWords(
    CzechWords.NumberWords Numbers,
    IReadOnlyDictionary<string, CzechUnit> Units,
    CzechWords.DateWords Dates,
    CzechWords.TimeWords Times,
    CzechWords.AbbreviationWords Abbreviations,
    CzechWords.ContextWords Context,
    CzechWords.NounWords Nouns)
{
    public static CzechWords Current { get; } = LanguageData.Read("Czech.czech", LanguageData.Default.CzechWords);

    internal sealed record NumberWords(
        NumberForms Nominative,
        ObliqueNumbers Oblique,
        string OneMasculine,
        string OneNeuter,
        string TwoFeminine,
        CountForms Thousand,
        CountForms Million,
        CountForms Whole,
        string RangeJoiner,
        string PairJoiner,
        IReadOnlyList<string> OtherJoiners);

    internal sealed record ObliqueNumbers(
        IReadOnlyList<string> FiveToNineteen,
        IReadOnlyList<string> Tens,
        IReadOnlyDictionary<GrammaticalCase, CaseNumbers> Cases);

    internal sealed record CaseNumbers(
        string Zero,
        string OneFeminine,
        IReadOnlyList<string> OneToFour,
        CaseForms Hundred,
        CaseForms Thousand,
        CaseForms Million,
        CaseForms Whole);

    internal sealed record CaseForms(string One, string Many);

    internal sealed record NumberForms(
        IReadOnlyList<string> BelowTwenty, IReadOnlyList<string> Tens, IReadOnlyList<string> Hundreds);

    internal sealed record CountForms(string One, string Few, string Many)
    {
        public string For(int value) => value == 1 ? One : CzechNumbers.TakesPaucalForm(value) ? Few : Many;
    }

    internal sealed record DateWords(
        IReadOnlyList<string> Days, string Twentieth, string Thirtieth, IReadOnlyList<string> Months);

    internal sealed record TimeWords(string HourUnit, IReadOnlyList<string> WrittenOut, IReadOnlyList<string> Shortened);

    internal sealed record AbbreviationWords(
        IReadOnlyDictionary<string, string> Words,
        IReadOnlyDictionary<string, string> BeforeNumber,
        IReadOnlyList<string> MayEndSentence,
        IReadOnlyList<string> NeverEndSentence,
        IReadOnlyList<string> OnlyAtPhraseStart,
        IReadOnlyList<string> PhraseStarters)
    {
        public IEnumerable<string> InsideSentence =>
            Words.Keys.Concat(BeforeNumber.Keys).Except(MayEndSentence, StringComparer.Ordinal).Concat(NeverEndSentence);
    }

    internal sealed record ContextWords(
        IReadOnlyList<Preposition> Prepositions,
        IReadOnlyList<string> UnclearBeforeUnits,
        IReadOnlyDictionary<string, IReadOnlyList<string>> VocalizedBefore,
        IReadOnlyList<string> HourWords,
        IReadOnlyList<string> Fillers,
        IReadOnlyList<string> FillerEndings,
        IReadOnlyList<string> AdjectiveEndings,
        IReadOnlyList<string> DeterminerEndings,
        AfterAmountWords AfterAmount,
        IReadOnlyList<string> Labels,
        IReadOnlyList<string> CalendarWords,
        IReadOnlyList<string> ObliqueEndings);

    internal sealed record Preposition(
        GrammaticalCase Case,
        IReadOnlyList<string> Words,
        bool ReadsUnits = false,
        bool ReadsUnitPairs = false,
        bool ReadsAnyNumber = false,
        bool OnlyAtPhraseStart = false,
        bool UnclearAfterComma = false,
        IReadOnlyList<string>? Nouns = null,
        IReadOnlyList<string>? NounEndings = null,
        IReadOnlyList<string>? UnclearNouns = null);

    internal sealed record AfterAmountWords(
        IReadOnlyList<string> Endings,
        IReadOnlyList<string> Stems,
        IReadOnlyDictionary<GrammaticalCase, IReadOnlyList<string>> PercentageEndings,
        IReadOnlyList<string> OtherWords);

    internal sealed record NounWords(
        IReadOnlyDictionary<string, IReadOnlyList<string>> WithOne,
        IReadOnlyDictionary<string, IReadOnlyList<string>> WithTwo,
        IReadOnlyList<string> GenitivePlurals,
        string GenitivePluralEnding,
        IReadOnlyDictionary<GrammaticalCase, PluralNouns> ObliquePlurals,
        IReadOnlyList<string> NotObliquePlurals);

    internal sealed record PluralNouns(IReadOnlyList<string> Endings, IReadOnlyList<string> Words);
}
