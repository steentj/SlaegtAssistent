# GUI-gennemgang af GEDCOMChecker

Udgivelsesvurdering: Filåbning på macOS er en blokering. Den eksisterende macOS-pakke lukkede ved åbning af fejl.ged, og en ny pakke bygget fra den aktuelle kode lukkede ved åbning af ren.ged. Nedbrudsrapporterne peger på Avalonia Natives opdatering af en tilgængelighedsregion. Alle 68 automatiske tests bestod, så den native filåbning skal med i udgivelseskontrollen. Når filåbningen er stabil, vil tydeligere filtertilstande og mere plads til fundbeskeder give den største forbedring. Rådgiverens uklare søjler og eksportens placering kan derefter forenkles.

> Nedbruddet ved filåbning på macOS er rettet. Jeg opdaterede GEDCOMChecker til Avalonia 12.1.5, som retter nedbruddet, når en statusbesked i en tilgængelighedsregion ryddes. Avalonias rettelse

## Omfang og evidens

Helhedsgennemgang af det selvstændige GEDCOMChecker i GedcomChecker/. Målgruppen er slægtsforskere, der vil kontrollere en eksportfil lokalt. Jeg prioriterede opgaverne ud fra kravspecifikationen og README: 1) åbn og kontrollér en fil, 2) find og forstå et fund, 3) sammenlign registreringsvarianter, 4) find dokumentationshuller for en person og 5) gem en rapport eller huskeliste. Appen bruger C#, .NET 10 og Avalonia 12.1 med Fluent Compact. Den understøtter dansk og engelsk og er dokumenteret til macOS og Windows. Hovedvinduet har standardstørrelsen 1260 × 790 og minimum 1000 × 650 logiske enheder. Kravspecifikation · GEDCOMChecker README

Jeg så tomtilstanden og afprøvede den native filvælger med Cmd+O på macOS. Efter nedbruddet gennemgik jeg de faktiske Avalonia-renderinger fra testsuiten: alle tre faner, engelsk Validering, Introduktion og en udfoldet gruppe med 1.826 forekomster. Testene verificerede også Enter på en fundgruppe, valg af filkontekst via testadapter og JSON-eksport. Ved gennemgangen brugte jeg Apples retningslinjer for menuer, tilgængelighed, status og udseende. Native filvisning, gennemgående tastaturrækkefølge, VoiceOver-oplæsning, vinduesyderpunkter, høj DPI og Windows-kørsel blev ikke verificeret. Ingen projektfiler blev ændret. Validering · Rådgiver · Fuldstændighed · Apple HIG – tilgængelighed

### Det fungerer allerede godt

- Åbn → vælg fil → se resultat er et kort forløb i testvinduet. Versionsprofilen vælges automatisk, så der er ingen indstillinger, man skal forstå på forhånd.
- Validering samler regel, standardhenvisning, fremhævet linje og rettevejledning om det valgte fund. Et enkeltfund kræver ét valg før Vis i filen. Et gentaget fund kræver desuden udfoldning og valg af forekomst. Det er en rimelig pris for at holde tusindvis af gentagelser samlet.
- Fuldstændighed lader brugeren søge og inspicere personer i samme vindue. Kategoriernes status står med ord, og den valgte persons score opdateres, når en kategori ændres.
- Introduktion er et særskilt hjælpevindue og forklarer, hvordan brugeren retter data i sit slægtsprogram. DA/EN virker i det åbne testvindue. Vinduestests · Introduktion

## Prioritering

