# Countries

*Last updated: 2026-12-11*

> The states and territories ISO 3166 lists, bound for the `wod-sdk-beta.countries` repository. Until it exists it
> lives here, shaped as that repository will be, and SCFD references it as a class library, never the other way.

| Contract | Is | SCFD today | Members |
|---|---|---|---|
| `ICountry` | a state or territory as ISO 3166 lists it | an organization's country | none yet |
| `CountryType` | the ISO 3166-1 list as reference data, codes in `CountryCodes` attributes; stored by name | an organization's country | 249 |

- references no other layer
- `Countries.Tests.Unit` checks every member carries its codes
- not packed: it ships as a package once its contracts settle
- the model behind it: [real-world model](../../../../architecture/real-world-model/real-world-model.md)

## Names

- a member is its ISO 3166-1 English short name with qualifiers in parentheses or after a trailing comma dropped, diacritics and punctuation stripped, in PascalCase; two names that would collide keep their qualifier (`Congo` / `CongoDemocraticRepublic`, `VirginIslandsBritish` / `VirginIslandsUs`); a formal long form keeps its common short name (developer, 2026-12-11)
- kept short names: `UnitedKingdom`, `UnitedStates`, `Russia`, `Syria`, `Laos`, `Brunei`, `Taiwan`, `NorthKorea`, `SouthKorea`; their ISO forms are in the table below
- `Nauru` follows ISO and iso-codes; one Wikipedia table lists `Naoero`
- sources, retrieved 2026-12-11: [ISO Online Browsing Platform](https://www.iso.org/obp/ui/#search/code/), [Wikipedia ISO 3166-1](https://en.wikipedia.org/wiki/ISO_3166-1), [Debian iso-codes](https://salsa.debian.org/iso-codes-team/iso-codes/-/blob/main/data/iso_3166-1.json)

| Alpha-2 | Member | ISO English short name | ISO |
|---|---|---|---|
| AF | `Afghanistan` | Afghanistan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AF) |
| AX | `AlandIslands` | Åland Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AX) |
| AL | `Albania` | Albania | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AL) |
| DZ | `Algeria` | Algeria | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:DZ) |
| AS | `AmericanSamoa` | American Samoa | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AS) |
| AD | `Andorra` | Andorra | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AD) |
| AO | `Angola` | Angola | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AO) |
| AI | `Anguilla` | Anguilla | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AI) |
| AQ | `Antarctica` | Antarctica | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AQ) |
| AG | `AntiguaAndBarbuda` | Antigua and Barbuda | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AG) |
| AR | `Argentina` | Argentina | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AR) |
| AM | `Armenia` | Armenia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AM) |
| AW | `Aruba` | Aruba | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AW) |
| AU | `Australia` | Australia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AU) |
| AT | `Austria` | Austria | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AT) |
| AZ | `Azerbaijan` | Azerbaijan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AZ) |
| BS | `Bahamas` | Bahamas | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BS) |
| BH | `Bahrain` | Bahrain | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BH) |
| BD | `Bangladesh` | Bangladesh | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BD) |
| BB | `Barbados` | Barbados | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BB) |
| BY | `Belarus` | Belarus | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BY) |
| BE | `Belgium` | Belgium | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BE) |
| BZ | `Belize` | Belize | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BZ) |
| BJ | `Benin` | Benin | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BJ) |
| BM | `Bermuda` | Bermuda | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BM) |
| BT | `Bhutan` | Bhutan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BT) |
| BO | `Bolivia` | Bolivia, Plurinational State of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BO) |
| BQ | `BonaireSintEustatiusAndSaba` | Bonaire, Sint Eustatius and Saba | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BQ) |
| BA | `BosniaAndHerzegovina` | Bosnia and Herzegovina | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BA) |
| BW | `Botswana` | Botswana | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BW) |
| BV | `BouvetIsland` | Bouvet Island | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BV) |
| BR | `Brazil` | Brazil | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BR) |
| IO | `BritishIndianOceanTerritory` | British Indian Ocean Territory | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IO) |
| BN | `Brunei` | Brunei Darussalam | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BN) |
| BG | `Bulgaria` | Bulgaria | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BG) |
| BF | `BurkinaFaso` | Burkina Faso | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BF) |
| BI | `Burundi` | Burundi | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BI) |
| CV | `CaboVerde` | Cabo Verde | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CV) |
| KH | `Cambodia` | Cambodia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KH) |
| CM | `Cameroon` | Cameroon | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CM) |
| CA | `Canada` | Canada | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CA) |
| KY | `CaymanIslands` | Cayman Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KY) |
| CF | `CentralAfricanRepublic` | Central African Republic | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CF) |
| TD | `Chad` | Chad | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TD) |
| CL | `Chile` | Chile | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CL) |
| CN | `China` | China | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CN) |
| CX | `ChristmasIsland` | Christmas Island | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CX) |
| CC | `CocosIslands` | Cocos (Keeling) Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CC) |
| CO | `Colombia` | Colombia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CO) |
| KM | `Comoros` | Comoros | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KM) |
| CG | `Congo` | Congo | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CG) |
| CD | `CongoDemocraticRepublic` | Congo, Democratic Republic of the | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CD) |
| CK | `CookIslands` | Cook Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CK) |
| CR | `CostaRica` | Costa Rica | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CR) |
| CI | `CoteDivoire` | Côte d'Ivoire | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CI) |
| HR | `Croatia` | Croatia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:HR) |
| CU | `Cuba` | Cuba | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CU) |
| CW | `Curacao` | Curaçao | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CW) |
| CY | `Cyprus` | Cyprus | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CY) |
| CZ | `Czechia` | Czechia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CZ) |
| DK | `Denmark` | Denmark | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:DK) |
| DJ | `Djibouti` | Djibouti | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:DJ) |
| DM | `Dominica` | Dominica | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:DM) |
| DO | `DominicanRepublic` | Dominican Republic | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:DO) |
| EC | `Ecuador` | Ecuador | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:EC) |
| EG | `Egypt` | Egypt | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:EG) |
| SV | `ElSalvador` | El Salvador | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SV) |
| GQ | `EquatorialGuinea` | Equatorial Guinea | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GQ) |
| ER | `Eritrea` | Eritrea | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ER) |
| EE | `Estonia` | Estonia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:EE) |
| SZ | `Eswatini` | Eswatini | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SZ) |
| ET | `Ethiopia` | Ethiopia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ET) |
| FK | `FalklandIslands` | Falkland Islands (Malvinas) | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:FK) |
| FO | `FaroeIslands` | Faroe Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:FO) |
| FJ | `Fiji` | Fiji | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:FJ) |
| FI | `Finland` | Finland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:FI) |
| FR | `France` | France | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:FR) |
| GF | `FrenchGuiana` | French Guiana | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GF) |
| PF | `FrenchPolynesia` | French Polynesia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PF) |
| TF | `FrenchSouthernTerritories` | French Southern Territories | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TF) |
| GA | `Gabon` | Gabon | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GA) |
| GM | `Gambia` | Gambia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GM) |
| GE | `Georgia` | Georgia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GE) |
| DE | `Germany` | Germany | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:DE) |
| GH | `Ghana` | Ghana | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GH) |
| GI | `Gibraltar` | Gibraltar | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GI) |
| GR | `Greece` | Greece | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GR) |
| GL | `Greenland` | Greenland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GL) |
| GD | `Grenada` | Grenada | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GD) |
| GP | `Guadeloupe` | Guadeloupe | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GP) |
| GU | `Guam` | Guam | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GU) |
| GT | `Guatemala` | Guatemala | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GT) |
| GG | `Guernsey` | Guernsey | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GG) |
| GN | `Guinea` | Guinea | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GN) |
| GW | `GuineaBissau` | Guinea-Bissau | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GW) |
| GY | `Guyana` | Guyana | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GY) |
| HT | `Haiti` | Haiti | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:HT) |
| HM | `HeardIslandAndMcDonaldIslands` | Heard Island and McDonald Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:HM) |
| VA | `HolySee` | Holy See | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VA) |
| HN | `Honduras` | Honduras | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:HN) |
| HK | `HongKong` | Hong Kong | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:HK) |
| HU | `Hungary` | Hungary | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:HU) |
| IS | `Iceland` | Iceland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IS) |
| IN | `India` | India | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IN) |
| ID | `Indonesia` | Indonesia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ID) |
| IR | `Iran` | Iran, Islamic Republic of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IR) |
| IQ | `Iraq` | Iraq | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IQ) |
| IE | `Ireland` | Ireland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IE) |
| IM | `IsleOfMan` | Isle of Man | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IM) |
| IL | `Israel` | Israel | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IL) |
| IT | `Italy` | Italy | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:IT) |
| JM | `Jamaica` | Jamaica | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:JM) |
| JP | `Japan` | Japan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:JP) |
| JE | `Jersey` | Jersey | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:JE) |
| JO | `Jordan` | Jordan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:JO) |
| KZ | `Kazakhstan` | Kazakhstan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KZ) |
| KE | `Kenya` | Kenya | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KE) |
| KI | `Kiribati` | Kiribati | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KI) |
| KW | `Kuwait` | Kuwait | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KW) |
| KG | `Kyrgyzstan` | Kyrgyzstan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KG) |
| LA | `Laos` | Lao People's Democratic Republic | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LA) |
| LV | `Latvia` | Latvia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LV) |
| LB | `Lebanon` | Lebanon | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LB) |
| LS | `Lesotho` | Lesotho | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LS) |
| LR | `Liberia` | Liberia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LR) |
| LY | `Libya` | Libya | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LY) |
| LI | `Liechtenstein` | Liechtenstein | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LI) |
| LT | `Lithuania` | Lithuania | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LT) |
| LU | `Luxembourg` | Luxembourg | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LU) |
| MO | `Macao` | Macao | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MO) |
| MG | `Madagascar` | Madagascar | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MG) |
| MW | `Malawi` | Malawi | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MW) |
| MY | `Malaysia` | Malaysia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MY) |
| MV | `Maldives` | Maldives | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MV) |
| ML | `Mali` | Mali | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ML) |
| MT | `Malta` | Malta | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MT) |
| MH | `MarshallIslands` | Marshall Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MH) |
| MQ | `Martinique` | Martinique | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MQ) |
| MR | `Mauritania` | Mauritania | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MR) |
| MU | `Mauritius` | Mauritius | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MU) |
| YT | `Mayotte` | Mayotte | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:YT) |
| MX | `Mexico` | Mexico | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MX) |
| FM | `Micronesia` | Micronesia, Federated States of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:FM) |
| MD | `Moldova` | Moldova, Republic of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MD) |
| MC | `Monaco` | Monaco | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MC) |
| MN | `Mongolia` | Mongolia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MN) |
| ME | `Montenegro` | Montenegro | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ME) |
| MS | `Montserrat` | Montserrat | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MS) |
| MA | `Morocco` | Morocco | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MA) |
| MZ | `Mozambique` | Mozambique | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MZ) |
| MM | `Myanmar` | Myanmar | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MM) |
| NA | `Namibia` | Namibia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NA) |
| NR | `Nauru` | Nauru | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NR) |
| NP | `Nepal` | Nepal | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NP) |
| NL | `Netherlands` | Netherlands, Kingdom of the | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NL) |
| NC | `NewCaledonia` | New Caledonia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NC) |
| NZ | `NewZealand` | New Zealand | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NZ) |
| NI | `Nicaragua` | Nicaragua | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NI) |
| NE | `Niger` | Niger | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NE) |
| NG | `Nigeria` | Nigeria | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NG) |
| NU | `Niue` | Niue | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NU) |
| NF | `NorfolkIsland` | Norfolk Island | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NF) |
| KP | `NorthKorea` | Korea, Democratic People's Republic of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KP) |
| MK | `NorthMacedonia` | North Macedonia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MK) |
| MP | `NorthernMarianaIslands` | Northern Mariana Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MP) |
| NO | `Norway` | Norway | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:NO) |
| OM | `Oman` | Oman | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:OM) |
| PK | `Pakistan` | Pakistan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PK) |
| PW | `Palau` | Palau | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PW) |
| PS | `Palestine` | Palestine, State of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PS) |
| PA | `Panama` | Panama | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PA) |
| PG | `PapuaNewGuinea` | Papua New Guinea | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PG) |
| PY | `Paraguay` | Paraguay | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PY) |
| PE | `Peru` | Peru | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PE) |
| PH | `Philippines` | Philippines | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PH) |
| PN | `Pitcairn` | Pitcairn | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PN) |
| PL | `Poland` | Poland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PL) |
| PT | `Portugal` | Portugal | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PT) |
| PR | `PuertoRico` | Puerto Rico | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PR) |
| QA | `Qatar` | Qatar | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:QA) |
| RE | `Reunion` | Réunion | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:RE) |
| RO | `Romania` | Romania | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:RO) |
| RU | `Russia` | Russian Federation | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:RU) |
| RW | `Rwanda` | Rwanda | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:RW) |
| BL | `SaintBarthelemy` | Saint Barthélemy | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:BL) |
| SH | `SaintHelenaAscensionAndTristanDaCunha` | Saint Helena, Ascension and Tristan da Cunha | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SH) |
| KN | `SaintKittsAndNevis` | Saint Kitts and Nevis | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KN) |
| LC | `SaintLucia` | Saint Lucia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LC) |
| MF | `SaintMartin` | Saint Martin (French part) | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:MF) |
| PM | `SaintPierreAndMiquelon` | Saint Pierre and Miquelon | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:PM) |
| VC | `SaintVincentAndTheGrenadines` | Saint Vincent and the Grenadines | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VC) |
| WS | `Samoa` | Samoa | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:WS) |
| SM | `SanMarino` | San Marino | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SM) |
| ST | `SaoTomeAndPrincipe` | Sao Tome and Principe | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ST) |
| SA | `SaudiArabia` | Saudi Arabia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SA) |
| SN | `Senegal` | Senegal | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SN) |
| RS | `Serbia` | Serbia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:RS) |
| SC | `Seychelles` | Seychelles | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SC) |
| SL | `SierraLeone` | Sierra Leone | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SL) |
| SG | `Singapore` | Singapore | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SG) |
| SX | `SintMaarten` | Sint Maarten (Dutch part) | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SX) |
| SK | `Slovakia` | Slovakia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SK) |
| SI | `Slovenia` | Slovenia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SI) |
| SB | `SolomonIslands` | Solomon Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SB) |
| SO | `Somalia` | Somalia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SO) |
| ZA | `SouthAfrica` | South Africa | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ZA) |
| GS | `SouthGeorgiaAndTheSouthSandwichIslands` | South Georgia and the South Sandwich Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GS) |
| KR | `SouthKorea` | Korea, Republic of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:KR) |
| SS | `SouthSudan` | South Sudan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SS) |
| ES | `Spain` | Spain | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ES) |
| LK | `SriLanka` | Sri Lanka | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:LK) |
| SD | `Sudan` | Sudan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SD) |
| SR | `Suriname` | Suriname | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SR) |
| SJ | `SvalbardAndJanMayen` | Svalbard and Jan Mayen | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SJ) |
| SE | `Sweden` | Sweden | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SE) |
| CH | `Switzerland` | Switzerland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:CH) |
| SY | `Syria` | Syrian Arab Republic | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:SY) |
| TW | `Taiwan` | Taiwan, Province of China | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TW) |
| TJ | `Tajikistan` | Tajikistan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TJ) |
| TZ | `Tanzania` | Tanzania, United Republic of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TZ) |
| TH | `Thailand` | Thailand | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TH) |
| TL | `TimorLeste` | Timor-Leste | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TL) |
| TG | `Togo` | Togo | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TG) |
| TK | `Tokelau` | Tokelau | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TK) |
| TO | `Tonga` | Tonga | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TO) |
| TT | `TrinidadAndTobago` | Trinidad and Tobago | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TT) |
| TN | `Tunisia` | Tunisia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TN) |
| TR | `Turkiye` | Türkiye | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TR) |
| TM | `Turkmenistan` | Turkmenistan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TM) |
| TC | `TurksAndCaicosIslands` | Turks and Caicos Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TC) |
| TV | `Tuvalu` | Tuvalu | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:TV) |
| UG | `Uganda` | Uganda | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:UG) |
| UA | `Ukraine` | Ukraine | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:UA) |
| AE | `UnitedArabEmirates` | United Arab Emirates | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:AE) |
| GB | `UnitedKingdom` | United Kingdom of Great Britain and Northern Ireland | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:GB) |
| US | `UnitedStates` | United States of America | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:US) |
| UM | `UnitedStatesMinorOutlyingIslands` | United States Minor Outlying Islands | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:UM) |
| UY | `Uruguay` | Uruguay | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:UY) |
| UZ | `Uzbekistan` | Uzbekistan | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:UZ) |
| VU | `Vanuatu` | Vanuatu | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VU) |
| VE | `Venezuela` | Venezuela, Bolivarian Republic of | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VE) |
| VN | `VietNam` | Viet Nam | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VN) |
| VG | `VirginIslandsBritish` | Virgin Islands (British) | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VG) |
| VI | `VirginIslandsUs` | Virgin Islands (U.S.) | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:VI) |
| WF | `WallisAndFutuna` | Wallis and Futuna | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:WF) |
| EH | `WesternSahara` | Western Sahara | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:EH) |
| YE | `Yemen` | Yemen | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:YE) |
| ZM | `Zambia` | Zambia | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ZM) |
| ZW | `Zimbabwe` | Zimbabwe | [OBP](https://www.iso.org/obp/ui/#iso:code:3166:ZW) |

## Later

- borders, population and regions, served by the countries API
