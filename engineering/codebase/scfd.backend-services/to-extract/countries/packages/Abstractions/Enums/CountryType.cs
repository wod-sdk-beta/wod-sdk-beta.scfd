using WoD.Sdk.Beta.Be.Countries.Attributes;

namespace WoD.Sdk.Beta.Be.Countries.Enums;

/// <summary>Refers to a country or territory as ISO 3166-1 lists it.</summary>
/// <remarks>Stored by name, so a published member is never renamed.</remarks>
public enum CountryType
{
    /// <summary>Refers to Afghanistan.</summary>
    [CountryCodes("AF", "AFG", "004")]
    Afghanistan,

    /// <summary>Refers to Åland Islands.</summary>
    [CountryCodes("AX", "ALA", "248")]
    AlandIslands,

    /// <summary>Refers to Albania.</summary>
    [CountryCodes("AL", "ALB", "008")]
    Albania,

    /// <summary>Refers to Algeria.</summary>
    [CountryCodes("DZ", "DZA", "012")]
    Algeria,

    /// <summary>Refers to American Samoa.</summary>
    [CountryCodes("AS", "ASM", "016")]
    AmericanSamoa,

    /// <summary>Refers to Andorra.</summary>
    [CountryCodes("AD", "AND", "020")]
    Andorra,

    /// <summary>Refers to Angola.</summary>
    [CountryCodes("AO", "AGO", "024")]
    Angola,

    /// <summary>Refers to Anguilla.</summary>
    [CountryCodes("AI", "AIA", "660")]
    Anguilla,

    /// <summary>Refers to Antarctica.</summary>
    [CountryCodes("AQ", "ATA", "010")]
    Antarctica,

    /// <summary>Refers to Antigua and Barbuda.</summary>
    [CountryCodes("AG", "ATG", "028")]
    AntiguaAndBarbuda,

    /// <summary>Refers to Argentina.</summary>
    [CountryCodes("AR", "ARG", "032")]
    Argentina,

    /// <summary>Refers to Armenia.</summary>
    [CountryCodes("AM", "ARM", "051")]
    Armenia,

    /// <summary>Refers to Aruba.</summary>
    [CountryCodes("AW", "ABW", "533")]
    Aruba,

    /// <summary>Refers to Australia.</summary>
    [CountryCodes("AU", "AUS", "036")]
    Australia,

    /// <summary>Refers to Austria.</summary>
    [CountryCodes("AT", "AUT", "040")]
    Austria,

    /// <summary>Refers to Azerbaijan.</summary>
    [CountryCodes("AZ", "AZE", "031")]
    Azerbaijan,

    /// <summary>Refers to Bahamas.</summary>
    [CountryCodes("BS", "BHS", "044")]
    Bahamas,

    /// <summary>Refers to Bahrain.</summary>
    [CountryCodes("BH", "BHR", "048")]
    Bahrain,

    /// <summary>Refers to Bangladesh.</summary>
    [CountryCodes("BD", "BGD", "050")]
    Bangladesh,

    /// <summary>Refers to Barbados.</summary>
    [CountryCodes("BB", "BRB", "052")]
    Barbados,

    /// <summary>Refers to Belarus.</summary>
    [CountryCodes("BY", "BLR", "112")]
    Belarus,

    /// <summary>Refers to Belgium.</summary>
    [CountryCodes("BE", "BEL", "056")]
    Belgium,

    /// <summary>Refers to Belize.</summary>
    [CountryCodes("BZ", "BLZ", "084")]
    Belize,

    /// <summary>Refers to Benin.</summary>
    [CountryCodes("BJ", "BEN", "204")]
    Benin,

    /// <summary>Refers to Bermuda.</summary>
    [CountryCodes("BM", "BMU", "060")]
    Bermuda,

    /// <summary>Refers to Bhutan.</summary>
    [CountryCodes("BT", "BTN", "064")]
    Bhutan,

    /// <summary>Refers to Bolivia, Plurinational State of.</summary>
    [CountryCodes("BO", "BOL", "068")]
    Bolivia,

    /// <summary>Refers to Bonaire, Sint Eustatius and Saba.</summary>
    [CountryCodes("BQ", "BES", "535")]
    BonaireSintEustatiusAndSaba,

