# Validering af forskningsassistenten

## Funktionsprøver

| Prøve | Forventet resultat |
|---|---|
| Hans Jensen mangler forældre. Peter Nielsen har modstridende oplysninger om sin far. | Ved *Find flere aner* er Hans en rimelig første kandidat. Ved *Afklar modstridende oplysninger* er Peter en rimelig første kandidat. Kontroller med uændret datasæt og forskellig målsætning. |
| Brugeren registrerer, at dåbsregistret for sognet og årene 1840–1844 er gået tabt. | Registret fjernes for den berørte periode. Et folketællingsopslag kan foreslås med den faktisk kendte dækning vist på kortet. |
| Et negativt opslag dækker kun ét sogn og en del af det mulige tidsrum. | En ny prioritering kan foreslå en anden periode eller et andet sogn. Samme afsluttede opslag gentages ikke. |
| To personer har samme navn. Der er også en omtrentlig dato og en uafklaret forældrerelation. | Hver kandidat peger på sit eget id. Datoens usikkerhed og relationens status fremgår af opgaven. |
| Modellen returnerer et ukendt id, ufuldstændig JSON, eller brugeren skifter arbejdsområde under kaldet. | Ugyldige eller forældede svar kan ikke gemmes i det aktuelle arbejdsområde. Ved en model- eller forbindelsesfejl vises den lokale C#-anbefaling for det aktuelle valg. |
| Ollama er stoppet, eller Nimble mangler. | Brugeren kan fortsat finde og gemme en forskningsopgave. Ingen data sendes til en ekstern model. |
| Et fund registreres, appen genstartes, og samme projekt genåbnes. | Loggen indeholder samme kilde, område, periode og udfald. Appen bruger registreringen ved næste prioritering. |
| Slå Ollama-loggen til, åbn den via Hjælp, og bed om et forskningsforslag med begge modeller. | Hvert modeltag vises over anmodningens JSON. Det tilhørende JSON-svar står umiddelbart under den. Begge vises med indrykning og læsbare danske bogstaver, også når de kommer som Unicode-escape-sekvenser. |
| Et modelkald får et HTTP-fejlsvar, eller logningen slås fra. | Fejlsvarets krop og status vises. Når logningen er slået fra, tilføjes ingen nye kald. |

## Sammenligning af modelvalg

Saml 30–50 gennemgåede sager og angiv på forhånd de fagligt forsvarlige næste opslag for hvert forskningsmål. Medtag sager, hvor den bedste person og den bedste kilde ændrer sig, samt sager med tabte registre, tvetydige steder, navnebrødre og negative opslag. Kør samme sager med de samme valgmuligheder i tre opsætninger.

1. C# prioriterer og viser en vejledning fra en skabelon.
2. Gemma vælger blandt kandidaterne og formulerer vejledningen.
3. Nimble vælger opgave og kilde. Gemma formulerer vejledningen.

Bedøm andelen med et fagligt brugbart første forslag, brud på kildegrundlaget, gentagelse af afsluttede opslag og antallet af sager, hvor lige gode valg ændres, når kandidatlisten omordnes. Registrér desuden svartid ved første og gentagne kald samt hukommelsestryk ved modelskift på MacBook Pro M4 Pro med 24 GB. Brug Nimble som standard, hvis kombinationen giver flere brugbare forslag end begge sammenligninger, uden flere fejl i kildegrundlaget og med en acceptabel ventetid for brugeren.

## Status for den indledende prøve

`gemma4:12b` returnerede struktureret JSON på cirka seks sekunder i ét fiktivt eksempel. Den valgte folketællingen, men beskrev den som tilgængelig, selv om dækningen var uafklaret i input. Det motiverer kontrollen i visningen.

## Første implementering

Efter download af `nimble:latest` blev opgavevalg, kildevalg og vejledning prøvet samlet gennem appens C#-klient. I en fiktiv sag med Hans Jensen og Marie Hansen valgte Nimble Hans Jensen og dåbsregistret. Gemma formulerede et opslag og viste, at kildens dækning var uafklaret. Kæden tog cirka 13 sekunder i denne ene prøve. Den faglige sammenligning over 30–50 sager og måling af hukommelsestryk udestår. Nimble kan aktiveres under **Indstillinger**.