| Nr. | Anbefaling | Alvor | Indsats | Sikkerhed |
|---|---|---|---|---|
| 1 | Stabiliser filåbning og statusopdatering på macOS | Blokerende | M | Høj |
| 2 | Vis klart, hvorfor en liste er tom | Høj | M | Høj |
| 3 | Saml styringen af, hvilke fund der vises | Høj | S | Høj |
| 4 | Giv fundbeskeder mere plads | Høj | M | Middel |
| 5 | Hold gruppe- og linjevisning adskilt i fundinspektøren | Mindre | S | Høj |
| 6 | Fjern den uforklarede søjle fra rådgiverlisten | Mindre | S | Høj |
| 7 | Giv filterrækker læsbare navne i tilgængelighedstræet | Høj | S | Høj |
| 8 | Gør eksportens omfang og fejl tydelige | Høj | M | Høj |
| 9 | Gør genvalidering, eksport og hjælp synlige i menuerne | Mindre | M | Høj |
| 10 | Følg systemets lyse og mørke udseende | Mindre | M | Høj |

## Anbefalinger og implementeringsguider

Alle opgaver kan udføres med de eksisterende afhængigheder. Kør dotnet build GedcomChecker.sln og dotnet test -c Release fra GedcomChecker/ efter hver opgave. Brug ./scripts/byg-macos.sh til native kontrol af den færdige pakke. Gennemfør de native prøver efter rettelse 1. Brug begge sprog og behold skrivebeskyttelse, lokale filer og eksportens beskyttelse mod overskrivning.

### 1. Stabiliser filåbning og statusopdatering på macOS

Observeret. To åbninger af fejl.ged i den eksisterende pakke og én åbning af ren.ged i den nybyggede pakke endte med SIGABRT. Alle tre rapporter indeholder AvnAccessibilityElement raiseLiveRegionChanged lige efter en Objective-C-undtagelse under opbygning af en NSDictionary. De to TextBlock-elementer for Status og StatusNote bruger begge AutomationProperties.LiveSetting="Polite". Det er det første sted at isolere fejlen. Den konkrete udløsende binding eller tekstværdi er endnu ubekræftet. MainWindow.axaml · Apple HIG – tilgængelighed

1. Brug Status, StatusNote, SetStatus og LoadAsync i WorkspaceViewModel.cs til at kortlægge rækkefølgen ved start, gennemført analyse og læsefejl. Isolér hver af de to live-regioner individuelt i den native pakke og kontrollér overgangen til tom StatusNote.
2. Adskil de synlige filmetadata fra tilgængelighedsannonceringen. Giv analyse og eksport ét tydeligt statusområde med læsbar tekst. Brug kun automatisk annoncering via en mekanisme, der er verificeret på macOS. Sørg for, at synlige statusbeskeder er tilgængelige i tilgængelighedstræet under hele forløbet.
3. Vis Analyserer fil… / Analyzing file… ved langsom indlæsning med en ubestemt indikator. Behold filmetadata for det seneste gennemførte resultat, indtil nye resultater er klar.

Godkendelse. Åbn begge prøvefiler via Cmd+O med og uden VoiceOver. Genvalidér, skift kontrolprofil, kopiér en reference, og afprøv læsefejl samt eksport. Vinduet bliver åbent, resultaterne svarer til den viste fil, og status kan læses uden at flytte fokus. Ingen ny nedbrudsrapport. WorkspaceViewModel.cs · Apple HIG – fremdrift

### 2. Vis klart, hvorfor en liste er tom

Observeret ved opstart. Udledt for filtrerede og fejlfrie filer. Det native startvindue viser samtidig stregværdier, aktive filtre og en opfordring til at vælge et fund. Når en fil er indlæst, vælger FindingPrompt, AdvicePrompt og PeoplePrompt hver én besked til alle tomme resultater. En fil uden valideringsfund får derfor »Ingen fund matcher filtrene.« Visningen bør forklare årsagen og give brugeren én passende næste handling. Tomtilstandens bindinger · Valideringens resultatvisning