    /// <summary>Refers to Bosnia and Herzegovina.</summary>
    [CountryCodes("BA", "BIH", "070")]
    BosniaAndHerzegovina,

    /// <summary>Refers to Botswana.</summary>
    [CountryCodes("BW", "BWA", "072")]
    Botswana,

    /// <summary>Refers to Bouvet Island.</summary>
    [CountryCodes("BV", "BVT", "074")]
    BouvetIsland,

    /// <summary>Refers to Brazil.</summary>
    [CountryCodes("BR", "BRA", "076")]
    Brazil,

    /// <summary>Refers to British Indian Ocean Territory.</summary>
    [CountryCodes("IO", "IOT", "086")]
    BritishIndianOceanTerritory,

    /// <summary>Refers to Brunei Darussalam.</summary>
    [CountryCodes("BN", "BRN", "096")]
    Brunei,

    /// <summary>Refers to Bulgaria.</summary>
    [CountryCodes("BG", "BGR", "100")]
    Bulgaria,

    /// <summary>Refers to Burkina Faso.</summary>
    [CountryCodes("BF", "BFA", "854")]
    BurkinaFaso,

    /// <summary>Refers to Burundi.</summary>
    [CountryCodes("BI", "BDI", "108")]
    Burundi,

    /// <summary>Refers to Cabo Verde.</summary>
    [CountryCodes("CV", "CPV", "132")]
    CaboVerde,

    /// <summary>Refers to Cambodia.</summary>
    [CountryCodes("KH", "KHM", "116")]
    Cambodia,

    /// <summary>Refers to Cameroon.</summary>
    [CountryCodes("CM", "CMR", "120")]
    Cameroon,

    /// <summary>Refers to Canada.</summary>
    [CountryCodes("CA", "CAN", "124")]
    Canada,

    /// <summary>Refers to Cayman Islands.</summary>
    [CountryCodes("KY", "CYM", "136")]
    CaymanIslands,

    /// <summary>Refers to Central African Republic.</summary>
    [CountryCodes("CF", "CAF", "140")]
    CentralAfricanRepublic,

    /// <summary>Refers to Chad.</summary>
    [CountryCodes("TD", "TCD", "148")]
    Chad,

    /// <summary>Refers to Chile.</summary>
    [CountryCodes("CL", "CHL", "152")]
    Chile,

    /// <summary>Refers to China.</summary>
    [CountryCodes("CN", "CHN", "156")]
    China,

    /// <summary>Refers to Christmas Island.</summary>
    [CountryCodes("CX", "CXR", "162")]
    ChristmasIsland,

    /// <summary>Refers to Cocos (Keeling) Islands.</summary>
    [CountryCodes("CC", "CCK", "166")]
    CocosIslands,

    /// <summary>Refers to Colombia.</summary>
    [CountryCodes("CO", "COL", "170")]
    Colombia,

    /// <summary>Refers to Comoros.</summary>
    [CountryCodes("KM", "COM", "174")]
    Comoros,

    /// <summary>Refers to Congo.</summary>
    [CountryCodes("CG", "COG", "178")]
    Congo,

    /// <summary>Refers to Congo, Democratic Republic of the.</summary>
    [CountryCodes("CD", "COD", "180")]
    CongoDemocraticRepublic,

    /// <summary>Refers to Cook Islands.</summary>
    [CountryCodes("CK", "COK", "184")]
    CookIslands,

    /// <summary>Refers to Costa Rica.</summary>
    [CountryCodes("CR", "CRI", "188")]
    CostaRica,

    /// <summary>Refers to Côte d'Ivoire.</summary>
    [CountryCodes("CI", "CIV", "384")]
    CoteDivoire,

    /// <summary>Refers to Croatia.</summary>
    [CountryCodes("HR", "HRV", "191")]
    Croatia,

    /// <summary>Refers to Cuba.</summary>
    [CountryCodes("CU", "CUB", "192")]
    Cuba,

    /// <summary>Refers to Curaçao.</summary>
    [CountryCodes("CW", "CUW", "531")]
    Curacao,

    /// <summary>Refers to Cyprus.</summary>
    [CountryCodes("CY", "CYP", "196")]
    Cyprus,

    /// <summary>Refers to Czechia.</summary>
    [CountryCodes("CZ", "CZE", "203")]
    Czechia,

