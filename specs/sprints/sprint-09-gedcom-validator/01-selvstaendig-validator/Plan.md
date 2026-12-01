# Plan for GEDCOM Validator

1. Opret en selvstændig `GedcomChecker.sln` med Core og App under `src` samt et xUnit-projekt under `tests`.
2. Læs originalfilen skrivebeskyttet, og bevar linjenumre, rå linjer og posternes hierarki. Brug et indeks til krydshenvisninger.
3. Implementér syntaksregler, familiekontrol, fuldstændighed, rådgivning og eksport i Core.
4. Byg de tre faner som et arbejdsbord med filtre, liste og inspektør. Brug dansk som standard og indlæs engelsk ved sprogskift.
5. Verificér alle regler med syntetiske GEDCOM-filer, mål en stor fil og afprøv brugerflowet på macOS.

SlægtsAssistents import bygger en domænemodel efter forbehandling. Validatoren kræver, at fejl og oprindelige linjer overlever indlæsningen. De to løsninger har derfor selvstændige parsere.

## Menulinje på macOS

Brug Avalonia-appens navn og pakkens navn til visningen i menulinjen. Kobl Fil-menuen til den eksisterende åbningskommando. Åbn introduktionen som et separat hjælpevindue fra Hjælp, og hent menu og tekst fra de danske og engelske ressourcer.

## Automatisk versionsvalg

Find filhovedets version i den afkodede tekst, før de versionsafhængige regler køres. Brug analysens profil til at opdatere versionsvælgeren. Ved genvalidering læses deklarationen igen, medmindre brugeren har valgt en manuel profil for filen.

## Gruppering af gentagne fund

Gruppér de filtrerede rækker efter regel, alvor og besked. Vis gruppen på stedet for den første forekomst. Brug den virtuelle resultatliste til både grupper og udfoldede forekomster, og bevar åbne grupper ved filter- og sprogskift.

## Henvisninger til GEDCOM-standarden

Registrér kildehenvisningen sammen med hvert fund, ud fra profil, regelvariant og den berørte struktur. Vis den i fundets inspektør og genbrug samme formatering i rapporterne.

Sidetal følger de trykte sidetal i [GEDCOM 5.5](https://gedcom.io/specifications/ged55.pdf), [GEDCOM 5.5.1](../../../../Miscellaenous/ged551.pdf) og [FamilySearch GEDCOM 7.0.18](../../../../Miscellaenous/FamilySearchGEDCOMv7.pdf).

## Rettelser efter GUI-gennemgangen

Saml indlæsnings- og eksportstatus, og adskil status fra filmetadata. Knyt tomtilstande og filtertal til deres faktiske datagrundlag. Opdatér fundliste, inspektør, menuer og temafarver, og afprøv den byggede macOS-pakke.
