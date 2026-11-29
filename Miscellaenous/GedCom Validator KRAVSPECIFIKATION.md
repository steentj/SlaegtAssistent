# GEDCOM Validator – kravspecifikation

Designet ligger her (tre faner, dansk og engelsk): "Miscellaenous/GEDCOM Validator – Mac App Layout-png"

## 1. Formål

En lille Mac-app (Avalonia/.NET, kan også køre på Windows), der læser en GEDCOM-fil og:

1. **Validerer syntaks** efter GEDCOM-formatet.
2. **Validerer semantik**: personer og familier er repræsenteret korrekt og hænger sammen.
3. **Rådgiver**: påpeger uensartet brug af tags til oplysninger, der sandsynligvis er den samme (fx folketælling som `CENS`, `RESI` og `EVEN`). Tonen er en nøjeregnende lærer.
4. **Fuldstændighedsscore**: giver hver person en score for, hvor godt personen er dokumenteret.

## 2. Grundprincipper (må ikke brydes)

- **Filen ændres aldrig.** Åbn den skrivebeskyttet. Ingen "ret automatisk"-funktioner. Rettelser sker i et slægtsprogram, fx MacFamilyTree. Appen viser *hvad* der skal rettes og *hvor* (xref og linjenummer).
- **Lokal og privat.** Ingen netværkskald, ingen telemetri, ingen skytjenester.
- **Dansk og engelsk.** Alle tekster i `.resx`-ressourcefiler (`da` er standard, `en` er alternativ). Sproget kan skiftes i værktøjslinjen uden at genstarte. Ingen tekster hårdkodes i koden. Regelbeskeder hentes via regel-ID.
- **Kernen uden UI.** Al logik ligger i et klassebibliotek med enhedstests. UI'et kalder kun kernen.
- **Robust.** En fil med fejl må aldrig få appen til at gå ned. Parseren fortsætter efter fejl og samler alle fund.

## 3. Projektstruktur

```
GedcomChecker.sln
  GedcomChecker.Core/        parser, regler, rådgiver, score, rapportering
  GedcomChecker.Tests/       xUnit, testdata/*.ged
  GedcomChecker.App/         Avalonia, MVVM, ressourcefiler (da/en)
```

## 4. Fund (fælles datamodel)

Hvert fund har: `RuleId`, `Category` (Syntax | Semantic | Advisor), `Severity` (Error | Warning | Tip), `Line` (kan mangle), `RecordXref` (kan mangle), `MessageKey`, `MessageArgs`, `ContextLines` (±3 linjer), `Guidance` (nøgle til rettevejledning).

## 5. Syntaktiske regler (GEDCOM 5.5.1; 5.5 og 7.0 kan vælges)

| ID | Regel | Alvor |
|---|---|---|
| SYN-001 | Linjen følger `niveau [xref] tag [værdi]` | Fejl |
| SYN-002 | Niveau er et heltal uden foranstillet nul; højst +1 i forhold til forrige linje (niveauspring) | Fejl |
| SYN-003 | Xref har formen `@…@`, er unikt i filen, og linjen er højst 255 tegn | Fejl |
| SYN-004 | Filen starter med `0 HEAD` og slutter med `0 TRLR` | Fejl |
| SYN-005 | `HEAD` indeholder påkrævede underposter (`SOUR`, `GEDC` med `VERS` og `FORM`, `CHAR`) | Fejl |
| SYN-006 | Tag er defineret i den valgte version, i den kontekst det står. Tags, der begynder med `_`, er brugerdefinerede og giver kun et tip | Fejl |
| SYN-007 | `CONC`/`CONT` følger kun efter en linje med værdi og står ét niveau dybere | Fejl |
| SYN-008 | Datoer følger GEDCOM-formen (`DD MMM ÅÅÅÅ`, `ABT`, `BEF`, `AFT`, `BET…AND`, `FROM…TO`) | Fejl |
| SYN-009 | Værdier med fast domæne er gyldige (fx `SEX`, `PEDI`, `QUAY`) | Fejl |
| SYN-010 | Tegnsæt: filen er gyldig UTF-8 (eller læsbar ANSEL/ANSI med advarsel), og `CHAR` svarer til faktisk kodning | Advarsel |
| SYN-011 | Pointerværdier (`@…@`) står kun, hvor en pointer er tilladt | Fejl |