    /// <summary>Refers to Denmark.</summary>
    [CountryCodes("DK", "DNK", "208")]
    Denmark,

    /// <summary>Refers to Djibouti.</summary>
    [CountryCodes("DJ", "DJI", "262")]
    Djibouti,

    /// <summary>Refers to Dominica.</summary>
    [CountryCodes("DM", "DMA", "212")]
    Dominica,

    /// <summary>Refers to Dominican Republic.</summary>
    [CountryCodes("DO", "DOM", "214")]
    DominicanRepublic,

    /// <summary>Refers to Ecuador.</summary>
    [CountryCodes("EC", "ECU", "218")]
    Ecuador,

    /// <summary>Refers to Egypt.</summary>
    [CountryCodes("EG", "EGY", "818")]
    Egypt,

    /// <summary>Refers to El Salvador.</summary>
    [CountryCodes("SV", "SLV", "222")]
    ElSalvador,

    /// <summary>Refers to Equatorial Guinea.</summary>
    [CountryCodes("GQ", "GNQ", "226")]
    EquatorialGuinea,

    /// <summary>Refers to Eritrea.</summary>
    [CountryCodes("ER", "ERI", "232")]
    Eritrea,

    /// <summary>Refers to Estonia.</summary>
    [CountryCodes("EE", "EST", "233")]
    Estonia,

    /// <summary>Refers to Eswatini.</summary>
    [CountryCodes("SZ", "SWZ", "748")]
    Eswatini,

    /// <summary>Refers to Ethiopia.</summary>
    [CountryCodes("ET", "ETH", "231")]
    Ethiopia,

    /// <summary>Refers to Falkland Islands (Malvinas).</summary>
    [CountryCodes("FK", "FLK", "238")]
    FalklandIslands,

    /// <summary>Refers to Faroe Islands.</summary>
    [CountryCodes("FO", "FRO", "234")]
    FaroeIslands,

    /// <summary>Refers to Fiji.</summary>
    [CountryCodes("FJ", "FJI", "242")]
    Fiji,

    /// <summary>Refers to Finland.</summary>
    [CountryCodes("FI", "FIN", "246")]
    Finland,

    /// <summary>Refers to France.</summary>
    [CountryCodes("FR", "FRA", "250")]
    France,

    /// <summary>Refers to French Guiana.</summary>
    [CountryCodes("GF", "GUF", "254")]
    FrenchGuiana,

    /// <summary>Refers to French Polynesia.</summary>
    [CountryCodes("PF", "PYF", "258")]
    FrenchPolynesia,

    /// <summary>Refers to French Southern Territories.</summary>
    [CountryCodes("TF", "ATF", "260")]
    FrenchSouthernTerritories,

    /// <summary>Refers to Gabon.</summary>
    [CountryCodes("GA", "GAB", "266")]
    Gabon,

    /// <summary>Refers to Gambia.</summary>
    [CountryCodes("GM", "GMB", "270")]
    Gambia,

    /// <summary>Refers to Georgia.</summary>
    [CountryCodes("GE", "GEO", "268")]
    Georgia,

    /// <summary>Refers to Germany.</summary>
    [CountryCodes("DE", "DEU", "276")]
    Germany,

    /// <summary>Refers to Ghana.</summary>
    [CountryCodes("GH", "GHA", "288")]
    Ghana,

    /// <summary>Refers to Gibraltar.</summary>
    [CountryCodes("GI", "GIB", "292")]
    Gibraltar,

    /// <summary>Refers to Greece.</summary>
    [CountryCodes("GR", "GRC", "300")]
    Greece,

    /// <summary>Refers to Greenland.</summary>
    [CountryCodes("GL", "GRL", "304")]
    Greenland,

    /// <summary>Refers to Grenada.</summary>
    [CountryCodes("GD", "GRD", "308")]
    Grenada,

    /// <summary>Refers to Guadeloupe.</summary>
    [CountryCodes("GP", "GLP", "312")]
    Guadeloupe,

    /// <summary>Refers to Guam.</summary>
    [CountryCodes("GU", "GUM", "316")]
    Guam,

    /// <summary>Refers to Guatemala.</summary>
    [CountryCodes("GT", "GTM", "320")]
    Guatemala,

