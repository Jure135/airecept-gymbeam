# AiRecept – od Instagram brenda do tri gotove objave

**AiRecept** je ponovljiv AI recept u C# (.NET 8): od kratkog brifa i stvarnog weba brenda dolazi do **tri gotove Instagram objave** (slike, karusel, reel MP4 + tekstovi) i potpunog traga svih odluka. Demonstracija je napravljena za **GymBeam Hrvatska ([@gymbeamhr](https://www.instagram.com/gymbeamhr/))**, ali recept radi za bilo koji brend s webom.

**Repozitorij:** https://github.com/Jure135/airecept-gymbeam (privatni – pristup na zahtjev; isti sadržaj je i u `AiRecept.zip`).

| Gdje je što | |
|---|---|
| **Tri gotove objave** | [`runs/gymbeam-hr/06_delivery/`](runs/gymbeam-hr/06_delivery/) → `Objava_1_karusel`, `Objava_2_slika`, `Objava_3_reel-video` (MP4 sa zvukom) |
| **Pregled kao na Instagramu** | [`runs/gymbeam-hr/06_delivery/preview.html`](runs/gymbeam-hr/06_delivery/preview.html) (otvoriti u pregledniku) |
| **Izvještaj izvođenja** | [`runs/gymbeam-hr/06_delivery/REPORT.md`](runs/gymbeam-hr/06_delivery/REPORT.md) |
| Izvori i činjenice · analiza · plan · provjera | `izvori_i_cinjenice.md`, `analiza_brenda.md`, `plan_sadrzaja.md`, `provjera_i_dorada.md` (u istoj mapi) |
| Točni promptovi i odgovori svih LLM poziva | `06_delivery/llm_trace/` (i `runs/gymbeam-hr/llm/`) |
| Ulazi za ponavljanje (brif, Instagram opažanja, snimke) | [`examples/gymbeam-hr/`](examples/gymbeam-hr/) |
| Upute i osvrt (PDF) | [`docs/Upute_i_osvrt.pdf`](docs/Upute_i_osvrt.pdf) |

## Brzi start

Potrebno: **.NET 8 SDK**, internet; opcionalno **ffmpeg** (za MP4 reel sa zvukom; Windows: `winget install Gyan.FFmpeg`). Bez ključeva u kodu – ključevi samo iz okruženja.

```powershell
# 1) brif (interaktivno pitanja ILI gotov brief.json)
dotnet run --project src/AiRecept -- new mojrun --brief examples/gymbeam-hr/brief.json
# dotnet run --project src/AiRecept -- new mojrun          # interaktivni brifing

# 2a) API način (Claude Opus 5.5 preko Anthropic API-ja)
$env:ANTHROPIC_API_KEY = "<vaš ključ>"
dotnet run --project src/AiRecept -- run mojrun

# 2b) Agent način – bez API ključa, model je Claude Code (ili bilo koji chat), vidi AGENT.md
dotnet run --project src/AiRecept -- run mojrun --llm agent --auto-approve
```

Rezultat: `runs/mojrun/06_delivery/`. Prekinuto izvođenje nastavlja se istom naredbom (od zadnje spremljene faze; svaki LLM odgovor je spremljen po hashu zahtjeva). Ostale naredbe: `status mojrun`, `phases`, `doctor`, `render mojrun` (ponovni render nakon ručne izmjene `spec.json`), `run mojrun --from review`.

Renderi u `04_create` (PNG, MP4) nisu u repozitoriju ni u ZIP-u: isporuka ih po potrebi sama ponovno izradi iz `spec.json` (reel traje minutu-dvije; bez ffmpega zadržava isporučeni MP4). Nova isporuka slaže se sa strane i zamjenjuje prethodnu tek kad je potpuna, pa je prekid ili datoteka otvorena u drugom programu ne mogu oštetiti.

## Faze (ulaz → rad → izlaz)

