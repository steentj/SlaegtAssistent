# Krav til GEDCOM Validator

[Kravspecifikationen](../../../../Miscellaenous/GedCom%20Validator%20KRAVSPECIFIKATION.md) og [UI-skitserne](../../../../Miscellaenous/GEDCOM%20Validator%20%E2%80%93%20Mac%20App%20Layout-png/) styrer leverancen.

- Lokal, skrivebeskyttet analyse med syntaksprofil for 5.5, 5.5.1 eller 7.0.
- SYN-001–011, SEM-001–015 og RÅD-001–010 med stabile regel-id'er, rå linjekontekst og rettelsesvejledning.
- Vægtet fuldstændighed pr. person, relevans pr. kategori og øjeblikkelig genberegning ved ændring af kategorier.
- Lokal rapport i Markdown eller JSON og rådgiverhuskeliste i CSV eller Markdown.
- Dansk og engelsk med ressourcefiler og sprogskift i åbent vindue.
- Tastaturbetjente filtre, lister, inspektører og skrivebeskyttet filvisning.

## Menulinje på macOS

- Appmenuen hedder **GedCom Validator**.
- **Fil → Åben GedCom…** åbner den samme filvælger som værktøjslinjen.
- **Hjælp → Introduktion** forklarer GEDCOM, åbning af en eksportfil, de tre faner og hvordan man retter fund.

## Automatisk versionsvalg

Ved åbning vælger appen kontrolprofilen ud fra `HEAD → GEDC → VERS`. Deklarationer i 7.0-serien bruger 7.0-profilen. Hvis deklarationen mangler eller er ukendt, bruger appen 5.5.1 og viser det i statuslinjen. Brugeren kan vælge en anden profil for den åbne fil.

## Gruppering af gentagne fund

I fanen **Validering** samles gentagelser af samme fund i en sammenfoldet række med antal og en pil. Hver forekomst kan vælges efter udfoldning og viser sin egen linje, postreference og filkontekst. Filtertal og eksport opgøres fortsat pr. forekomst.

## Henvisninger til GEDCOM-standarden

Valideringsfund, der henviser til et krav i GEDCOM, viser standardens udgave, side og regel ved det valgte fund. Henvisningen følger kontrolprofilen og medtages i Markdown- og JSON-rapporterne. Fejl fra validatorens egne datakontroller forklares som sådanne.

## Rettelser efter GUI-gennemgangen

Vis en åbningshandling før første analyse, og giv filtrerede tomtilstande en relevant handling. Filtertal skal afspejle de øvrige filtre og tælle alle forekomster. Fundbeskeder skal kunne læses ved minimumsstørrelsen, og filkontekst vises kun ved et fund med linje. Rapporten dækker hele analysen, og huskelisten bruger viste rådgivergrupper og valgte anbefalinger. Brug platformens menuer og genveje. Følg systemtemaet og giv filterrækker og status læsbare navne for hjælpeteknologi.
