using System.Collections.Generic;

namespace SlaegtsAssistent.App.ViewModels;

internal static class ApplicationHelpTopics
{
    internal static IReadOnlyList<HelpTopic> All { get; } =
    [
        new("Kom godt i gang", """
            # Kom godt i gang

            Slægtsassistenten viser dit slægtstræ, hjælper dig med at skrive om personerne og foreslår, hvad du kan undersøge næste gang.

            1. **Find din GEDCOM-fil.** Det er en fil med personer og familier fra dit slægtsprogram. Filnavnet ender som regel på `.ged`. Du kan ofte lave filen med **Eksportér GEDCOM** i dit slægtsprogram.
            2. Klik på **Indlæs GEDCOM**. Vælg filen og derefter en mappe til personernes dokumenter, hvis du bliver bedt om det.
            3. Skriv et navn i søgefeltet over **Personer**. Klik på en person, og vælg **Graf**, **Editor**, **Forhåndsvisning** eller **Forskning**.

            **Prøv det.** Søg efter en bedsteforælder, og åbn **Graf → Slægtstræ**. Vælg **Brug valgt person som proband** for at tage udgangspunkt i den person.
            """),
        new("Graf", """
            # Graf

            ## Slægtstræ

            Her ser du, hvordan personer er i familie. **Proband** betyder den person, træet tager udgangspunkt i.

            1. Vælg en person på listen til venstre. Klik på **Brug valgt person som proband**.
            2. Vælg **Forfædre** for at se forældre og bedsteforældre, **Efterkommere** for at se børn og børnebørn eller **Begge**. Probanden og de registrerede partnere vises i alle tre valg.
            3. Vælg **Lodret** for at se efterkommere til venstre og forfædre til højre. I **Vandret** visning står forfædre over og efterkommere under probanden.

            Klik på **+** eller **−** på en person for at folde grenen ud eller ind. Brug rullebjælkerne, hvis træet er større end vinduet.

            Hold markøren over en person for at se steder og oplysninger om vielser og folketællinger. Dobbeltklik for at åbne personens biografi.

            **Læs numrene.** `#2` er probandens far, `#3` er moren, og `1.2.1` er andet barns første barn.

            ## Personnetværk

            Brug netværket til at se, hvem en person er forbundet med. Vælg en person for at se de direkte forbindelser i sidefeltet. Brug **+** og **−** til at zoome og **Vis alle** til at få overblik.
            """),
        new("Editor", """
            # Editor

            Her skriver og retter du en persons biografi. Vælg personen til venstre, og klik på **Editor**.

            **Prøv det.** Tilføj en kort erindring forneden under overskriften **Biografi**, fx »Anna lærte sin datter at læse, før hun begyndte i skole.« Klik på **Gem alle**, når du er færdig. Formattering sker med Markdown tags. Hvis du ikke ved hvad Markdow er, så er det beskrevet i **Hjælp → Markdown-hjælp**.

            Brug **Vælg eller skift topbillede…** til et billede øverst. Brug **Indsæt billede…** til et billede der, hvor markøren står.

            Biografien gemmes som **Markdown**, en tekstfil hvor tegn som `#` kan markere en overskrift. Slå **Vis rå Markdown** til for at se tegnene. Under **Hjælp → Markdown-hjælp** er der eksempler.

            Ved ny GEDCOM-import kan du gennemgå ændringer i de oplysninger, der kommer fra slægtsfilen. Din frie tekst bevares. Ret oplysninger i dit slægtsprogram, hvis de også skal med i næste GEDCOM-fil.

            Brug **Gem version…** til at gemme et trin i arbejdet. Vælg **Fil → Versionshistorik…** for at finde tidligere versioner.
            """),
        new("Forhåndsvisning", """
            # Forhåndsvisning

            Her ser du den aktuelle biografi med overskrifter, billeder og links. Åbn fanen efter en rettelse i **Editor** for at se resultatet. Gå tilbage til **Editor** for at rette videre.

            **Prøv det.** Indsæt et billede under en overskrift, og se i **Forhåndsvisning**, om billedet står det rigtige sted.

            Klik på et link til en anden person for at gå til vedkommendes biografi. Hvis du vil se den bagvedliggende webtekst, kan du slå **Vis rå HTML** til under **Teknisk visning**.
            """),
        new("Forskning", """
            # Forskning

            Her får du forslag til dit skridt i din slægtsforskning. En kilde kan fx være en kirkebog eller en folketælling. Bemærk at det kun er forslag, brug det hvis du finder det giver værdi, men vælg selv kritisk, hvad næste skridt skal være.

            De forslag du får kan være lavet udfra almindelige regler, der er kodet i systemet. Hvis du tilvælger det kan du også få hjælp af en AI assistent. Vær tålmodig med den, det tgaer lidt tid at generere forslag. Få mere at vide om AI i afsnittet **Opsæt lokal AI**.

            1. Vælg en person, og åbn **Forskning**.
            2. Vælg det, du vil finde ud af, fx **Udfyld manglende livsdata**. Markér **Medtag aner**, hvis du også vil undersøge personens forfædre.
            3. Klik på **Foreslå næste opslag**. Læs, hvad du skal lede efter, og åbn **Kildegrundlag** for at se, hvilke oplysninger forslaget bygger på.

            **Eksempel.** Mangler Annas fødselsdato, kan næste skridt være at lede efter hendes dåb i en kirkebog. Du foretager selv opslaget og vurderer, om du har fundet den rigtige person.

            Vælg resultatet, fx **Fundet** eller **Ingen fund**. Notér sted, år og den kilde, du kiggede i. Klik på **Gem i forskningsloggen**.
            """),
        new("GEDCOM-kontrol", """
            # GEDCOM-kontrol

            Brug **Fil → Kontrollér GEDCOM…** til at finde problemer i en slægtsfil. Du kan kontrollere en fil, før du indlæser den i Slægtsassistenten.

            Klik på **Kontrollér aktiv fil** for at undersøge den fil, du arbejder med. Du kan også vælge en anden fil i kontrolvinduet.

            - **Validering** viser fejl og advarsler i filen. Der vil normalt være mange fejl, da de fleste slægtsforskningsprogrammer ikke er god til at overholde GEDCOM-standarden.
            - **Rådgiver** hjælper dig med at vurdere og følge op på mulige problemer.
            - **Fuldstændighed** giver et overblik over, hvor der mangler oplysninger.

            **Eksempel.** Hvis en person mangler en fødselsdato, kan du undersøge den i en kilde og tilføje den i dit slægtsprogram. Eksportér derefter en ny GEDCOM-fil. Kontrollen læser filen og kan gemme en rapport.
            """),
        new("Eksport og udskrift", """
            # Eksport og udskrift

            **Eksport** betyder, at du gemmer det valgte indhold som en fil, du kan dele eller åbne i et andet program.

            - **Biografier.** Vælg **Fil → Eksportér biografier…**. Markér personerne, og vælg PDF, Word (DOCX) eller OpenDocument (ODT). Vælg ét samlet dokument eller én fil pr. person. De aktuelle rettelser kommer med i eksporten. Brug **Gem alle** til også at gemme i arbejdsområdet.
            - **Slægtstræ.** Vælg **Graf → Slægtstræ → Eksportér slægtstræ…**. Vælg slægtsretning, antal generationer og papirstørrelse. Slægtstræet kommer ud som en tabel, der er nem at overskue og bruge til notaterDu kan gemme som PDF, DOCX eller ODT.
            - **Personnetværk.** Vælg **Graf → Personnetværk → Eksportér graf…**. Du kan gemme hele grafen eller udsnittet på skærmen som PDF eller et billede (PNG eller SVG).

            **Prøv det.** Vælg to personer i biografieksporten, og gem som én PDF. Brug **Udskriv…** for at åbne en PDF, og vælg derefter printer i programmet, der viser PDF’en.
            """),
        new("Indstillinger", """
            # Indstillinger

            På Mac ligger **Indstillinger…** i Slægtsassistentens programmenu. På Windows og Linux ligger den under **Fil**. Klik på **Gem**, når du er færdig.

            ## Mapper

            - **Standardmappe for GEDCOM-filer** er det sted, filvælgeren starter, når du indlæser en slægtsfil.
            - **Mediemappe til GEDCOM** er mappen med billeder og filer fra dit slægtsprogram. Lad feltet stå tomt, hvis de ligger i GEDCOM-mappen.
            - **Standardmappe for Markdown-filer** er dit arbejdsområde. Her ligger biografierne. Vælger du en anden mappe, skifter du arbejdsområde.

            ## Skabelon og udseende

            En **persondokumentskabelon** bestemmer, hvilke afsnit der dannes ud fra GEDCOM. Brug **Rediger skabelon…** og **Forhåndsvis** til at prøve fx at flytte afsnittet med kilder. Brug **Fil → Anvend skabelon…** til at opdatere eksisterende dokumenter.

            Brug **Gem som…** til at gemme skabelonen i en ny fil. Med **Nulstil til standardskabelon** kan du vælge programmets skabelon igen.

            Vælg **Tema** for at ændre appens udseende. Slå **Vis miniaturer i dokumenternes mediesektion** til for at se små billeder ved mediefiler.

            Rul ned til **Lokal forskningsassistent** for AI. Vælg **Opsæt lokal AI** i emnelisten for trinvis hjælp.
            """),
        new("Opsæt lokal AI", """
            # Opsæt lokal AI

            AI kan forklare et forskningsforslag med almindelige ord. Du kan bruge **Forskning** uden AI ved at tømme **Sprogmodel i Ollama** under **Indstillinger → Lokal forskningsassistent** og klikke **Gem**.

            ## Kom i gang med Ollama

            1. Åbn `https://ollama.com/download` i din browser. Vælg dit styresystem, og følg vejledningen. Ollama er programmet, der kører sprogmodellen på din computer.
            2. Start Ollama. Åbn **Terminal** på Mac eller Linux eller **PowerShell** på Windows. Find programmet ved at søge efter dets navn på computeren.
            3. Kopiér linjen herunder ind i vinduet, og tryk **Enter**. Vent, mens sprogmodellen hentes. Du skal kun hente den én gang.

               ```
               ollama pull gemma4:12b
               ```

            4. Åbn **Indstillinger** i Slægtsassistenten. Skriv `gemma4:12b` i **Sprogmodel i Ollama**, og klik på **Gem**. Prøv **Forskning → Foreslå næste opslag**.

            ## Hvis det ikke virker

            - **Ollama svarer ikke.** Åbn Ollama igen. På Linux kan du starte det med `ollama serve` i et separat Terminal-vindue.
            - **Modellen mangler.** Skriv `ollama list` for at se, hvilke modeller du har hentet. Navnet i indstillingerne skal passe med navnet på listen.
            - **Modellen er for stor.** Prøv at hente den mindre model med `ollama pull gemma4:e2b`, og skriv `gemma4:e2b` i indstillingerne.

            ## Valgfrit

            **Beslutningsmodellen** kan hjælpe med at vælge, hvilket opslag du bør begynde med. Brug en opdateret Ollama, kør `ollama pull nimble:latest`, markér **Brug en beslutningsmodel til at prioritere opgaver**, og skriv `nimble:latest` i feltet.

            **Log Ollama-kald** hjælper ved fejlsøgning. Se anmodninger og svar under **Hjælp → Ollama-log…**. Loggen kan indeholde oplysninger fra dit slægtsarbejde.

            Forskningsforslagene behandles lokalt. Brug den oprindelige kilde til at kontrollere et forslag.
            """),
        new("GEDCOM-reference", GedcomHelpViewModel.GedcomReference)
    ];
}
