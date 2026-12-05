# SlægtsAssistenten

En privatlivsfokuseret desktop-applikation, der transformerer tørre slægtsdata (GEDCOM) til rige, historisk berigede biografier i Markdown-format.

## 🎯 Mission

**SlægtsAssistenten** hjælper slægtsforskere med at opdage og dokumentere historierne, der ligger skjult i slægtstræer. Den læser GEDCOM-filer og kombinerer dem med lokal AI, historiske kilder og håndskriftgenkendelse til at skabe levende, detaljerede biografier – alt mens dine data forbliver private på din computer.

### Hovedfunktioner

- **GEDCOM til Markdown**: Konvertér strukturerede slægtsdata til redigerbare, narrative biografier
- **Interaktivt slægtstræ**: Visualisér din slægt med et interaktivt, udforskeligt træ
- **Lokal AI-berigelse**: Brug lokale sprogmodeller (LLM) til at generere historisk kontekst og biografiske detaljer
- **Semantisk søgning (RAG)**: Berig automatisk biografier med relevant indhold fra din lokale samling af historiske PDF-bøger
- **Håndskriftgenkendelse (HTR)**: Transskribér og digitalisér scannede historiske dokumenter
- **Multi-format eksport**: Generer trykklare PDF'er, Word-dokumenter (.docx) og OpenOffice-filer (.odt)
- **Privatlivsfokuseret**: Alle data forbliver lokale. Ingen skybaserede tjenester, ingen abonnementer, ingen sporing

## 🏗️ Arkitektur

- **GUI & kerne**: Bygget i **C# med Avalonia UI** (cross-platform: Windows, macOS, Linux)
- **Distribution**: Native AOT-kompilering til enkelt eksekverbar fil per platform
- **Databehandling**: GEDCOM-parsing, Markdown-redigering med live-preview
- **Visualisering**: Graphviz-drevet slægtstræ-rendering med interaktiv SVG-visning
- **AI & processing**: Lokal Ollama-integration til LLM-opgaver
- **PDF & eksport**: Pandoc-baseret dokumentkonvertering via Python-sidecar

## 📋 Projektstruktur

```
SlaegtAssistent/
├── src/
│   ├── SlaegtsAssistent.Core/      # Kernedomain-logik og forretningsregler
│   └── SlaegtsAssistent.App/       # Avalonia UI-applikation
├── tests/
│   ├── SlaegtsAssistent.Core.Tests/
│   └── SlaegtsAssistent.App.Tests/
├── specs/                          # Mission-, vision- og tech stack-dokumentation
└── scripts/                        # Hjælpescripts
```

## 🛠️ Teknologistakken

