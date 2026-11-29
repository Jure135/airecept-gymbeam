# AiRecept u agent načinu (Claude Code / bilo koji chat) – bez API ključa

U agent načinu recept umjesto API poziva zapisuje svaki LLM zahtjev u `runs/<run>/llm/<naziv>.request.md` i staje (izlazni kod **2**). Model (Claude Code, Claude.ai, ChatGPT …) pročita zahtjev, pogleda priložene slike i zapiše **samo JSON** odgovor u `runs/<run>/llm/<naziv>.response.json`. Ponovno pokretanje iste naredbe nastavlja točno od te točke. Odgovor se validira prema JSON shemi; neispravan odgovor recept vraća s popisom grešaka.

## Početni prompt za Claude Code (kopirati u Claude Code otvoren u mapi repozitorija)

> Pokreni AiRecept recept prema AGENT.md: izvođenje `gymbeam-hr-2` s brifom `examples/gymbeam-hr/brief.json` u agent načinu. Ponavljaj: pokreni recept; ako izlazni kod bude 2, pročitaj cijeli navedeni `*.request.md`, otvori sve priložene slike, napiši samo JSON odgovor prema shemi u navedeni `*.response.json` i ponovno pokreni. Strogo poštuj system prompt (nikakve izmišljene činjenice, samo ID-evi iz konteksta). Kad recept završi (izlazni kod 0), pokaži mi `06_delivery/preview.html` i sažmi rezultate provjere.

## Naredbe

```powershell
dotnet run --project src/AiRecept -- new gymbeam-hr-2 --brief examples/gymbeam-hr/brief.json
dotnet run --project src/AiRecept -- run gymbeam-hr-2 --llm agent --auto-approve
# izlazni kod 2 → odgovoriti na zahtjev → ponoviti istu naredbu; 0 = gotovo
```

## Pravila za agenta

1. Pročitati **cijeli** `request.md` (system prompt, kontekst, zadatak, shema) i otvoriti sve priložene slike (putanje su relativne na `runs/<run>/`).
2. Odgovor je **jedan JSON objekt** točno prema shemi s dna zahtjeva – bez komentara.
3. Činjenice, brojke i cijene samo iz `<facts>`; izvedene brojke kao `calculations`.
4. Ne mijenjati druge datoteke izvođenja. Ako je zahtjev nejasan, odgovoriti najboljom procjenom i označiti pretpostavke (u analizi `status: assumption`).

Demo izvođenje `runs/gymbeam-hr` napravljeno je upravo ovako (Claude Opus 5.5 u Claude Codeu kao model); svi zahtjevi i odgovori su u `runs/gymbeam-hr/llm/`.
