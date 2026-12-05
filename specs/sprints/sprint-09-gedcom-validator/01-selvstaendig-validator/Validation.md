# Validering af leverancen

- Kør xUnit-tests for fund og kontroltilfælde for hver regel, scorer, eksport og uændrede filbytes.
- Verificér at `ren.ged` er fri for fund, og at `fejl.ged` dækker alle regler.
- Mål analyse af en syntetisk fil med 100.000 personer i Release mod grænsen på ti sekunder.
- Åbn macOS-appen med testdata, afprøv alle tre faner, DA/EN, filkontekst og eksport. Kontrollér tekstkontrast og tastaturnavigation.

## Resultat den 29. november 2026

- Alle 53 tests bestod i Release. `fejl.ged` gav fund for alle 36 regel-id'er, og `ren.ged` gav ingen fund. Testene viste også, at originalens bytes er uændrede, og at eksport afviser en eksisterende destination.
- Læsning og analyse af 100.000 personer og 50.000 familier fra disk tog 1,91 sekunder på udviklingsmaskinens Apple Silicon.
- Avalonia-testen skiftede faner og sprog i samme vindue, bevarede valgt strenghed, opdaterede scoren og eksporterede JSON gennem rapportmenuen med en testadapter til fildialogen. Alle tre faner blev gennemgået visuelt fra Avalonia-renderingerne. De målte primære tekstpar havde et kontrastforhold på mindst 6,38:1.
- Den selvstændige macOS-pakke blev åbnet med fejlfilen. macOS' tilgængelighedsgrænseflade kunne åbne alle tre faner, skifte til engelsk og åbne den skrivebeskyttede filvisning.
- Windows x64 kunne publiceres som en selvstændig eksekverbar fil. Kørsel af Windows-versionen afventer en Windows-maskine.

## Kontrol af menulinjen

Kontrollér appnavn, Fil-menu, Cmd+O og hjælpevinduet i den byggede macOS-pakke. Kontrollér, at DA/EN opdaterer menuen og et åbent hjælpevindue.

Den opdaterede macOS-pakke blev kontrolleret gennem den native menulinje. Appnavnet var **GedCom Validator**, og **Fil → Åben GedCom…** og Cmd+O åbnede filvælgeren. **Hjælp → Introduktion** åbnede hjælpevinduet med menuerne tilgængelige, og sprogskift til engelsk ændrede menuerne til **File** og **Help**. Alle 54 tests bestod i Release.

## Kontrol af automatisk versionsvalg

Kontrollér korrekt profil for 5.5, 5.5.1 og 7.0, herunder et deklareret rettelsesnummer. Kontrollér tilbagefald ved manglende eller ukendt deklaration og sammenhængen mellem automatisk valg, manuelt valg og genvalidering.

Alle 62 tests bestod i Release. Den byggede macOS-app valgte 7.0 i versionsvælgeren ved åbning af en fil med `2 VERS 7.0.18`. Vinduestesten bekræftede også, at filens fulde version vises i statuslinjen, og at en manuel profil gælder ved genvalidering.

## Kontrol af grupperede fund

Brug syntetiske data med mange identiske fund samt afvigende fund under samme regel. Kontrollér sammenfoldning ved åbning, antal, udfoldning med mus og tastatur, valg af den enkelte post, sammenfoldning og sprogskift.

Alle 63 tests bestod i Release. Vinduestesten udfoldede 1.826 ens syntaksfund med musen, valgte en enkelt post og kontrollerede dens linjekontekst. Den kontrollerede filter- og sprogskift, sammenfoldning med Enter og JSON-eksport med alle forekomster. macOS-pakken blev bygget og signaturen verificeret.

## Henvisninger til GEDCOM-standarden

Kontrollér henvisninger for 5.5, 5.5.1 og 7.0, herunder regelvarianter med forskellige sider. Kontrollér, at egne datakontroller får en forklaring, og at henvisningen vises i inspektøren og begge rapportformater.

## Regressionstest af filåbning på macOS

Byg macOS-pakken og åbn `fejl.ged` og `ren.ged` via Cmd+O med et aktivt tilgængelighedsværktøj. Genvalidér med Cmd+R, og skift kontrolprofil. Vinduet skal blive åbent, og statuslinjen skal vise den aktuelle fil og kontrolprofil. Prøven dækker overgangen fra statusbeskeden om indlæsning til tom statustekst, som medførte et nedbrud i Avalonia 12.1.0.

Med Avalonia 12.1.5 viste den nybyggede macOS-pakke 22 fejl for `fejl.ged` og nul fejl for `ren.ged`. Genvalidering, skift til kontrolprofil 7.0 og åbning af den skrivebeskyttede filvisning virkede med macOS' tilgængelighedsgrænseflade aktiv. Alle 68 automatiske tests bestod i Release.

## Rettelser efter GUI-gennemgangen

Kontrollér DA/EN ved 1000 × 650, begge temaer, kompakte fundrækker, gruppeudfoldning, filtertal og navne, tomtilstande, genveje og begge eksportomfang. Kontrollér navnekollision og genforsøg uden overskrivning. Gentag filåbning, genvalidering og profilskift i macOS-pakken og afprøv VoiceOver og Windows Narrator, når de er tilgængelige.

Alle 70 tests bestod i Release. Vinduestestene kontrollerede minimumsstørrelsen, tastaturbetjening af skillelinjen, søgefeltets fokus efter rydning, filtertal og fulde tilgængelighedsnavne. Eksporttesten bekræftede, at det eksisterende indhold bevares, og at et genforsøg gemmer de oprindeligt viste rådgivergrupper med brugerens valg. De målte tekstpar i appens egne farver havde mindst 6,05:1 i lyst tema og 6,65:1 i mørkt tema.

Den signerede macOS-pakke åbnede begge prøvefiler med Cmd+O. Genvalidering, faneskift fra personsøgningen, valg af kontrolprofil 7.0, kopiering af reference, skrivebeskyttet filvisning og JSON-eksport virkede. Tilgængelighedstræet viste status, valgte filtre og deres lokaliserede navne. Der kom ingen ny nedbrudsrapport under prøven.

Windows x64 blev publiceret på macOS. Kørsel på Windows, Windows’ kontrasttema og oplæsning med VoiceOver og Narrator afventer kontrol.

## Kontrol den 5. december 2026

- Alle 72 tests bestod i Release efter gendannelse med låst pakkeopløsning. To nye regressionstests bekræfter, at automatisk profilvalg og visning bruger samme versionsdeklaration ved gentagne `HEAD`-poster, og at et `VERS` på forkert niveau udløser en diagnose og tilbagefald til 5.5.1.
- Ydelsesprøven læste og analyserede 100.000 personer og 50.000 familier på 1,86 sekunder på udviklingsmaskinens Apple Silicon.
- Den lokalt signerede macOS-pakke bestod signaturkontrollen. Med en aktiv skærm bekræftede macOS' tilgængelighedsgrænseflade filåbning med Cmd+O for `fejl.ged` og `ren.ged`, genvalidering med Cmd+R og skift mellem alle tre faner med Cmd+1–3. Opstart uden en aktiv skærm ramte en kendt Avalonia-fejl i gengivelsen. [Avalonia-fejlrapport](https://github.com/AvaloniaUI/Avalonia/issues/18895)
- Windows x64 blev bygget som en selvstændig `.exe` på macOS. Kørsel på Windows, Windows’ kontrasttema og oplæsning med VoiceOver og Narrator er fortsat uprøvet.