1. Vis før første indlæsning en enkel fælles starttilstand i MainWindow.axaml med Åbn GEDCOM-fil… / Open GEDCOM File… bundet til OpenCommand. Flyt visuelt fokus til denne handling og vis de tre arbejdsområder, når HasAnalysis bliver sand.
2. Lad Validering skelne mellem Ingen valideringsfund / No validation findings og Ingen fund matcher filtrene / No findings match the filters. Giv kun den filtrerede tilstand handlingen Nulstil filtre / Clear Filters.
3. Gør det samme i AdvisorView.axaml og CompletenessView.axaml. Hvis rådgivergrupper findes ved en lavere tærskel, giv Vis alle observationer / Show All Observations via den eksisterende strenghedsvælger. Ved en personsøgning uden træffere skal Ryd søgning / Clear Search tømme Search og føre fokus tilbage til søgefeltet.

Godkendelse. Første start viser én fremtrædende filhandling. ren.ged giver en positiv afslutning i Validering. Et filter uden træffere eller en umulig personsøgning har en handling, der virker med tastatur og bevarer den åbne fil. Kontrollér DA og EN ved minimumsstørrelsen.

### 3. Saml styringen af, hvilke fund der vises

Observeret, med konsekvens verificeret i koden. Validering viser »Advarsler« og »Vis advarsler« samtidig. Filtertallene beregnes uafhængigt af flere af visningsfiltrene. Man kan derfor vælge Advarsler 10 og få en tom liste, hvis afkrydsningen er slået fra. En bruger skal kunne stole på tallet ved det filter, de vælger. ValidationView.axaml · FilterFindings

1. Lad alvorlighedslisten styre synligheden af advarsler, og fjern det overlappende valg WarningsEnabled fra visningen og filterkæden. Behold den direkte adgang til Alle fund, Fejl, Advarsler og Tip.
2. Beregn hvert filtertals antal under betingelserne fra de øvrige filtergrupper. Del betingelserne med FilterFindings, så den viste liste og tallene anvender samme grundlag. Bevar optælling pr. forekomst.
3. Lad oversigtskort og rapport bruge hele analysen som hidtil. Giv kortene en læsbar betegnelse for deres omfang, eksempelvis Hele filen / Entire File.

Godkendelse. Med fejl.ged giver Advarsler de forekomster, som filtertallet lover, også efter skift mellem syntaks og semantik. En foldet række tæller som sine underliggende fund. JSON-eksporten omfatter stadig hele analysen.

### 4. Giv fundbeskeder mere plads

Observeret ved standardstørrelsen. Risiko ved minimumsstørrelsen er udledt. Den engelske rendering afkorter flere beskeder allerede ved 1260 enheder. Ved 1000 optager de faste sidekolonner 478 enheder, og resten skal rumme seks tabelkolonner. Brugeren skal kunne skimme fundene uden først at åbne hver række. Engelsk Validering · Kolonnedefinitioner

1. Gør inspektørkolonnen justerbar med GridSplitter. Start med den nuværende bredde på 300 og et minimum på 240. Giv en tastaturbetjent Vis detaljer / Show Details-handling, der også frigiver kolonnens plads, når den lukkes.
2. Ved smal resultatliste flyttes post-id til en sekundær linje i rækken, og beskedfeltet må bruge op til to linjer. Opdatér tabelhoved og rækker samlet, så alle kolonner fortsat flugter.
3. Behold FindingList, virtualisering, gruppeknapper og fulde tilgængelighedsnavne. Gendan seneste kolonnebredde, når detaljerne åbnes igen i samme session.

Godkendelse. Ved 1000 × 650 kan en dansk og en engelsk fejlbesked læses sammen med linjenummeret. Komplet tekst og post-id kan nås med tastatur. Afprøv også det store datasæt med udfoldet gruppe og kontrollér, at rulning stadig er responsiv.

### 5. Hold gruppe- og linjevisning adskilt i fundinspektøren

Observeret. Når en gruppe er valgt, viser den engelske rendering beskeden om at vælge en forekomst og samtidig »Lines in the file« over en tom ramme. Det ligner en besked, hvis kildekontekst mangler. Gruppe valgt · Inspektørens bindinger