| # | Faza | Ulaz | Što radi | Izlaz |
|---|---|---|---|---|
| 0 | Brif i ulazi | odgovori brifinga / `brief.json`, reference | provjera, kopiranje referenci | `00_brief/brief.json` |
| 1 | Izvori i činjenice | brif | web, stranice proizvoda (schema.org JSON-LD: cijene, opisi, FAQ, slike), galerija packshotova, CSS (boje, font), logo, favicon, Google Fonts, Instagram (javno + ručna opažanja) – **bez AI-ja** | `01_research/research.json`, `facts.md`, kontaktne slike |
| 2 | Analiza brenda | brif + činjenice + slike | LLM (vid): ton, publika, teme, stil, boje, prikaz proizvoda/osoba; svaka tvrdnja **provjereno (ID dokaza) ili pretpostavka** | `02_analysis/brand_analysis.json/.md` |
| 3 | Plan | + analiza | LLM: 3 objave – cilj, format, koncept, obrazloženje, činjenice, CTA, rizici | `03_plan/content_plan.json/.md` |
| 4 | Izrada | + plan | LLM piše tekstove i art direkciju (predložak, pozadina, slike proizvoda); **kod renderira** PNG 1080×1350 / 1080×1920 i MP4 sa zvukom | `04_create/post_N/*` |
| 5 | Provjera i dorada | spec + renderi | kod: brojke/cijene vs. činjenice (uz izračune), pravila Instagrama, kontrast (WCAG), prelijevanje, sigurne zone; LLM (vid) ocjenjuje i vraća ispravljenu specifikaciju → ponovni render (max 2 kruga) → ljudsko odobrenje → završni reel i **mjerenje njegova zvuka** | `05_review/review.json/.md` |
| 6 | Isporuka | sve | objave, `preview.html`, `REPORT.md`, promptovi, trag LLM poziva, manifest; renderi koji nedostaju prvo se ponovno izrade | `06_delivery/` |

## Ključne odluke