    /// <summary>Refers to Guernsey.</summary>
    [CountryCodes("GG", "GGY", "831")]
    Guernsey,

    /// <summary>Refers to Guinea.</summary>
    [CountryCodes("GN", "GIN", "324")]
    Guinea,

    /// <summary>Refers to Guinea-Bissau.</summary>
    [CountryCodes("GW", "GNB", "624")]
    GuineaBissau,

    /// <summary>Refers to Guyana.</summary>
    [CountryCodes("GY", "GUY", "328")]
    Guyana,

    /// <summary>Refers to Haiti.</summary>
    [CountryCodes("HT", "HTI", "332")]
    Haiti,

    /// <summary>Refers to Heard Island and McDonald Islands.</summary>
    [CountryCodes("HM", "HMD", "334")]
    HeardIslandAndMcDonaldIslands,

    /// <summary>Refers to Holy See.</summary>
    [CountryCodes("VA", "VAT", "336")]
    HolySee,

    /// <summary>Refers to Honduras.</summary>
    [CountryCodes("HN", "HND", "340")]
    Honduras,

    /// <summary>Refers to Hong Kong.</summary>
    [CountryCodes("HK", "HKG", "344")]
    HongKong,

    /// <summary>Refers to Hungary.</summary>
    [CountryCodes("HU", "HUN", "348")]
    Hungary,

    /// <summary>Refers to Iceland.</summary>
    [CountryCodes("IS", "ISL", "352")]
    Iceland,

    /// <summary>Refers to India.</summary>
    [CountryCodes("IN", "IND", "356")]
    India,

    /// <summary>Refers to Indonesia.</summary>
    [CountryCodes("ID", "IDN", "360")]
    Indonesia,

    /// <summary>Refers to Iran, Islamic Republic of.</summary>
    [CountryCodes("IR", "IRN", "364")]
    Iran,

    /// <summary>Refers to Iraq.</summary>
    [CountryCodes("IQ", "IRQ", "368")]
    Iraq,

    /// <summary>Refers to Ireland.</summary>
    [CountryCodes("IE", "IRL", "372")]
    Ireland,

    /// <summary>Refers to Isle of Man.</summary>
    [CountryCodes("IM", "IMN", "833")]
    IsleOfMan,

    /// <summary>Refers to Israel.</summary>
    [CountryCodes("IL", "ISR", "376")]
    Israel,

    /// <summary>Refers to Italy.</summary>
    [CountryCodes("IT", "ITA", "380")]
    Italy,

    /// <summary>Refers to Jamaica.</summary>
    [CountryCodes("JM", "JAM", "388")]
    Jamaica,

    /// <summary>Refers to Japan.</summary>
    [CountryCodes("JP", "JPN", "392")]
    Japan,

    /// <summary>Refers to Jersey.</summary>
    [CountryCodes("JE", "JEY", "832")]
    Jersey,

    /// <summary>Refers to Jordan.</summary>
    [CountryCodes("JO", "JOR", "400")]
    Jordan,

    /// <summary>Refers to Kazakhstan.</summary>
    [CountryCodes("KZ", "KAZ", "398")]
    Kazakhstan,

    /// <summary>Refers to Kenya.</summary>
    [CountryCodes("KE", "KEN", "404")]
    Kenya,

    /// <summary>Refers to Kiribati.</summary>
    [CountryCodes("KI", "KIR", "296")]
    Kiribati,

    /// <summary>Refers to Kuwait.</summary>
    [CountryCodes("KW", "KWT", "414")]
    Kuwait,

    /// <summary>Refers to Kyrgyzstan.</summary>
    [CountryCodes("KG", "KGZ", "417")]
    Kyrgyzstan,

    /// <summary>Refers to Lao People's Democratic Republic.</summary>
    [CountryCodes("LA", "LAO", "418")]
    Laos,

    /// <summary>Refers to Latvia.</summary>
    [CountryCodes("LV", "LVA", "428")]
    Latvia,

    /// <summary>Refers to Lebanon.</summary>
    [CountryCodes("LB", "LBN", "422")]
    Lebanon,

    /// <summary>Refers to Lesotho.</summary>
    [CountryCodes("LS", "LSO", "426")]
    Lesotho,

    /// <summary>Refers to Liberia.</summary>
    [CountryCodes("LR", "LBR", "430")]
    Liberia,