## 6. Semantiske regler

| ID | Regel | Alvor |
|---|---|---|
| SEM-001 | Alle pointere (`HUSB`, `WIFE`, `CHIL`, `FAMC`, `FAMS`, `SOUR`, `OBJE`, `NOTE`, `REPO`, `SUBM`) peger på en eksisterende post af rette type | Fejl |
| SEM-002 | Gensidighed: `CHIL` i familie ↔ `FAMC` hos barnet. `HUSB`/`WIFE` ↔ `FAMS` hos personen | Fejl |
| SEM-003 | Ingen person er sin egen forfader (kredsløb i slægtsgrenen) | Fejl |
| SEM-004 | Fødselsdato ligger før dødsdato | Fejl |
| SEM-005 | Forælders alder ved barnets fødsel er rimelig (mor under 15 eller over 50, far under 15 eller over 70 giver advarsel) | Advarsel |
| SEM-006 | Barn født efter mors død, eller mere end ni måneder efter fars død | Fejl |
| SEM-007 | Vielse ligger efter fødsel og før død for begge ægtefæller | Advarsel |
| SEM-008 | Personen indgår i mindst én familie som barn eller ægtefælle | Advarsel |
| SEM-009 | Familie har mindst to medlemmer (ægtefælle og/eller barn) | Advarsel |
| SEM-010 | Samme person er ikke både `HUSB` og `WIFE` i samme familie | Fejl |
| SEM-011 | `HUSB` har køn M og `WIFE` har køn F (advarsel, ikke fejl; hav forståelse for moderne familier) | Tip |
| SEM-012 | Mulige dubletter: samme navn og fødselsår (ca.) i flere poster | Tip |
| SEM-013 | Ubrugte kildeposter (`SOUR`-post, der ingen steder henvises til) | Tip |
| SEM-014 | Person med flere `FAMC` har `PEDI` (adoption, fosterbarn m.m.) angivet | Tip |
| SEM-015 | Alder over 110 år uden dødsdato ses som sandsynligt død, men ikke registreret | Tip |

## 7. Rådgiveren

Mål: en ensartet måde at gemme kildedata på. Rådgiveren *finder grupper* af poster, hvor det samme sandsynligvis er kodet på flere måder, viser tal pr. variant og anbefaler **den mest brugte variant som udgangspunkt**. Brugeren kan vælge en anden.

| ID | Observation |
|---|---|
| RÅD-001 | Folketælling: `CENS`, `RESI` med kilde "Folketælling", `EVEN` med `TYPE` Folketælling |
| RÅD-002 | Dåb: `CHR` og `BAPM` begge brugt til kirkebogsdåb |
| RÅD-003 | Begravelse: `BURI` på nogle, mens andre kun har en `NOTE` eller `DEAT`-tekst om begravelse |
| RÅD-004 | Steder: forskellige stavemåder af samme sted (København/Kjøbenhavn), og forskellig stedshierarki (sogn, herred, amt) |
| RÅD-005 | Usikre datoer: `ABT`, "ca.", "?" og `EST` blandet |
| RÅD-006 | Kilder: fritekst i `NOTE` i stedet for `SOUR`-post |
| RÅD-007 | `EVEN` med `TYPE`, hvor der findes et standardtag (fx konfirmation `CONF`) |
| RÅD-008 | Erhverv: `OCCU` blandet med fritekst i `NOTE` |
| RÅD-009 | Navne: efternavn i `/…/` brugt uens, `GIVN`/`SURN` kun på nogle |
| RÅD-010 | Kildehenvisninger: `PAGE`-detalje brugt uens (nogle har, andre mangler) |

**Strenghed** (værktøjslinjens vælger): *Mild* viser kun grupper over 20 poster. *Normal* viser grupper over 5. *Pedantisk* viser alle uensartetheder.

Pr. fund vises: lærer-bemærkning med konkret eksempel fra filen, tag-fordeling (antal og procent), anbefaling og berørte poster. Brugeren kan **gemme en huskeliste** (Markdown eller CSV) til at rette i slægtsprogrammet.

## 8. Fuldstændighedsscore (0–100 % pr. person)

Hver kategori har en vægt. Kategorier, der ikke er relevante for personen, tages ud af nævneren, så de ikke straffer.