1. Giv hele linjekontekstblokken en eksplicit boolesk binding fra WorkspaceViewModel, der kun er sand, når den valgte forekomst faktisk har en linje. Opdatér den sammen med SelectedFindingEntry.
2. Behold ved gruppevalg regelforklaring og rettevejledning. Vis Vælg en forekomst for at se linjen i filen / Select an Occurrence to See Its Line in the File gennem den eksisterende ChooseFindingOccurrence-ressource.
3. Brug samme linjetilstand til Vis i filen / Show in File. Behold kopiérbar reference for enkeltfund, hvor kommandoen har gyldige data.

Godkendelse. Vælg en gruppe, en forekomst med linje og et fund uden linje. Kun den anden tilstand viser kontekstkort og aktiv filhandling. Udfold og sammenfold med Enter, og kontrollér begge sprog.

### 6. Fjern den uforklarede søjle fra rådgiverlisten

Observeret. To rækker med teksten »2 poster« har forskellige søjlelængder. Søjlen måler den hyppigste variants andel af variantforekomster, mens teksten viser antal forskellige berørte poster. Betydningen fremgår først indirekte af inspektøren. Rådgiver · AdvisorView.axaml · AdviceRow

1. Fjern ProgressBar bundet til AdviceRow.Share fra hovedlisten. Behold besked, variantresumé og det eksisterende lokaliserede antal.
2. Lad tekstkolonnen fylde resten af rækken, og lad antal-kolonnen tilpasse sig indholdet. Behold andele med procent og variantnavn under Brugte varianter / Used Variants i inspektøren.
3. Brug den frigjorte plads til hele variantresuméet, hvor bredden tillader det. Genbrug de eksisterende række- og tekststile.

Godkendelse. Brug fejl.ged med Pedantisk. Rækken kan skimmes for emne og berørte poster. Valg af række viser stadig den præcise fordeling, også når samme post har flere forekomster.

### 7. Giv filterrækker læsbare navne i tilgængelighedstræet

Observeret på macOS. Filterrækkerne hedder GedcomChecker.App.ViewModels.FilterRow i det native tilgængelighedstræ. Den synlige etiket og tallet ligger som separate underelementer. VoiceOver-oplæsningen blev ikke afprøvet. Valideringens fundrækker har allerede en eksplicit navngivning, der kan genbruges som mønster. Filtertemplate · Navngivning af fundrækker

1. Giv FilterRow i Rows.cs et lokaliseret AccessibleLabel med etiket og antal, eksempelvis Advarsler, 10 fund / Warnings, 10 findings. Brug henholdsvis observationer og personer for de øvrige faner. Udelad antallet, når det ikke er tilgængeligt.
2. Bind AutomationProperties.Name på ListBoxItem for filterlisterne i de tre visninger. Behold standardkontrollens rolle og valgtilstand samt det synlige fokus.
3. Sørg for, at sprogskift og ændrede optællinger opdaterer navnet på eksisterende rækker.

Godkendelse. På macOS viser hver filterrække et menneskeligt navn og korrekt valgtilstand. Afprøv Tab, piletaster og VoiceOver. Gentag med Narrator på Windows, når en maskine er tilgængelig. Apple HIG – tilgængelighed

### 8. Gør eksportens omfang og fejl tydelige

Udledt. Rapporten eksporterer hele analysen, mens huskelisten bruger de viste rådgivergrupper. Huskelisteknappen står i inspektøren for én valgt gruppe, hvilket får handlingen til at fremstå mere lokal, end den er. En afvist destination ender desuden i den samme statusbesked som andre skrivefejl. Rådgiverens eksportknap · ExportAsync

