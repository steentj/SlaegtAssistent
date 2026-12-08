# Validering af brugervejledningen

- Kontrollér startemnet og skift mellem emner i hjælpevinduet.
- Kontrollér, at alle emner kan vises, og at GEDCOM-referencen og infografikken stadig er tilgængelige.
- Sammenhold trin, menuer og knapper med arbejdsbordet og indstillingerne. Kontrollér Ollama-kommandoer mod Ollamas vejledning.
- Kør `dotnet build` og `dotnet test`.

Vinduestesten kontrollerer startemnet, skift til AI-vejledningen og adgangen til GEDCOM-infografikken. Visningsmodellen er testet med alle emner. Ollama-kommandoerne er sammenholdt med Ollamas kommandovejledning og modelbeskrivelser.