    /// <summary>Refers to Libya.</summary>
    [CountryCodes("LY", "LBY", "434")]
    Libya,

    /// <summary>Refers to Liechtenstein.</summary>
    [CountryCodes("LI", "LIE", "438")]
    Liechtenstein,

    /// <summary>Refers to Lithuania.</summary>
    [CountryCodes("LT", "LTU", "440")]
    Lithuania,

    /// <summary>Refers to Luxembourg.</summary>
    [CountryCodes("LU", "LUX", "442")]
    Luxembourg,

    /// <summary>Refers to Macao.</summary>
    [CountryCodes("MO", "MAC", "446")]
    Macao,

    /// <summary>Refers to Madagascar.</summary>
    [CountryCodes("MG", "MDG", "450")]
    Madagascar,

    /// <summary>Refers to Malawi.</summary>
    [CountryCodes("MW", "MWI", "454")]
    Malawi,

    /// <summary>Refers to Malaysia.</summary>
    [CountryCodes("MY", "MYS", "458")]
    Malaysia,

    /// <summary>Refers to Maldives.</summary>
    [CountryCodes("MV", "MDV", "462")]
    Maldives,

    /// <summary>Refers to Mali.</summary>
    [CountryCodes("ML", "MLI", "466")]
    Mali,

    /// <summary>Refers to Malta.</summary>
    [CountryCodes("MT", "MLT", "470")]
    Malta,

    /// <summary>Refers to Marshall Islands.</summary>
    [CountryCodes("MH", "MHL", "584")]
    MarshallIslands,

    /// <summary>Refers to Martinique.</summary>
    [CountryCodes("MQ", "MTQ", "474")]
    Martinique,

    /// <summary>Refers to Mauritania.</summary>
    [CountryCodes("MR", "MRT", "478")]
    Mauritania,

    /// <summary>Refers to Mauritius.</summary>
    [CountryCodes("MU", "MUS", "480")]
    Mauritius,

    /// <summary>Refers to Mayotte.</summary>
    [CountryCodes("YT", "MYT", "175")]
    Mayotte,

    /// <summary>Refers to Mexico.</summary>
    [CountryCodes("MX", "MEX", "484")]
    Mexico,

    /// <summary>Refers to Micronesia, Federated States of.</summary>
    [CountryCodes("FM", "FSM", "583")]
    Micronesia,

    /// <summary>Refers to Moldova, Republic of.</summary>
    [CountryCodes("MD", "MDA", "498")]
    Moldova,

    /// <summary>Refers to Monaco.</summary>
    [CountryCodes("MC", "MCO", "492")]
    Monaco,

    /// <summary>Refers to Mongolia.</summary>
    [CountryCodes("MN", "MNG", "496")]
    Mongolia,

    /// <summary>Refers to Montenegro.</summary>
    [CountryCodes("ME", "MNE", "499")]
    Montenegro,

    /// <summary>Refers to Montserrat.</summary>
    [CountryCodes("MS", "MSR", "500")]
    Montserrat,

    /// <summary>Refers to Morocco.</summary>
    [CountryCodes("MA", "MAR", "504")]
    Morocco,

    /// <summary>Refers to Mozambique.</summary>
    [CountryCodes("MZ", "MOZ", "508")]
    Mozambique,

    /// <summary>Refers to Myanmar.</summary>
    [CountryCodes("MM", "MMR", "104")]
    Myanmar,

    /// <summary>Refers to Namibia.</summary>
    [CountryCodes("NA", "NAM", "516")]
    Namibia,

    /// <summary>Refers to Nauru.</summary>
    [CountryCodes("NR", "NRU", "520")]
    Nauru,

    /// <summary>Refers to Nepal.</summary>
    [CountryCodes("NP", "NPL", "524")]
    Nepal,

    /// <summary>Refers to Netherlands, Kingdom of the.</summary>
    [CountryCodes("NL", "NLD", "528")]
    Netherlands,

    /// <summary>Refers to New Caledonia.</summary>
    [CountryCodes("NC", "NCL", "540")]
    NewCaledonia,

    /// <summary>Refers to New Zealand.</summary>
    [CountryCodes("NZ", "NZL", "554")]
    NewZealand,

