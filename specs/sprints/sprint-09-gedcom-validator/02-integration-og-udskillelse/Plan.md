# GEDCOM-kontrol i SlægtsAssistenten og selvstændig udgivelse

SlægtsAssistenten får **Fil → Kontrollér GEDCOM…**, som åbner de tre eksisterende faner i et ikke-modalt vindue. GEDCOM Checker kan fortsat installeres og bruges alene. Det nye GitHub-repository bliver hjemsted for analysemotoren, de fælles skærmbilleder og den selvstændige app.

## 1. Udskil GEDCOM Checker og bevar historikken

- Fastlæg et referencepunkt i SlægtsAssistentens Git-historik. Kør GEDCOM Checkers tests og byg den selvstændige app, så migrationsændringer kan sammenlignes med en kendt version.
- Udtræk historikken for `GedcomChecker/` til et separat repository, eksempelvis med `git subtree split --prefix=GedcomChecker`. Arbejd ud fra en separat klon, og behold SlægtsAssistentens eksisterende Git-historik. Kontrollér både den udtrukne historik og de filer, der ender i det nye repository, før det publiceres.
- Brug `steentj/GedcomChecker` som foreslået placering. Afklar synlighed før publicering. Tilføj egne bygge- og testinstruktioner, SDK-konfiguration, `.gitignore`, MIT-licens med eksisterende ophavsangivelse og tredjepartslicenser. Flyt relevante specifikationer og ret relative dokumentationslinks. Kontrollér rettighederne til billeder og standardmateriale, og brug henvisninger hvor materialet ikke skal følge med. Brug syntetiske GEDCOM-filer til test og CI.
- Opret selvstændig CI, og verificér, at den eksisterende macOS-pakke og Windows x64-version kan bygges fra en ren klon af det nye repository. Bevar appens identitet, menuer, genveje og danske og engelske lokalisering.

## 2. Gør motor og arbejdsflade til fælles biblioteker

- Pak `GedcomChecker.Core` med `Validator`, regler, profiler, analysetyper, tekster og rapportskrivere. Bevar den rå læsning af filens bytes, så linjenumre, tegnsæt og fejl overlever analysen. SlægtsAssistentens importparser har sin egen opgave og bruges fortsat til slægtsdata og biografier.
- Udskil et Avalonia-bibliotek, eksempelvis `GedcomChecker.Presentation`, med `WorkspaceViewModel`, de tre faner og arbejdsfladens fælles ressourcer. Gør arbejdsfladen til en genbrugelig visning, og udnyt den eksisterende `IWorkspaceFiles` til filvælger, udklipsholder og visning af rå fil. Hver app ejer sit vindue og sine menuer. Placér de fælles Avalonia-ressourcer lokalt på arbejdsfladen, så begge apps kan indlæse dem uden globale stilkonflikter.
- Sammenlign de to appers Avalonia-afhængigheder. Projektfilerne angiver i dag henholdsvis 12.1.5 i Checker og 12.1.0 i SlægtsAssistenten. Samordn versionerne, og verificér SlægtsAssistentens editor og forhåndsvisning, der også bruger Avalonia-udvidelser.
- Byg begge NuGet-pakker fra samme tag i det nye repository. Anbefal en offentligt læsbar pakkekilde, hvis synligheden tillader det. Hvis pakkerne skal være private, verificér adgang til pakkekilden på udviklingsmaskiner og i CI før integrationen flettes. Fastlås pakkeversion og låsefiler i SlægtsAssistenten. Pakkerne følger med den installerede app.

## 3. Tilføj kontrollen i SlægtsAssistenten

- Kobl menupunktet til en kommando i `MainWindowViewModel` og en vinduestjeneste registreret i `App.axaml.cs`, efter mønsteret fra GEDCOM-hjælpen. Vis arbejdsfladen på dansk i et ikke-modalt vindue, og genbrug den fælles visning. Hold Avalonia-typer i visningerne og vinduestjenesten.
- Brug `SelectedGedcomFilePath` som forslag til den aktive originalfil. Vis filnavnet og giv valget mellem **Kontrollér aktiv fil** og **Vælg en anden fil…**. Hvis originalen er flyttet, slettet eller utilgængelig, forklar det og tilbyd filvalg. Vis, at kontrollen bruger filens aktuelle indhold på disken, som kan være nyere end den seneste import.
- Kør analysen efter brugerens valg med status og mulighed for annullering. Kassér sene resultater, hvis brugeren skifter fil, genstarter analysen eller lukker vinduet. Brug de eksisterende faner, eksportformater og skrivebeskyttede linjevisning.
- Behold **Fil → Indlæs GEDCOM…** som den almindelige import. Brugeren kan kontrollere en fil, før den importeres, også hvis den indeholder fejl. Fund bliver i kontrolvinduet og indgår ikke som stopbetingelser i importen. Det første trin kræver ingen automatisk kontrol ved import.

## 4. Udgiv, skift afhængighed og ryd op

- Udgiv først Checker-appen og de to pakker. Kontrollér derefter SlægtsAssistenten med pakkereferencer fra en ren klon og med de almindelige distributionsbygninger. Afprøv begge installerede apps efter [valideringsplanen](Validation.md).
- Fjern først den indlejrede `GedcomChecker/` fra SlægtsAssistenten, når den selvstændige udgivelse er tilgængelig, og SlægtsAssistenten kan gendanne, bygge og køre med de udgivne pakker. Opdatér henvisningerne til det nye repository. Hold ændringer for pakkeforbrug og oprydning i særskilte commits, så integrationen kan rulles tilbage uafhængigt af Checker-udgivelsen.

Den eksisterende [specifikation for den selvstændige app](../01-selvstaendig-validator/Requirements.md) er grundlaget for at vurdere, om funktionaliteten er bevaret.

## Åbn en person fra kontrollen

Tilbyd en valgfri værtsintegration i den fælles arbejdsflade. Send den analyserede filsti og id’et fra den valgte personpost til SlægtsAssistenten. Genbrug editorens navigation, så allerede åbne biografier beholder ugemte ændringer.
