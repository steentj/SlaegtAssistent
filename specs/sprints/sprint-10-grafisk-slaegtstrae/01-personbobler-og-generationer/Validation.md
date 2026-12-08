# Validering af grafisk slægtstræ

- Kontrollér komplette datoer, manglende datoer, årstal uden dag og måned samt en ugyldig og en usikker dato.
- Brug et træ med forældre, bedsteforældre, en helsøskende, en halvsøskende, børn og børnebørn. Kontrollér placering og forbindelser i begge visningsretninger. Medtag en cirkel i slægtsdata for at kontrollere afgrænsningen.
- Fold en forælder og et barn ud hver for sig med **+**. Fold probanden ind med **−** og ud igen, og kontrollér, at de to grene husker deres tilstand. Skift mellem lodret og vandret.
- Kontrollér afrundede bobler, mindre søskendebobler med mellemrum, kønsfarver, sorte linjer med afrundede hjørner og læsbar tekst. Gør visningsfladen mindre end træet, og kontrollér rulning på begge akser.
- Kontrollér, at **Slægtstræ** åbner den grafiske trævisning som første fane under **Graf**, at **Personnetværk** ligger ved siden af, og at eksport og udskrivning åbnes fra **Slægtstræ**. Kontrollér også, at træet følger ændringer af den fælles proband og ryddes ved skift af arbejdsmappe.
- Fold flere familiegrene ud i samme generation. Kontrollér i begge retninger, at grenene har adskilte spor, også når deres linjer krydser.
- Brug en proband med flere partnere, og kontrollér midtergenerationen ved alle tre valg og ved indfoldning. Kontrollér placeringen i begge visninger samt i PDF, DOCX og ODT.
- Kontrollér forsinkelsen og teksten i værktøjstippet med GEDCOM-data, der indeholder flere vielser og folketællinger samt manglende felter. Kontrollér med museklik, at et enkeltklik og grenknappen bevarer grafvisningen, og at dobbeltklik på boblen åbner den rigtige persons dokument.
- Kør `dotnet build` og `dotnet test`.

## Gennemført validering

Datoformat, grenknapper, bevaret udfoldning, søskendeafstand og rulning er kontrolleret med automatiske test. Begge visningsretninger er også kontrolleret visuelt i Avalonias testmiljø.
Separate spor og synlige mellemrum ved kryds er testet i begge visningsretninger. Den lodrette visning er også kontrolleret visuelt med begge forældres grene udfoldet.
En test med museinput i Avalonias testmiljø kontrollerer værktøjstippets forsinkelse og GEDCOM-oplysninger samt forskellen på enkeltklik, grenknap og dobbeltklik. Dobbeltklik åbner biografifanen med den rigtige person og bevarer den valgte proband.
Vinduestest kontrollerer den grafiske standardfane **Slægtstræ**, adgangen til **Personnetværk** og åbning af begge dialoger for slægtstræet med den aktive proband.
Vinduestesten kontrollerer, at flere partnere bliver ved probanden ved retningsvalg og indfoldning. Det lokale eksportværktøj er afprøvet med forfældre, rodperson, partner og barn i PDF, DOCX og ODT.
