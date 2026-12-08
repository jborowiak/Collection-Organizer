using System.Collections.Frozen;

namespace SugarBags.Countries;

/// <summary>A country as stored (the ISO 3166-1 alpha-2 code) and shown.</summary>
public sealed record Country(string Code, string Name);

/// <summary>
/// The countries an item can be assigned to. The database keeps only the code; names are looked up
/// when shown, so that other languages can be added without changing any data. This project has no
/// dependencies, so that the API (validation) and the UI (lists) can both use it.
/// </summary>
public static class CountryList
{
    public const string English = "en";

    /// <summary>Codes are ISO 3166-1 alpha-2, plus XK for Kosovo, which is widely used though not in the standard.</summary>
    public const int CodeLength = 2;

    // One "CODE Name" per line, in the order they are shown: by English name, accents ignored
    // (the order is fixed here because culture-aware sorting is unreliable in the browser).
    private const string EnglishNames = """
        AF Afghanistan
        AX Åland Islands
        AL Albania
        DZ Algeria
        AS American Samoa
        AD Andorra
        AO Angola
        AI Anguilla
        AQ Antarctica
        AG Antigua and Barbuda
        AR Argentina
        AM Armenia
        AW Aruba
        AU Australia
        AT Austria
        AZ Azerbaijan
        BS Bahamas
        BH Bahrain
        BD Bangladesh
        BB Barbados
        BY Belarus
        BE Belgium
        BZ Belize
        BJ Benin
        BM Bermuda
        BT Bhutan
        BO Bolivia
        BQ Bonaire, Sint Eustatius and Saba
        BA Bosnia and Herzegovina
        BW Botswana
        BV Bouvet Island
        BR Brazil
        IO British Indian Ocean Territory
        VG British Virgin Islands
        BN Brunei
        BG Bulgaria
        BF Burkina Faso
        BI Burundi
        CV Cabo Verde
        KH Cambodia
        CM Cameroon
        CA Canada
        KY Cayman Islands
        CF Central African Republic
        TD Chad
        CL Chile
        CN China
        CX Christmas Island
        CC Cocos (Keeling) Islands
        CO Colombia
        KM Comoros
        CG Congo
        CD Congo (Democratic Republic)
        CK Cook Islands
        CR Costa Rica
        CI Côte d'Ivoire
        HR Croatia
        CU Cuba
        CW Curaçao
        CY Cyprus
        CZ Czechia
        DK Denmark
        DJ Djibouti
        DM Dominica
        DO Dominican Republic
        EC Ecuador
        EG Egypt
        SV El Salvador
        GQ Equatorial Guinea
        ER Eritrea
        EE Estonia
        SZ Eswatini
        ET Ethiopia
        FK Falkland Islands
        FO Faroe Islands
        FJ Fiji
        FI Finland
        FR France
        GF French Guiana
        PF French Polynesia
        TF French Southern Territories
        GA Gabon
        GM Gambia
        GE Georgia
        DE Germany
        GH Ghana
        GI Gibraltar
        GR Greece
        GL Greenland
        GD Grenada
        GP Guadeloupe
        GU Guam
        GT Guatemala
        GG Guernsey
        GN Guinea
        GW Guinea-Bissau
        GY Guyana
        HT Haiti
        HM Heard Island and McDonald Islands
        VA Holy See (Vatican City)
        HN Honduras
        HK Hong Kong
        HU Hungary
        IS Iceland
        IN India
        ID Indonesia
        IR Iran
        IQ Iraq
        IE Ireland
        IM Isle of Man
        IL Israel
        IT Italy
        JM Jamaica
        JP Japan
        JE Jersey
        JO Jordan
        KZ Kazakhstan
        KE Kenya
        KI Kiribati
        XK Kosovo
        KW Kuwait
        KG Kyrgyzstan
        LA Laos
        LV Latvia
        LB Lebanon
        LS Lesotho
        LR Liberia
        LY Libya
        LI Liechtenstein
        LT Lithuania
        LU Luxembourg
        MO Macao
        MG Madagascar
        MW Malawi
        MY Malaysia
        MV Maldives
        ML Mali
        MT Malta
        MH Marshall Islands
        MQ Martinique
        MR Mauritania
        MU Mauritius
        YT Mayotte
        MX Mexico
        FM Micronesia
        MD Moldova
        MC Monaco
        MN Mongolia
        ME Montenegro
        MS Montserrat
        MA Morocco
        MZ Mozambique
        MM Myanmar
        NA Namibia
        NR Nauru
        NP Nepal
        NL Netherlands
        NC New Caledonia
        NZ New Zealand
        NI Nicaragua
        NE Niger
        NG Nigeria
        NU Niue
        NF Norfolk Island
        KP North Korea
        MK North Macedonia
        MP Northern Mariana Islands
        NO Norway
        OM Oman
        PK Pakistan
        PW Palau
        PS Palestine
        PA Panama
        PG Papua New Guinea
        PY Paraguay
        PE Peru
        PH Philippines
        PN Pitcairn Islands
        PL Poland
        PT Portugal
        PR Puerto Rico
        QA Qatar
        RE Réunion
        RO Romania
        RU Russia
        RW Rwanda
        BL Saint Barthélemy
        SH Saint Helena, Ascension and Tristan da Cunha
        KN Saint Kitts and Nevis
        LC Saint Lucia
        MF Saint Martin
        PM Saint Pierre and Miquelon
        VC Saint Vincent and the Grenadines
        WS Samoa
        SM San Marino
        ST Sao Tome and Principe
        SA Saudi Arabia
        SN Senegal
        RS Serbia
        SC Seychelles
        SL Sierra Leone
        SG Singapore
        SX Sint Maarten
        SK Slovakia
        SI Slovenia
        SB Solomon Islands
        SO Somalia
        ZA South Africa
        GS South Georgia and the South Sandwich Islands
        KR South Korea
        SS South Sudan
        ES Spain
        LK Sri Lanka
        SD Sudan
        SR Suriname
        SJ Svalbard and Jan Mayen
        SE Sweden
        CH Switzerland
        SY Syria
        TW Taiwan
        TJ Tajikistan
        TZ Tanzania
        TH Thailand
        TL Timor-Leste
        TG Togo
        TK Tokelau
        TO Tonga
        TT Trinidad and Tobago
        TN Tunisia
        TR Türkiye
        TM Turkmenistan
        TC Turks and Caicos Islands
        TV Tuvalu
        UG Uganda
        UA Ukraine
        AE United Arab Emirates
        GB United Kingdom
        US United States
        UM United States Minor Outlying Islands
        VI United States Virgin Islands
        UY Uruguay
        UZ Uzbekistan
        VU Vanuatu
        VE Venezuela
        VN Vietnam
        WF Wallis and Futuna
        EH Western Sahara
        YE Yemen
        ZM Zambia
        ZW Zimbabwe
        """;

    private static readonly Country[] Parsed = EnglishNames
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => new Country(line[..CodeLength], line[(CodeLength + 1)..]))
        .ToArray();

    private static readonly FrozenDictionary<string, Country> ByCode =
        Parsed.ToFrozenDictionary(c => c.Code, StringComparer.Ordinal);

    /// <summary>All countries, in the order to show them, with English names.</summary>
    /// <param name="language">A language code such as "en"; only English exists so far.</param>
    public static IReadOnlyList<Country> All(string language = English) => Parsed;

    /// <summary>True for a code in the list; upper case only, as it is stored.</summary>
    public static bool IsValid(string? code) => code is not null && ByCode.ContainsKey(code);

    /// <summary>The name to show; null for no code or one that is not in the list.</summary>
    /// <param name="language">A language code such as "en"; one without names falls back to English.</param>
    public static string? Name(string? code, string language = English) =>
        code is not null && ByCode.TryGetValue(code, out var country) ? country.Name : null;
}
