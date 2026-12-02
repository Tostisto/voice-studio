using VoiceStudio.Domain.Text.Czech;

namespace VoiceStudio.Domain.Tests;

public sealed class CzechTextNormalizerTests
{
    [Theory]
    [InlineData("0", "nula")]
    [InlineData("1", "jedna")]
    [InlineData("15", "patnáct")]
    [InlineData("215", "dvě stě patnáct")]
    [InlineData("1000", "tisíc")]
    [InlineData("2026", "dva tisíce dvacet šest")]
    [InlineData("12 000", "dvanáct tisíc")]
    [InlineData("22000", "dvacet dva tisíce")]
    [InlineData("999999", "devět set devadesát devět tisíc devět set devadesát devět")]
    public void Spells_cardinal_numbers(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("1 Kč", "jedna koruna")]
    [InlineData("2 Kč", "dvě koruny")]
    [InlineData("5 Kč", "pět korun")]
    [InlineData("12 Kč", "dvanáct korun")]
    [InlineData("21 Kč", "dvacet jedna korun")]
    [InlineData("102 Kč", "sto dvě koruny")]
    [InlineData("1%", "jedno procento")]
    [InlineData("2 %", "dvě procenta")]
    [InlineData("50%", "padesát procent")]
    public void Agrees_units_with_the_number(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("5. května", "pátého května")]
    [InlineData("24.12.2026", "dvacátého čtvrtého prosince dva tisíce dvacet šest")]
    [InlineData("Přijdu 1. 1.", "Přijdu prvního ledna.")]
    [InlineData("Od 30. 6. do léta", "Od třicátého června do léta")]
    public void Reads_dates(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("10:30", "deset třicet")]
    [InlineData("2:05", "dvě nula pět")]
    [InlineData("14:00", "čtrnáct hodin")]
    [InlineData("3:00", "tři hodiny")]
    [InlineData("22:00", "dvacet dvě hodiny")]
    [InlineData("23:00", "dvacet tři hodiny")]
    public void Reads_times(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("3,5", "tři celé pět")]
    [InlineData("1,25", "jedna celá dvacet pět")]
    [InlineData("12,05", "dvanáct celých nula pět")]
    [InlineData("2,5 %", "dvě celé pět procenta")]
    public void Reads_decimals(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Stojí to 5.", "Stojí to pět.")]
    [InlineData("Mám 3 psy, 4 kočky.", "Mám tři psy, čtyři kočky.")]
    [InlineData("5 - 3", "pět - tři")]
    public void Keeps_surrounding_punctuation(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("1000000", "1000000")]
    [InlineData("1 000 000", "milion")]
    [InlineData("1 234 567", "milion dvě stě třicet čtyři tisíce pět set šedesát sedm")]
    [InlineData("2 000 000", "dva miliony")]
    [InlineData("5 000 000 Kč", "pět milionů korun")]
    [InlineData("22 000 002 Kč", "dvacet dva miliony dvě koruny")]
    [InlineData("1000000 Kč", "milion korun")]
    [InlineData("150 000 000 km", "sto padesát milionů kilometrů")]
    public void Reads_millions(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("1 km", "jeden kilometr")]
    [InlineData("2 km", "dva kilometry")]
    [InlineData("5km", "pět kilometrů")]
    [InlineData("12 m", "dvanáct metrů")]
    [InlineData("22 m", "dvacet dva metry")]
    [InlineData("3 cm", "tři centimetry")]
    [InlineData("102 kg", "sto dva kilogramy")]
    [InlineData("1 °C", "jeden stupeň Celsia")]
    [InlineData("4 °C", "čtyři stupně Celsia")]
    [InlineData("20°C", "dvacet stupňů Celsia")]
    [InlineData("2 min", "dvě minuty")]
    [InlineData("45 min.", "čtyřicet pět minut.")]
    [InlineData("2 h", "dvě hodiny")]
    [InlineData("21 h", "dvacet jedna hodin")]
    [InlineData("90 km/h", "devadesát kilometrů za hodinu")]
    [InlineData("Vrátím se za 5 min.", "Vrátím se za pět minut.")]
    [InlineData("2,5 km", "dvě celé pět kilometru")]
    [InlineData("36,6 °C", "třicet šest celých šest stupně Celsia")]
    [InlineData("1,5 h", "jedna celá pět hodiny")]
    public void Reads_common_units(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("1 h")]
    [InlineData("1 min")]
    [InlineData("0-1 h")]
    [InlineData("v 2 h")]
    [InlineData("Před 18:00")]
    [InlineData("Po 20:00 je klid")]
    [InlineData("K 10:00")]
    [InlineData("před 18:00 hod.")]
    [InlineData("po dalších 5 km")]
    [InlineData("do 21 km")]
    [InlineData("v asi 2 km")]
    [InlineData("v letech 1914-1918")]
    public void Leaves_units_that_need_another_case(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("10-15", "deset až patnáct")]
    [InlineData("10–15 lidí", "deset až patnáct lidí")]
    [InlineData("2-3 km", "dva až tři kilometry")]
    [InlineData("1-2 h", "jedna až dvě hodiny")]
    [InlineData("5-10 %", "pět až deset procent")]
    [InlineData("100-200 Kč", "sto až dvě stě korun")]
    [InlineData("Trvá to 10-15.", "Trvá to deset až patnáct.")]
    public void Reads_number_ranges(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("15-10")]
    [InlineData("2026-12-24")]
    [InlineData("608-123-456")]
    [InlineData("1 100-200")]
    [InlineData("10-15 000")]
    [InlineData("1,5-2")]
    [InlineData("10-15. ledna")]
    [InlineData("str. 10-15")]
    [InlineData("A1-3")]
    public void Leaves_what_is_not_a_plain_range(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("např. Brno", "například Brno")]
    [InlineData("Např. tady.", "Například tady.")]
    [InlineData("tj. zítra", "to jest zítra")]
    [InlineData("psi, kočky atd.", "psi, kočky a tak dále.")]
    [InlineData("psi atd. Pak nic.", "psi a tak dále. Pak nic.")]
    [InlineData("atd., ale", "a tak dále, ale")]
    [InlineData("a apod. věci", "a a podobně věci")]
    [InlineData("mj. i popř. resp.", "mimo jiné i popřípadě respektive.")]
    [InlineData("dům č. 5", "dům číslo pět")]
    [InlineData("Viz str. 12.", "Viz strana dvanáct.")]
    [InlineData("Str. 3", "Strana tři")]
    public void Reads_common_abbreviations(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Je to na str. pět")]
    [InlineData("č. j.")]
    [InlineData("str.")]
    public void Leaves_abbreviations_it_cannot_read(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("5. kapitola")]
    [InlineData("31. 2. 2026")]
    [InlineData("1:00")]
    [InlineData("25:10")]
    [InlineData("2,50 Kč")]
    [InlineData("3,14159")]
    [InlineData("1,2,3")]
    [InlineData("-5")]
    [InlineData("A4")]
    [InlineData("007")]
    [InlineData("777 123 456")]
    [InlineData("777123456")]
    [InlineData("12345678")]
    [InlineData("+420 777 123 456")]
    [InlineData("1 000 000 000")]
    public void Leaves_what_it_cannot_read_correctly(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("٣:٠٠")]
    [InlineData("٣. ٥. doma")]
    [InlineData("٣. května")]
    [InlineData("1.-٣. května")]
    [InlineData("1-٣ km")]
    [InlineData("1,٣ km")]
    public void Leaves_numbers_in_other_scripts(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Měří 1 234,5 km.", "Měří tisíc dvě stě třicet čtyři celých pět kilometru.")]
    [InlineData("Má 1 234 567,8 %.", "Má milion dvě stě třicet čtyři tisíce pět set šedesát sedm celých osm procenta.")]
    [InlineData("1 500,5 m a 2 000,5 kg", "tisíc pět set celých pět metru a dva tisíce celých pět kilogramu")]
    [InlineData("V roce 2024 3,5 %", "V roce dva tisíce dvacet čtyři tři celé pět procenta")]
    public void Reads_decimals_with_grouped_thousands(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("1 000 000 000,5")]
    [InlineData("1 234,567")]
    public void Never_reads_only_part_of_a_grouped_number(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("22 žen")]
    [InlineData("101 aut")]
    [InlineData("2 000 001 lidí")]
    [InlineData("1-2 koruny")]
    [InlineData("1–2 koruny")]
    public void Leaves_numbers_whose_gender_depends_on_an_unknown_noun(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("V roce 2021 jsme", "V roce dva tisíce dvacet jedna jsme")]
    [InlineData("v prosinci 2022 bylo", "v prosinci dva tisíce dvacet dva bylo")]
    [InlineData("od června 2021 platí", "od června dva tisíce dvacet jedna platí")]
    [InlineData("v červenci 1992 byl", "v červenci tisíc devět set devadesát dva byl")]
    [InlineData("Bod č. 1 platí.", "Bod číslo jedna platí.")]
    [InlineData("Verze 2 je venku.", "Verze dva je venku.")]
    [InlineData("12 žen a 11 aut", "dvanáct žen a jedenáct aut")]
    public void Still_reads_numbers_whose_form_is_certain(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Sraz v 10:00 hodin.", "Sraz v deset hodin.")]
    [InlineData("Sraz v 10:00 h.", "Sraz v deset hodin.")]
    [InlineData("Sraz v 10:00 hod.", "Sraz v deset hodin.")]
    [InlineData("v 10:00 hod. ráno", "v deset hodin ráno")]
    [InlineData("v 10:00h", "v deset hodin")]
    [InlineData("3:00 hodiny", "tři hodiny")]
    [InlineData("10:00 hodinek", "deset hodin hodinek")]
    [InlineData("Sraz v 15:30 h.", "Sraz v patnáct třicet.")]
    [InlineData("15:30 hod. ráno", "patnáct třicet ráno")]
    [InlineData("v 15:30 hodin", "v patnáct třicet hodin")]
    public void Does_not_repeat_a_written_hour_unit(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Cena je 1 500,- Kč.", "Cena je tisíc pět set korun.")]
    [InlineData("250,- Kč", "dvě stě padesát korun")]
    [InlineData("250,–Kč", "dvě stě padesát korun")]
    public void Reads_the_whole_crown_price_form(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("250,-")]
    [InlineData("PSČ 110 00 Praha.")]
    [InlineData("612 00 Brno")]
    [InlineData("Teplota −5 °C.")]
    [InlineData("−2,5 %")]
    [InlineData("–5")]
    public void Leaves_forms_it_would_only_half_convert(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Str.5", "Strana pět")]
    [InlineData("Bod č.12.", "Bod číslo dvanáct.")]
    [InlineData("Bod č.5.", "Bod číslo pět.")]
    public void Separates_an_abbreviation_from_its_number(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Zbývají 2 hodiny.", "Zbývají dvě hodiny.")]
    [InlineData("Přišli 2 muži.", "Přišli dva muži.")]
    [InlineData("Stojí 22 koruny.", "Stojí dvacet dvě koruny.")]
    [InlineData("Mám 1 dceru.", "Mám jednu dceru.")]
    [InlineData("1 rok", "jeden rok")]
    [InlineData("1 auto", "jedno auto")]
    [InlineData("Máme 2 widgety.", "Máme 2 widgety.")]
    [InlineData("21 korun", "21 korun")]
    public void SpellsOneAndTwoByTheGenderOfACommonNoun(string written, string spoken) =>
        Assert.Equal(spoken, CzechTextNormalizer.Normalize(written));

    [Theory]
    [InlineData("do 5 km", "do pěti kilometrů")]
    [InlineData("Od 2 h", "Od dvou hodin")]
    [InlineData("do 1 h", "do jedné hodiny")]
    [InlineData("bez 1 %", "bez jednoho procenta")]
    [InlineData("z 3 m", "z tří metrů")]
    [InlineData("do 100 Kč", "do sta korun")]
    [InlineData("kolem 50 %", "kolem padesáti procent")]
    [InlineData("u 24 kg", "u dvaceti čtyř kilogramů")]
    [InlineData("do 250 Kč", "do dvou set padesáti korun")]
    [InlineData("do 1 000 Kč", "do tisíce korun")]
    [InlineData("od 5 000 Kč", "od pěti tisíc korun")]
    [InlineData("do asi 4 min", "do asi čtyř minut")]
    [InlineData("během dalších 9 min", "během dalších devíti minut")]
    [InlineData("do 90 km/h", "do devadesáti kilometrů za hodinu")]
    public void Reads_amounts_in_the_genitive(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("do 10:00", "do deseti hodin")]
    [InlineData("od 2:00 do 14:00 hod.", "od dvou hodin do čtrnácti hodin.")]
    [InlineData("do 10:30", "do deset třicet")]
    [InlineData("do 21:00", "do 21:00")]
    public void Reads_whole_hours_in_the_genitive(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("od 5 lidí", "od pěti lidí")]
    [InlineData("do 2 týdnů", "do dvou týdnů")]
    [InlineData("3 z 10", "tři z deseti")]
    [InlineData("od 2 do 12", "od dvou do dvanácti")]
    [InlineData("z 222 míst", "z dvou set dvaceti dvou míst")]
    public void Reads_bare_numbers_in_the_genitive(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("od 2015", "od dva tisíce patnáct")]
    [InlineData("z 1 důvodu", "z 1 důvodu")]
    [InlineData("do 31 dnů", "do 31 dnů")]
    [InlineData("do 3. patra", "do 3. patra")]
    public void Does_not_guess_a_genitive(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("Vyšla verze 1.5.")]
    [InlineData("Viz kapitola 3.2.")]
    [InlineData("Viz bod 2.1. Dále")]
    [InlineData("Podle odstavce 4.3. platí")]
    public void Leaves_section_and_version_numbers_that_look_like_dates(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("24.–26. prosince", "dvacátého čtvrtého až dvacátého šestého prosince")]
    [InlineData("24. - 26. prosince", "dvacátého čtvrtého až dvacátého šestého prosince")]
    [InlineData("Zavřeno 24.-26. 12.", "Zavřeno dvacátého čtvrtého až dvacátého šestého prosince.")]
    [InlineData("24. 12. – 26. 12. doma", "dvacátého čtvrtého prosince – dvacátého šestého prosince doma")]
    public void Reads_ranges_of_days(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("26.-24. prosinec")]
    [InlineData("1.-3. patro")]
    [InlineData("kapitoly 1.-2.3.")]
    public void Leaves_ordinal_ranges_that_are_not_days(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("ve 3 %")]
    [InlineData("s 21 lidmi")]
    [InlineData("před 1000 lety")]
    public void Leaves_numbers_that_need_another_case(string input) =>
        Assert.Equal(input, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("v 10 hodin", "v deset hodin")]
    [InlineData("za 3 dny", "za tři dny")]
    [InlineData("za 100 Kč", "za sto korun")]
    [InlineData("o 5 %", "o pět procent")]
    public void Still_reads_the_accusative(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));

    [Theory]
    [InlineData("do 2000 korun", "do dvou tisíc korun")]
    [InlineData("z 2000 lidí", "z dvou tisíc lidí")]
    [InlineData("bez 1950 dolarů", "bez tisíce devíti set padesáti dolarů")]
    [InlineData("od 2015 platí", "od dva tisíce patnáct platí")]
    public void Tells_an_amount_from_a_year(string input, string expected) =>
        Assert.Equal(expected, CzechTextNormalizer.Normalize(input));
}
