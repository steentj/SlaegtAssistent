# GEDCOM Validator

GEDCOM Validator er en selvstændig Avalonia-app til lokal kontrol af GEDCOM-filer på macOS og Windows. Løsningen indeholder et klassebibliotek med regler og eksport, en desktop-app og xUnit-tests. Den kan bygges uden SlægtsAssistent.

## Start

Kommandoerne køres fra mappen `GedcomChecker` med .NET 10 SDK.

```sh
dotnet restore
dotnet run --project src/GedcomChecker.App
```

Vælg **Åbn GEDCOM-fil…**. Brug **Cmd+O** på macOS eller **Ctrl+O** på Windows. Genvalidér fra **Fil → Valider igen** med **Cmd+R** eller **Ctrl+R**. Skift mellem fanerne fra **Vis** med **Cmd+1–3** eller **Ctrl+1–3**. **Hjælp → Introduktion** forklarer GEDCOM og guider dig gennem de tre faner. Appen starter på dansk og vælger kontrolprofilen fra filhovedets `HEAD → GEDC → VERS`. 7.0-versioner med et rettelsesnummer bruger 7.0-profilen. Hvis deklarationen mangler eller er ukendt, bruger appen 5.5.1. Du kan vælge en anden profil for den åbne fil under **GEDCOM-version**. **DA/EN** skifter sproget i det åbne vindue.

- **Validering** viser syntaks og semantik, linjekontekst, post-id og rettevejledning. Gentagne fund står i en gruppe med et antal. Fold gruppen ud med pilen eller Enter på den valgte gruppe, og vælg en forekomst. **Vis i filen** viser de rå linjer i en skrivebeskyttet visning. Brug **Vis detaljer** til at klappe inspektøren sammen, eller justér bredden med skillelinjen.
- **Rådgiver** viser fund efter emne og strenghed. Anbefalingen følger den mest brugte variant, og du kan vælge en anden. Ved et generisk hændelsestag uden en registreret standardvariant foreslår rådgiveren det tilsvarende standardtag. **Gem viste observationer…** gemmer en huskeliste i Markdown eller CSV med de valgte anbefalinger.
- **Fuldstændighed** viser en vægtet score og dokumentationshuller pr. person. Vælg, hvilke kategorier der indgår, for at beregne scoren igen. En person, som kan være i live, vurderes uden død og skifte. Ved kendt fødselsår og ukendt dødsår vurderes folketællinger frem til det aktuelle år, dog højst frem til personens 110. år.
- **Fil → Eksportér alle valideringsfund…** gemmer hele analysens fund i Markdown eller JSON. Rapport og huskeliste gemmes som nye filer. Brug **Vælg et nyt navn** i statuslinjen, hvis destinationen allerede findes.

Prøv appen med `tests/GedcomChecker.Tests/testdata/fejl.ged`. Vælg **Pedantisk** i rådgiveren for at se de små grupper i prøvefilen. `ren.ged` giver ingen fund.

## Byg en app-pakke

På macOS giver følgende kommando en lokalt signeret pakke med .NET-runtime i `bin/GedcomChecker.app`. Åbn pakken fra Finder eller kør den anden kommando.

```sh
./scripts/byg-macos.sh
open bin/GedcomChecker.app
```

For en 64-bit Windows-pc kan appen publiceres med:

```sh
dotnet publish src/GedcomChecker.App -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded -o bin/windows
```

Kør `GedcomChecker.App.exe` fra mappen `bin/windows`.

## Kør tests

```sh
dotnet test -c Release
```

Testene dækker de 36 regler, indlæsning af fejlbehæftede filer, tre versionsprofiler, tegnsæt, scoring, skrivebeskyttelse, eksport og vinduets faner og sprogskift. Ydelsestesten læser og analyserer en syntetisk fil med 100.000 personer og 50.000 familier.

## Fortolkning af fund

Rådgiveren finder mønstre i tags og tekst. Stedgrupper bygger på normaliseret stavning, nogle kendte danske varianter og forskelle i stedhierarki. Brug linjerne i inspektøren til at kontrollere, at en gruppe faktisk handler om det samme sted eller den samme oplysning. Kronologikontrollen sammenligner de tidligste og seneste mulige datoer, når der kan udledes et gregoriansk interval.