    /// <summary>Refers to Nicaragua.</summary>
    [CountryCodes("NI", "NIC", "558")]
    Nicaragua,

    /// <summary>Refers to Niger.</summary>
    [CountryCodes("NE", "NER", "562")]
    Niger,

    /// <summary>Refers to Nigeria.</summary>
    [CountryCodes("NG", "NGA", "566")]
    Nigeria,

    /// <summary>Refers to Niue.</summary>
    [CountryCodes("NU", "NIU", "570")]
    Niue,

    /// <summary>Refers to Norfolk Island.</summary>
    [CountryCodes("NF", "NFK", "574")]
    NorfolkIsland,

    /// <summary>Refers to Korea, Democratic People's Republic of.</summary>
    [CountryCodes("KP", "PRK", "408")]
    NorthKorea,

    /// <summary>Refers to North Macedonia.</summary>
    [CountryCodes("MK", "MKD", "807")]
    NorthMacedonia,

    /// <summary>Refers to Northern Mariana Islands.</summary>
    [CountryCodes("MP", "MNP", "580")]
    NorthernMarianaIslands,

    /// <summary>Refers to Norway.</summary>
    [CountryCodes("NO", "NOR", "578")]
    Norway,

    /// <summary>Refers to Oman.</summary>
    [CountryCodes("OM", "OMN", "512")]
    Oman,

    /// <summary>Refers to Pakistan.</summary>
    [CountryCodes("PK", "PAK", "586")]
    Pakistan,

    /// <summary>Refers to Palau.</summary>
    [CountryCodes("PW", "PLW", "585")]
    Palau,

    /// <summary>Refers to Palestine, State of.</summary>
    [CountryCodes("PS", "PSE", "275")]
    Palestine,

    /// <summary>Refers to Panama.</summary>
    [CountryCodes("PA", "PAN", "591")]
    Panama,

    /// <summary>Refers to Papua New Guinea.</summary>
    [CountryCodes("PG", "PNG", "598")]
    PapuaNewGuinea,

    /// <summary>Refers to Paraguay.</summary>
    [CountryCodes("PY", "PRY", "600")]
    Paraguay,

    /// <summary>Refers to Peru.</summary>
    [CountryCodes("PE", "PER", "604")]
    Peru,

    /// <summary>Refers to Philippines.</summary>
    [CountryCodes("PH", "PHL", "608")]
    Philippines,

    /// <summary>Refers to Pitcairn.</summary>
    [CountryCodes("PN", "PCN", "612")]
    Pitcairn,

    /// <summary>Refers to Poland.</summary>
    [CountryCodes("PL", "POL", "616")]
    Poland,

    /// <summary>Refers to Portugal.</summary>
    [CountryCodes("PT", "PRT", "620")]
    Portugal,

    /// <summary>Refers to Puerto Rico.</summary>
    [CountryCodes("PR", "PRI", "630")]
    PuertoRico,

    /// <summary>Refers to Qatar.</summary>
    [CountryCodes("QA", "QAT", "634")]
    Qatar,

    /// <summary>Refers to Réunion.</summary>
    [CountryCodes("RE", "REU", "638")]
    Reunion,

    /// <summary>Refers to Romania.</summary>
    [CountryCodes("RO", "ROU", "642")]
    Romania,

    /// <summary>Refers to Russian Federation.</summary>
    [CountryCodes("RU", "RUS", "643")]
    Russia,

    /// <summary>Refers to Rwanda.</summary>
    [CountryCodes("RW", "RWA", "646")]
    Rwanda,

    /// <summary>Refers to Saint Barthélemy.</summary>
    [CountryCodes("BL", "BLM", "652")]
    SaintBarthelemy,

    /// <summary>Refers to Saint Helena, Ascension and Tristan da Cunha.</summary>
    [CountryCodes("SH", "SHN", "654")]
    SaintHelenaAscensionAndTristanDaCunha,

    /// <summary>Refers to Saint Kitts and Nevis.</summary>
    [CountryCodes("KN", "KNA", "659")]
    SaintKittsAndNevis,

    /// <summary>Refers to Saint Lucia.</summary>
    [CountryCodes("LC", "LCA", "662")]
    SaintLucia,

    /// <summary>Refers to Saint Martin (French part).</summary>
    [CountryCodes("MF", "MAF", "663")]
    SaintMartin,