| Komponent | Teknologi |
|-----------|-----------|
| **GUI-rammeværk** | Avalonia UI (MVVM via CommunityToolkit.Mvvm) |
| **Sprog** | C# (.NET) |
| **GEDCOM-parsing** | GedcomParser NuGet |
| **Markdown** | Markdig til rendering |
| **Grafisk visualisering** | Graphviz → SVG (via Python-sidecar) |
| **Lokal AI** | Ollama + Microsoft.Extensions.AI |
| **PDF-behandling** | PdfPig (C#) + Pandoc (Python) |
| **Dokumenteksport** | Markdig, privat Pandoc og WeasyPrint |
| **OCR/HTR** | HuggingFace Transformers (TrOCR, Nougat) |
| **Test** | xUnit |

## 🚀 Kom i gang

### Forudsætninger

- **.NET 10 SDK**: Den præcise version er angivet i `global.json`.
- **Avalonia UI**-afhængigheder (inkluderet via NuGet)
- **Ollama** installeret og kørende lokalt (til AI-funktioner)
- Python 3.12+ kan bruges til at genskabe de lokale værktøjspakker ved udvikling. Eksport kræver ikke en systeminstalleret Python eller Pandoc, når værktøjspakken er til stede.

### .NET SDK på macOS

Projektet og GitHub Actions bruger samme fastlåste SDK-version. Installér den
lokalt i projektmappen med:

```bash
bash scripts/setup-dotnet.sh
```

Installationen kræver internetadgang og påvirker ikke Homebrews .NET. Når den er
gennemført, kan du bruge dine sædvanlige `dotnet`-kommandoer; SDK'et vælges fra
projektets `.dotnet`-mappe, også hvis Homebrew senere opdateres. Du skal først
have en .NET 10-vært på din `PATH`, eksempelvis via Homebrew.

Hvis projektets SDK-version ændres, skal scriptet køres igen. Kontrollér den
valgte version med `dotnet --version` fra projektmappen. GitHub installerer
automatisk versionen fra `global.json` på macOS, Windows og Linux.
SDK-versionen er fastlåst, fordi Native AOT-afhængighederne også er låst;
opdatering af SDK'et kræver derfor også opdatering af distributionslåsefilen.
Efter ændring af `global.json` og kørsel af installationsscriptet kan låsefilen
opdateres med:

```bash
dotnet restore src/SlaegtsAssistent.App/SlaegtsAssistent.App.csproj -p:DistributionBuild=true -p:RestoreLockedMode=false --force-evaluate
```

Gem både `global.json` og den opdaterede `packages.distribution.lock.json` i
samme ændring, så GitHub tester dem sammen på alle tre platforme.

### Byg

```bash
dotnet restore
dotnet build
```

### Kør

```bash
cd src/SlaegtsAssistent.App
dotnet run
```

### Eksportér biografier

Vælg **Fil → Eksportér biografier…**, og markér op til 100 personer. Vælg Word, PDF eller OpenDocument og enten ét samlet dokument eller én fil pr. person. Dialogen viser mål, advarsler og eventuelle filer, der skal overskrives, før eksporten starter. Ugemte editorændringer medtages uden at gemme Markdown-filerne. **Udskriv…** danner en samlet PDF og åbner den i systemets PDF-fremviser.

De lokale værktøjspakker kan genskabes fra projektets arkiver på macOS arm64, Linux x64 og Windows x64. Mac-pakken er afprøvet lokalt; Linux- og Windows-pakkerne er foreløbigt afprøvet under emulering. Native platformprøver og samlet distributionsaccept mangler fortsat. Se [valideringsjournalen](specs/sprints/sprint-07c-biografieksport/Validation.md).

### Kontrollér en GEDCOM-fil

Vælg **Fil → Kontrollér GEDCOM…**. Du kan kontrollere den aktive fils aktuelle indhold på disken eller åbne en anden fil. Brug **Validering**, **Rådgiver** og **Fuldstændighed** til at gennemgå fundene og gemme en lokal rapport. Kontrollen er skrivebeskyttet og kan bruges før import.

Den selvstændige app og de fælles biblioteker udgives i [GEDCOM Checkers repository](https://github.com/steentj/GedcomChecker).

### Test

```bash
dotnet test
```

## 💾 Privatlivs- og databeskyttelse

Al behandling sker lokalt på din computer:
- ✅ GEDCOM-data forlader aldrig din computer
- ✅ AI-modeller kører lokalt via Ollama
- ✅ PDF-søgninger bruger din lokale dokumentsamling
- ✅ Ingen skybaserede tjenester eller API-kald påkrævet
- ✅ Ingen telemetri eller sporing

## 📖 Dokumentation

- **[Mission & Vision](specs/Mission.md)** – Detaljeret vision og UI/UX-designprincipper
- **[Teknologistakken](specs/TechStack.md)** – Arkitektoniske beslutninger og teknologibegrundelse
- **[CHANGELOG](CHANGELOG.md)** – Udgivelsesnoter og projekthistorie

## 📝 Licens

Projektet er licenseret under MIT-licensen. Se [LICENSE](LICENSE) for licensens fulde tekst.

## 👤 Forfatter

Skabt for slægtsforskere, der værdsætter privatlivs- og detaljeret historisk forskning.

---

**Bemærk:** Dette projekt er under aktiv udvikling.