- **Hibrid AI + deterministički render.** Model donosi strategiju, tekst i art direkciju; logo, pakiranje i etiketa su **službene slike** brenda, izrezane i komponirane kodom – nikad generirane, pa ostaju točne (zahtjev zadatka). AI foto pozadine su opcionalne (`--images openai|gemini|manual`) i nikad ne sadrže proizvod ni tekst.
- **Nema izmišljenih brojki.** `FactGuard` svaki broj u slajdovima i opisu uspoređuje s provjerenim činjenicama (s jedinicama; „2 kg” = „2000 g”); izvedeni brojevi (npr. cijena po mjerici) moraju biti deklarirani izračuni koje kod sam izračuna.
- **Dokazi uz svaku tvrdnju** (S/F/IG/A ID-evi) i jasna podjela provjereno / pretpostavka / nedostupan izvor.
- **Agent bridge**: isti promptovi rade preko API-ja ili preko Claude Codea (bez ključa), s potpunim, čitljivim tragom i nastavkom nakon prekida.
- **Strukturirani izlaz**: JSON sheme generiraju se iz C# modela (`SchemaGenerator`) pa prompt i kod ne mogu divergirati; odgovori se validiraju.
- **Zvuk je dio recepta, ne naknadna ručna dorada.** Kod za svaki reel sklada originalnu instrumentalnu podlogu i provjerava je u gotovom MP4-u (vidi [Zvuk reela](#zvuk-reela)).

## Zvuk reela

- **Nastanak:** `src/AiRecept/Audio` sintetizira podlogu (glazbena kutija, praporci, bas, klavijature, udaraljke, prijelazi) – bez tuđih snimaka, uzoraka i AI ključa, pa nema licenci. Blagdanska pozadina daje blagdanski aranžman, ostale neutralan.
- **Ritam:** tempo se bira tako da rezovi scena padnu na dobu; trajanje scene iz specifikacije smije se pomaknuti najviše 0,3 s. Aranžman prati scene: lakši uvod pod hookom, puni ritam u sredini, završni akord pod pozivom na akciju.
- **Razina:** −14 LUFS (ITU-R BS.1770), limiter s pogledom unaprijed, AAC stereo 48 kHz.
- **Provjera:** nakon kodiranja ffmpeg mjeri gotovi MP4; reel bez zvuka ili s nečujnim zvukom je blokirajući nalaz (`AudioProbe`), a izmjerene vrijednosti ulaze u `review.md`, `objava.md` i `REPORT.md`.
- **Vlastita glazba:** `Video:AudioPath` (wav/mp3/m4a; ponavlja se do kraja reela, izjednačava se glasnoća i stišava kraj). `Video:Audio=false` daje nijemi video, a `Video:LoudnessLufs` mijenja ciljanu glasnoću.

## Konfiguracija

`appsettings.json` (bez tajni) → `appsettings.local.json` (git-ignored) → varijable `AIRECEPT_*` → CLI zastavice. Primjer: [`appsettings.example.json`](appsettings.example.json), [`.env.example`](.env.example).

- LLM: `Llm:Provider` = `anthropic` | `agent`, `Llm:Model` = `claude-opus-5-5`, `Llm:Effort` = `high` (strukturirani izlaz, prompt caching, adaptivno razmišljanje, server-side fallback).
- Slike: `Images:Provider` = `procedural` (zadano) | `openai` (gpt-image-1) | `gemini` | `manual`.
- Pravila: `Instagram:MaxHashtags` (5), `Review:MaxIterations` (2), `Review:RiskyTerms` …
- Video: `Video:Audio` (true), `Video:AudioPath` (prazno = složena podloga), `Video:LoudnessLufs` (−14), `Video:Fps`, `Video:Crf`, `Video:FfmpegPath`.

## Ljudske radnje

1. Ispuniti brif (ili koristiti `examples/gymbeam-hr/brief.json`).
2. **Instagram opažanja** – Instagram bez prijave ne daje objave kodu; čovjek otvori javni profil i zabilježi poveznice/opise/reakcije u `instagram_observations.json` (+ snimke). (U produkciji: Instagram Graph API s pristupom računu brenda.)
3. Odobriti objave (interaktivno) ili upisati komentar u `05_review/human_feedback.json` pa `run --from review`.
4. U agent načinu: odgovarati na LLM zahtjeve (radi to Claude Code).

## Ponovljivost

Deterministički: izvori, činjenice, brand kit, predlošci, render, zvuk i video; ponovno izvođenje koristi spremljene odgovore. Varira: formulacije i izbor koncepta u novom izvođenju, aktualne cijene na webu, Instagram uzorak. Hashevi zahtjeva neovisni su o platformi (CRLF/LF).

## Testovi

```powershell
dotnet test
```

66 testova: provjera činjenica i izračuna, pravila Instagrama, JSON sheme, hash zahtjeva, interaktivni brifing, sigurna isporuka (bez gubitka slika i videa), tipografija (lomljenje, jedinice, jednoslovne riječi), izrez proizvoda i sjene, zvuk (trajanje, glasnoća, vrhovi, rezovi na dobi, provjera MP4-a), neprekinuta animacija na rezovima, parsiranje JSON-LD/CSS/galerije.

## Struktura

```
src/AiRecept/      Core (pipeline, stanje), Llm (Anthropic + agent bridge), Research, Rendering (SkiaSharp), Audio (podloga reela i njezina provjera), Review (FactGuard), Phases, Images
prompts/           promptovi kao Markdown predlošci (system, analysis, plan, production, review, revision)
examples/          demo brif + Instagram opažanja + snimke
runs/gymbeam-hr/   cijelo demo izvođenje sa svim međurezultatima
tests/             xUnit testovi
docs/              PDF s uputama i osvrtom (+ HTML izvor)
```