    /// <summary>Refers to Saint Pierre and Miquelon.</summary>
    [CountryCodes("PM", "SPM", "666")]
    SaintPierreAndMiquelon,

    /// <summary>Refers to Saint Vincent and the Grenadines.</summary>
    [CountryCodes("VC", "VCT", "670")]
    SaintVincentAndTheGrenadines,

    /// <summary>Refers to Samoa.</summary>
    [CountryCodes("WS", "WSM", "882")]
    Samoa,

    /// <summary>Refers to San Marino.</summary>
    [CountryCodes("SM", "SMR", "674")]
    SanMarino,

    /// <summary>Refers to Sao Tome and Principe.</summary>
    [CountryCodes("ST", "STP", "678")]
    SaoTomeAndPrincipe,

    /// <summary>Refers to Saudi Arabia.</summary>
    [CountryCodes("SA", "SAU", "682")]
    SaudiArabia,

    /// <summary>Refers to Senegal.</summary>
    [CountryCodes("SN", "SEN", "686")]
    Senegal,

    /// <summary>Refers to Serbia.</summary>
    [CountryCodes("RS", "SRB", "688")]
    Serbia,

    /// <summary>Refers to Seychelles.</summary>
    [CountryCodes("SC", "SYC", "690")]
    Seychelles,

    /// <summary>Refers to Sierra Leone.</summary>
    [CountryCodes("SL", "SLE", "694")]
    SierraLeone,

    /// <summary>Refers to Singapore.</summary>
    [CountryCodes("SG", "SGP", "702")]
    Singapore,

    /// <summary>Refers to Sint Maarten (Dutch part).</summary>
    [CountryCodes("SX", "SXM", "534")]
    SintMaarten,

    /// <summary>Refers to Slovakia.</summary>
    [CountryCodes("SK", "SVK", "703")]
    Slovakia,

    /// <summary>Refers to Slovenia.</summary>
    [CountryCodes("SI", "SVN", "705")]
    Slovenia,

    /// <summary>Refers to Solomon Islands.</summary>
    [CountryCodes("SB", "SLB", "090")]
    SolomonIslands,

    /// <summary>Refers to Somalia.</summary>
    [CountryCodes("SO", "SOM", "706")]
    Somalia,

    /// <summary>Refers to South Africa.</summary>
    [CountryCodes("ZA", "ZAF", "710")]
    SouthAfrica,

    /// <summary>Refers to South Georgia and the South Sandwich Islands.</summary>
    [CountryCodes("GS", "SGS", "239")]
    SouthGeorgiaAndTheSouthSandwichIslands,

    /// <summary>Refers to Korea, Republic of.</summary>
    [CountryCodes("KR", "KOR", "410")]
    SouthKorea,

    /// <summary>Refers to South Sudan.</summary>
    [CountryCodes("SS", "SSD", "728")]
    SouthSudan,

    /// <summary>Refers to Spain.</summary>
    [CountryCodes("ES", "ESP", "724")]
    Spain,

    /// <summary>Refers to Sri Lanka.</summary>
    [CountryCodes("LK", "LKA", "144")]
    SriLanka,

    /// <summary>Refers to Sudan.</summary>
    [CountryCodes("SD", "SDN", "729")]
    Sudan,

    /// <summary>Refers to Suriname.</summary>
    [CountryCodes("SR", "SUR", "740")]
    Suriname,

    /// <summary>Refers to Svalbard and Jan Mayen.</summary>
    [CountryCodes("SJ", "SJM", "744")]
    SvalbardAndJanMayen,

    /// <summary>Refers to Sweden.</summary>
    [CountryCodes("SE", "SWE", "752")]
    Sweden,

    /// <summary>Refers to Switzerland.</summary>
    [CountryCodes("CH", "CHE", "756")]
    Switzerland,

    /// <summary>Refers to Syrian Arab Republic.</summary>
    [CountryCodes("SY", "SYR", "760")]
    Syria,

    /// <summary>Refers to Taiwan, Province of China.</summary>
    [CountryCodes("TW", "TWN", "158")]
    Taiwan,

    /// <summary>Refers to Tajikistan.</summary>
    [CountryCodes("TJ", "TJK", "762")]
    Tajikistan,

