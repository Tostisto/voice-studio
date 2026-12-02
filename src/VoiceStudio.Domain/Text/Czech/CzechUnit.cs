namespace VoiceStudio.Domain.Text.Czech;

internal sealed record CzechUnit(
    GrammaticalGender Gender,
    string One,
    string Few,
    string Many,
    string Fraction,
    bool IsCurrency = false,
    bool IsPercentage = false,
    CzechWords.CaseForms? Dative = null,
    CzechWords.CaseForms? Locative = null,
    CzechWords.CaseForms? Instrumental = null)
{
    public static CzechUnit Hour { get; } = CzechWords.Current.Units[CzechWords.Current.Times.HourUnit];

    public static CzechUnit? Find(string symbol) => CzechWords.Current.Units.GetValueOrDefault(symbol);

    public string? Count(int value)
    {
        if (value == 1)
        {
            return Gender == GrammaticalGender.Feminine && !IsCurrency
                ? null
                : $"{CzechNumbers.ToWords(value, Gender)} {One}";
        }

        return CzechNumbers.TakesPaucalForm(value)
            ? $"{CzechNumbers.ToWords(value, Gender)} {Few}"
            : $"{CzechNumbers.ToWords(value)} {Many}";
    }

    public string? Count(int value, GrammaticalCase grammaticalCase)
    {
        if (FormsIn(grammaticalCase) is not { } forms
            || CzechNumbers.ToCase(value, grammaticalCase, Gender) is not { } number)
        {
            return null;
        }

        var word = value == 1 ? forms.One : CzechNumbers.EndsInThousands(value) ? Many : forms.Many;
        return $"{number} {word}";
    }

    private CzechWords.CaseForms? FormsIn(GrammaticalCase grammaticalCase) => grammaticalCase switch
    {
        GrammaticalCase.Dative => Dative,
        GrammaticalCase.Locative => Locative,
        GrammaticalCase.Instrumental => Instrumental,
        _ => new(Fraction, Many),
    };
}
