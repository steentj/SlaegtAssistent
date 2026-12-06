# Forslag til lokal forskningsassistent

Tilføj **Forskning** som en selvstændig fane ved siden af Graf, Editor og Forhåndsvisning. Første version skal hjælpe forskeren fra registrerede oplysninger til ét konkret opslag. Forskningsassistenten foreslås som en selvstændig funktion i sprint 9 ved siden af den planlagte biografiassistent. Lokale PDF-opslag kan udvide kildegrundlaget i sprint 10. Se [krav](Requirements.md), [validering](Validation.md) og [roadmap](../../../Roadmap.md).

## 1. Find opgaver og mulige kilder

- Tilføj en forskningskomponent i Core. Genbrug `FamilyTree`, `FamilyTreeIndex` og de importerede hændelser og kildehenvisninger. En opgave består af person-id, opgavetype, relevante registreringer, konkrete mangler og eventuelle modstridende værdier. Brug den validerede GEDCOM-udgave, som slægtstræet viser.
- Begynd med tre opgavetyper. Find en ukendt biologisk forælder, afklar en påviselig modstrid, eller find en manglende fødsels- eller dødsoplysning. Behandl en uafklaret forældrerelation særskilt fra en tom plads. Bevar GEDCOM-datoers usikkerhed, og betragt en kilde på personniveau som dokumentation for en bestemt hændelse, når der er en eksplicit forbindelse.
- Brug et lille lokalt katalog over kildetyper. Dåb, vielse, begravelse og folketælling er nok til den første arbejdsgang. Knyt kildeforslag til perioden og de historiske steder, der er kendt. Registrér dækning og tilgængelighed særskilt. Ved ukendt dækning er første skridt at kontrollere sogn, serie eller periode.
- Lav en enkel C#-rangering til sammenligning og drift uden Ollama. Sortér først efter match med målet, dernæst efter om sted og periode gør et opslag konkret, og til sidst efter et stabilt id. Frasortér dokumenteret utilgængelige opslag og opslag, der allerede er undersøgt for samme person, kilde, sted og tidsrum. Ved delvist overlap kan den resterende periode foreslås.

## 2. Prøv de to lokale modeller

- Brug en lokal `HttpClient` i App. Hent installerede modeltags fra `/api/tags`. Brug kildegenereret `System.Text.Json` i tråd med Native AOT. Begynd med en kontekst på omkring 4.096 tokens til Gemma og korte kandidatbeskrivelser. Afvikl modellerne sekventielt, og mål hukommelsestryk og svartid ved modelskift.
- Send højst ti opgavekandidater til Nimble via `POST /v1/systemone`. Brug `state` til målet, registreringerne og de relevante tidligere søgninger. Stil et `choice`-spørgsmål, og giv hver kombination af person og opgave sit eget kandidat-id i `criteria`. Medtag valget *Utilstrækkelige oplysninger*. Valider valget mod id’erne i forespørgslen.
- Brug et andet `choice`-kald til at vælge en kildekandidat for den valgte opgave, hvis der er flere realistiske muligheder. Medsend hvilken oplysning hver kilde kan give, tilgængelighed og tidligere forsøg. Appen behandler vurderingerne som rangeringer og registrerer, hvor mange kandidater der kom med i prøven.
- Formulér målet i almindeligt dansk. Ved *Find flere aner* kan instruktionen være »Vælg den opgave, hvor oplysninger om sted, tid og kilder giver en realistisk vej til at identificere en ukendt forælder«. Ved *Afklar modstridende oplysninger* kan den være »Vælg den opgave, hvor et konkret opslag bedst kan skelne mellem to modstridende registreringer«. Kandiderende opgaver og dokumenterede begrænsninger er de samme på tværs af målene, når inputlisten er den samme.
- Send den valgte opgave, kilde og de relevante registreringer til `gemma4:12b` via `POST /api/chat`. Kræv et JSON-svar med forskningsspørgsmål, første opslag, hvad forskeren skal kontrollere, og oplysninger der stadig mangler. Person, kilde, periode og tilgængelighed hentes fra appens data. Appen formulerer selv trinnet til at kontrollere dækning, når dækningen er ukendt.

## 3. Vis og gem opgaven

- Vis forskningspanelet på fanen **Forskning**. Brug den valgte person som startpunkt, og lad brugeren vælge omfang og mål. Vis anbefalingen med kildegrundlag og usikkerhed. Ved skift af projekt eller data skal et eventuelt igangværende svar forkastes.
- Gem accepterede opgaver og udfald i en versionsmærket JSON-fil i arbejdsområdet med den eksisterende mekanisme til atomisk filskrivning. Registrér eksempelvis *Fundet*, *Ingen fund i den undersøgte periode* eller *Kilden kunne ikke tilgås*. Send kun relevante logposter med ved en ny prioritering.
- Gennemfør arbejdsgangen med C# og Gemma først. Afprøv derefter Nimble med samme kandidater og samme mål som sammenligningen. Gør valget af de to modeller konfigurerbart.

## 4. Vis Ollamas modelkald

- Tilføj **Log Ollama-kald** i indstillingerne for den lokale forskningsassistent. Gem valget sammen med de øvrige indstillinger.
- Registrér modeltag, tidspunkt, HTTP-sti, anmodning og svar i den lokale sessionslog. Brug de faktiske HTTP-kroppe for begge modelkald. Hentning af listen over installerede modeller indgår ikke.
- Åbn loggen fra **Hjælp → Ollama-log…** i et separat vindue, som opdateres, når et kald afsluttes. Vis svaret umiddelbart under anmodningen. Vis HTTP-status eller transportfejl sammen med det pågældende kald.