    /// <summary>Refers to Tanzania, United Republic of.</summary>
    [CountryCodes("TZ", "TZA", "834")]
    Tanzania,

    /// <summary>Refers to Thailand.</summary>
    [CountryCodes("TH", "THA", "764")]
    Thailand,

    /// <summary>Refers to Timor-Leste.</summary>
    [CountryCodes("TL", "TLS", "626")]
    TimorLeste,

    /// <summary>Refers to Togo.</summary>
    [CountryCodes("TG", "TGO", "768")]
    Togo,

    /// <summary>Refers to Tokelau.</summary>
    [CountryCodes("TK", "TKL", "772")]
    Tokelau,

    /// <summary>Refers to Tonga.</summary>
    [CountryCodes("TO", "TON", "776")]
    Tonga,

    /// <summary>Refers to Trinidad and Tobago.</summary>
    [CountryCodes("TT", "TTO", "780")]
    TrinidadAndTobago,

    /// <summary>Refers to Tunisia.</summary>
    [CountryCodes("TN", "TUN", "788")]
    Tunisia,

    /// <summary>Refers to Türkiye.</summary>
    [CountryCodes("TR", "TUR", "792")]
    Turkiye,

    /// <summary>Refers to Turkmenistan.</summary>
    [CountryCodes("TM", "TKM", "795")]
    Turkmenistan,

    /// <summary>Refers to Turks and Caicos Islands.</summary>
    [CountryCodes("TC", "TCA", "796")]
    TurksAndCaicosIslands,

    /// <summary>Refers to Tuvalu.</summary>
    [CountryCodes("TV", "TUV", "798")]
    Tuvalu,

    /// <summary>Refers to Uganda.</summary>
    [CountryCodes("UG", "UGA", "800")]
    Uganda,

    /// <summary>Refers to Ukraine.</summary>
    [CountryCodes("UA", "UKR", "804")]
    Ukraine,

    /// <summary>Refers to United Arab Emirates.</summary>
    [CountryCodes("AE", "ARE", "784")]
    UnitedArabEmirates,

    /// <summary>Refers to United Kingdom of Great Britain and Northern Ireland.</summary>
    [CountryCodes("GB", "GBR", "826")]
    UnitedKingdom,

    /// <summary>Refers to United States of America.</summary>
    [CountryCodes("US", "USA", "840")]
    UnitedStates,

    /// <summary>Refers to United States Minor Outlying Islands.</summary>
    [CountryCodes("UM", "UMI", "581")]
    UnitedStatesMinorOutlyingIslands,

    /// <summary>Refers to Uruguay.</summary>
    [CountryCodes("UY", "URY", "858")]
    Uruguay,

    /// <summary>Refers to Uzbekistan.</summary>
    [CountryCodes("UZ", "UZB", "860")]
    Uzbekistan,

    /// <summary>Refers to Vanuatu.</summary>
    [CountryCodes("VU", "VUT", "548")]
    Vanuatu,

    /// <summary>Refers to Venezuela, Bolivarian Republic of.</summary>
    [CountryCodes("VE", "VEN", "862")]
    Venezuela,

    /// <summary>Refers to Viet Nam.</summary>
    [CountryCodes("VN", "VNM", "704")]
    VietNam,

    /// <summary>Refers to Virgin Islands (British).</summary>
    [CountryCodes("VG", "VGB", "092")]
    VirginIslandsBritish,

    /// <summary>Refers to Virgin Islands (U.S.).</summary>
    [CountryCodes("VI", "VIR", "850")]
    VirginIslandsUs,

    /// <summary>Refers to Wallis and Futuna.</summary>
    [CountryCodes("WF", "WLF", "876")]
    WallisAndFutuna,

    /// <summary>Refers to Western Sahara.</summary>
    [CountryCodes("EH", "ESH", "732")]
    WesternSahara,

    /// <summary>Refers to Yemen.</summary>
    [CountryCodes("YE", "YEM", "887")]
    Yemen,

    /// <summary>Refers to Zambia.</summary>
    [CountryCodes("ZM", "ZMB", "894")]
    Zambia,

    /// <summary>Refers to Zimbabwe.</summary>
    [CountryCodes("ZW", "ZWE", "716")]
    Zimbabwe,
}
