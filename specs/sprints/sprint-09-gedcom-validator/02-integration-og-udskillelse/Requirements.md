# Krav til integreret og selvstændig GEDCOM-kontrol

1. SlægtsAssistenten åbner **Kontrollér GEDCOM…** fra Fil-menuen uden at blokere biografiarbejdet. Brugeren kan kontrollere den aktive originalfil eller vælge en anden lokal fil uden først at importere den. Den anvendte fil og kontrolprofil fremgår af vinduet.
2. De tre faner **Validering**, **Rådgiver** og **Fuldstændighed** genbruger GEDCOM Checkers funktionalitet. Det omfatter stabile regel-id'er, grupperede fund, standardhenvisninger, rå linjekontekst, råd, vægtet fuldstændighed og automatisk eller manuelt profilvalg for GEDCOM 5.5, 5.5.1 og 7.0.
3. SlægtsAssistenten viser kontrollen på dansk. Den selvstændige app bevarer sit sprogskift mellem dansk og engelsk. Tema, tastaturbetjening og tilgængelighed fungerer i begge apps.
4. Analysen læser kilden skrivebeskyttet og kan annulleres. Filfejl vises lokalt med mulighed for at vælge fil igen. Analysen ændrer hverken GEDCOM-fil, importtilstand, slægtstræ eller biografier. Brugeren kan særskilt gemme en lokal rapport i Markdown eller JSON og en rådgiverhuskeliste i Markdown eller CSV. Eksport respekterer eksisterende filer.
5. Begge apps bruger samme motor og fælles arbejdsflade. SlægtsAssistentens Core afhænger fortsat kun af biblioteker uden Avalonia. Den installerede funktion og den selvstændige app kører uden internetforbindelse. Slægtsdata, fund og filstier sendes aldrig til en ekstern tjeneste.
6. Det nye GitHub-repository indeholder Checkers relevante Git-historik, licenser, syntetiske testdata, tests, byggevejledning og egne macOS- og Windows-udgivelser. En ren klon kan bygges uden SlægtsAssistenten. SlægtsAssistenten bygger på sin side fra en ren klon med fastlåste NuGet-pakker.

7. I Validering og Rådgiver kan brugeren åbne den valgte personpost fra arbejdsområdets aktive GEDCOM-fil direkte i biografieditoren. Opslaget kræver et entydigt person-id og en tilgængelig biografi.