1. Flyt huskelisteknappen til rådgiverlistens handlingsområde. Brug Gem viste observationer… / Save Shown Observations… og behold Markdown og CSV i den eksisterende menu. Behold Kopiér poster / Copy Records ved den valgte gruppes detaljer.
2. Gør den globale handling entydig med Eksportér alle valideringsfund… / Export All Validation Findings…. Brug samme ordlyd i værktøjslinje og menuer. Hvis den lange tekst presser værktøjslinjen, giv fuld forklaring i menuen og i knappens tilgængelige navn.
3. Gør gemmefejlen synlig ved eksporthandlingen eller i det fælles statusområde fra punkt 1. Skeln sikkert mellem en optaget destination og øvrige skrivefejl via ReportWriter.SaveNewAsync. Tilbyd Vælg et nyt navn / Choose a New Name ved navnekollision. Behold den eksisterende atomiske beskyttelse mod overskrivning.

Godkendelse. Eksportér rapporten med et aktivt filter og kontrollér, at den stadig indeholder alle fund. Gem derefter en filtreret huskeliste og kontrollér, at dens rækker og anbefalinger svarer til den viste liste. Eksport til et optaget navn giver en synlig vej til at prøve igen, og den eksisterende fil beholder sit indhold. ReportWriter.cs

### 9. Gør genvalidering, eksport og hjælp synlige i menuerne

Udledt fra menuregistreringen. MainWindow registrerer Åbn under Fil og Introduktion under Hjælp. Cmd+R er bundet direkte til knappen, og Alt+1–3 står kun i vinduets tastaturbindinger. Windows har en eksplicit Ctrl+O-binding, men ingen deklareret vinduesmenu, der gør Introduktion synlig. MainWindow.axaml.cs · Apple HIG – menuer

1. Tilføj Valider igen / Validate Again og rapportformaterne under Fil / File på macOS. Bind til RecheckCommand, ExportMarkdownCommand og ExportJsonCommand. Vis Cmd+R i menuen og sørg for, at der kun er én aktiv registrering af genvejen.
2. Gør de tre eksisterende visningskommandoer synlige under Vis / View med markering af aktiv fane. Registrér Cmd+1–3 på macOS og Ctrl+1–3 på Windows, og prøv dem med fokus i personsøgningen.
3. Brug en Avalonia-vinduesmenu til de samme handlinger og Hjælp → Introduktion / Help → Introduction på Windows. Genbrug ShowIntroduction og de eksisterende kommandoers CanExecute.

Godkendelse. Åbn, genvalidér, skift fane, start en eksport og åbn Introduktion via menu og tastatur. Utilgængelige handlinger er nedtonede. Sprogskift opdaterer både menuen og et åbent hjælpevindue.

### 10. Følg systemets lyse og mørke udseende

Udledt. App.axaml låser temaet til Light, og værktøjslinjens segmenter har faste baggrundsfarver. Det lyse tema bruger tydelige tekstetiketter ved alvorlighed og score. De egenskaber skal videreføres i mørkt tema og ved øget kontrast. App.axaml · Apple HIG – mørkt udseende

1. Sæt systemstyret udseende i App.axaml. Giv Paper, Ink, Muted, Chrome, Side, Line og statusfarverne varianter i ThemeDictionaries. Bind de visuelle ressourcer dynamisk.
2. Flyt de faste segmentbaggrunde i MainWindow.axaml og lærerfeltets kantfarve i App.axaml til semantiske ressourcer. Gennemgå farvepar for normal, valgt, fokuseret og deaktiveret tilstand.
3. Brug systemets fremhævelsesfarver, hvor Fluent-kontrollerne understøtter dem. Behold tekstetiketterne for fejl, advarsler og fuldstændighed. Mål mindst 4,5:1 for almindelig tekst efter den eksisterende kravspecifikation.

Godkendelse. Afprøv lys og mørk fremtoning i alle tre faner, Introduktion og filvisningen. Kontrollér valgt række, fokus, den fremhævede GEDCOM-linje og sekundær tekst ved minimumsstørrelse og høj DPI. Gentag på Windows med systemets kontrasttema.