| Kategori | Vægt | Fuld score når… |
|---|---|---|
| Navn og køn | 10 | Fornavn, efternavn og køn findes |
| Fødsel | 15 | Dato og sted findes |
| Død og begravelse | 10 | Dødsdato, dødssted, begravelse. Gælder ikke personer, der kan være i live |
| Forældre | 10 | Tilknyttet en familie som barn med begge forældre |
| Ægteskab og børn | 10 | Vielse (dato og sted) og børn, hvis det er kendt |
| Kilder | 20 | Andel af personens oplysninger, der har `SOUR` (kun *citerede* oplysninger tæller; kvalitet `QUAY` kan løfte scoren) |
| Folketælling | 10 | Fundet i de folketællinger, personen var i live til (DK: 1787, 1801, 1834, 1840, 1845, 1850, 1855, 1860, 1870, 1880, 1890, 1901, 1906, 1911, 1916, 1921, 1925, 1930, 1940) |
| Medier | 5 | Mindst ét billede eller dokument (`OBJE`) |
| Skifte og testamente | 5 | Skifteoplysning findes (`PROB`/`WILL`). Gælder kun døde |
| Militær | 5 | Lægdsrulle/session (`EVEN`/`MILT`). Gælder kun mænd født ca. 1800–1920 |

Kategoriens status vises som **Komplet / Delvist / Mangler** (aldrig kun farve). Brugeren kan slå kategorier til og fra i sidebjælken, og scoren beregnes straks igen. Oversigten viser gennemsnit, personer under 50 %, personer uden kilder og uden medier.

## 9. Skærme (se designet)

Tre faner i en Mac-vinduesramme: **Validering**, **Rådgiver**, **Fuldstændighed**. Hver fane har sidebjælke (filter), hovedliste og inspektør til højre. Værktøjslinjen har *Åbn…*, *Valider igen*, fanevælger, mærket *Skrivebeskyttet*, sprogvælger DA/EN og *Eksportér rapport…*. Statuslinjen viser filnavn, antal linjer, tegnsæt og GEDCOM-version, og at filen aldrig ændres.

- **Validering:** nøgletal (personer, familier, fejl, advarsler), tabel (alvor, kontrol, linje, besked, post), og inspektør med regel, forklaring, filens linjer omkring fundet (den fejlbehæftede fremhævet) og "Sådan retter du". Knapper: *Vis i filen*, *Kopiér reference*.
- **Rådgiver:** lærerens samlede bemærkning, liste over fund med tag-fordeling, og inspektør med anbefaling, eksempler og *Gem som huskeliste*.
- **Fuldstændighed:** nøgletal, personliste med scorebjælke og hvad der mangler, og inspektør med kategoriernes status.
- **Tilgængelighed:** rigtige knapper og felter, fuld tastaturbetjening, kontrast mindst 4,5:1, status altid med tekst.

## 10. Eksport

- **Rapport:** Markdown og JSON med alle fund (regel-ID, alvor, linje, xref, besked).
- **Huskeliste:** CSV eller Markdown, sorteret pr. person, til brug i slægtsprogrammet.

## 11. Testdata og accept

Lav `testdata/fejl.ged` (lille fil med mindst ét fund pr. regel i afsnit 5–7) og `testdata/ren.ged` (ingen fund). Accept for hvert trin:

1. **Kerne:** alle regler har mindst én test, der finder fejlen, og én, der ikke giver falsk alarm. `ren.ged` giver nul fejl.
2. **Store filer:** 100.000 personer valideres på under 10 sekunder.
3. **Skrivebeskyttelse:** en test bekræfter, at filens bytes er uændrede efter kørsel.
4. **UI:** alle tre faner kan åbnes, og sprogskift virker uden genstart.

## 12. Leveringsrækkefølge

1. Parser og datamodel (`Core`), derefter syntaksregler SYN-001 til SYN-011.
2. Semantiske regler SEM-001 til SEM-015.
3. Fuldstændighedsscore.
4. Rådgiver RÅD-001 til RÅD-010.
5. Eksport (rapport og huskeliste).
6. UI: Validering, derefter Fuldstændighed og Rådgiver, til sidst sprogskift.

Spørg mig, hvis noget er uklart, før du gætter. Vælg hellere den simple løsning.
