# Kontrola zahtjeva iz zadatka „Od Instagram brenda do tri gotove objave”

Svaki zahtjev iz PDF-a zadatka i gdje je ispunjen (putanje relativno na repozitorij `AiRecept/`; `D/` = `runs/gymbeam-hr/06_delivery/`).

## 1. Odaberi brend i prikupi brif

| Zahtjev | Status | Gdje |
|---|---|---|
| Stvarni brend s Instagram profilom, točan profil | ✅ GymBeam Hrvatska, https://www.instagram.com/gymbeamhr/ | `examples/gymbeam-hr/brief.json`, `D/REPORT.md`, PDF |
| Kratko objašnjenje izbora | ✅ | `brief.json → why_this_brand`, PDF (zaglavlje) |
| Interaktivni brifing (web/trgovina, proizvodi, publika, ciljevi, uzori, inspiracija) | ✅ `airecept new <run>` (bez `--brief`) | `src/AiRecept/Program.cs → Briefing.Ask()` (test: `BriefingTests`) |
| Unos poveznica i učitavanje slika (proizvodi, logo, reference) | ✅ poveznice proizvoda + datoteke (logo, product_photo, instagram_screenshot, instagram_observations) | `Briefing.Ask()`, `BriefPhase` |
| Za demonstraciju pripremljeni i predani odgovori i ulazi | ✅ | `examples/gymbeam-hr/` (brif, 12 Instagram opažanja, 3 snimke) |

## 2. Analiziraj brend i planiraj sadržaj

| Zahtjev | Status | Gdje |
|---|---|---|
| Instagram: ton, publika, teme, stil, boje, prikaz proizvoda i osoba | ✅ 9 sekcija | `D/analiza_brenda.md` |
| Činjenice iz službenog weba/webshopa | ✅ schema.org JSON-LD (cijene, opisi, FAQ, slike), CSS, logo | `D/izvori_i_cinjenice.md` (S1–S11, F1–F34) |
| Konkretne poveznice i primjeri | ✅ URL svakog izvora i 12 Instagram objava; ID dokaza uz svaku tvrdnju | `izvori_i_cinjenice.md`, `analiza_brenda.md` |
| Provjereno vs. pretpostavke | ✅ 40 provjerenih (✅) / 4 pretpostavke (⚠️) | `analiza_brenda.md` |
| Nedostupni izvori | ✅ Instagram (automatski), Insights, ostale mreže | `analiza_brenda.md → Nedostupni`, `REPORT.md` |
| 3 objave: cilj, format, koncept, obrazloženje | ✅ | `D/plan_sadrzaja.md`, `D/Objava_N_*/objava.md` |

## 3. Izradi tri gotove objave

| Zahtjev | Status | Gdje |
|---|---|---|
| Format po izboru (slika/karusel/story/reel) | ✅ karusel (8 slajdova), slika, reel (MP4 16,6 s sa zvukom) | `D/Objava_1_karusel`, `D/Objava_2_slika`, `D/Objava_3_reel-video` |
| Jasno označene objave 1, 2, 3 | ✅ | nazivi mapa i datoteka, `preview.html` |
| Završne slike/video + pripadajući tekstovi | ✅ PNG 1080×1350 / 1080×1920, MP4 H.264 + AAC stereo (−14 LUFS), opis + hashtagovi, alt tekst | `opis_objave.txt`, `alt_tekst.txt` |
| Karusel: svi slajdovi redom | ✅ `objava1_slajd_01…08.png` | `D/Objava_1_karusel` |

## 4. Provjeri i doradi

| Zahtjev | Status | Gdje |
|---|---|---|
| Vlastita kreativnost uz prepoznatljiv duh, stil i boje brenda | ✅ #FF4100, bijeli logo, Inter, znak iz logotipa; sezonska zelena s pakiranja; originalna glazbena podloga reela s rezovima na dobu | `analiza_brenda.md → Paleta`, objave, `src/AiRecept/Audio` |
| Logo, proizvod, pakiranje i etiketa točni i konzistentni | ✅ službene slike, izrezane kodom (nikad generirane); aktualno pakiranje MERRY FITMAS | `ImageOps.CutOutWhiteBackground`, `provjera_i_dorada.md` |
| Osobe – identitet (opcionalno) | ✅ osobe se ne koriste (nema rizika identiteta) | `plan_sadrzaja.md` |
| Bez izmišljenih svojstava, cijena i izjava | ✅ FactGuard (brojke s jedinicama + deklarirani izračuni), rizične tvrdnje, bez citata osoba | `src/AiRecept/Review/Checks.cs`, `provjera_i_dorada.md` |
| Demonstracija, bez objave | ✅ | — |

## Recept koji možemo ponoviti

| Zahtjev | Status | Gdje |
|---|---|---|
| Stvarno dostupni AI alati/modeli | ✅ Claude Opus 5.5 (Anthropic C# SDK ili Claude Code); opcionalno gpt-image-1 / Gemini | `Llm/`, `Images/` |
| Izvršiv kod koji poziva AI; može se pokrenuti postupak (ne samo rezultati) | ✅ `dotnet run --project src/AiRecept -- run <run>` | `README.md`, `AGENT.md` |
| GitHub kod ili ZIP | ✅ privatni repozitorij https://github.com/Jure135/airecept-gymbeam (pristup na zahtjev) + `AiRecept.zip` | `README.md`, PDF |
| Faze: brif/ulazi, analiza, plan, izrada, provjera i isporuka | ✅ 7 faza | `airecept phases`, `README.md`, PDF §2 |
| Za svaku fazu ulaz, rad i rezultat | ✅ | `IPhase.Input/Work/Output`, `D/REPORT.md` |
| Ključni međurezultati (analiza, plan, promptovi) | ✅ + specifikacije, render izvještaji, cijeli LLM trag | `runs/gymbeam-hr/0*_*/`, `D/llm_trace/`, `D/promptovi/` |
| Nastavak od spremljene faze | ✅ stanje `run.json`, cache odgovora po hashu, `--from <faza>`; renderi koji nedostaju ponovno se izrade, a isporuka se zamjenjuje tek potpunom novom | `Core/Pipeline.cs`, `Llm/LlmGateway.cs`, `Phases/DeliverPhase.cs` (test: `DeliveryTests`) |

## Što predaješ

| Zahtjev | Status | Gdje |
|---|---|---|
| Tri objave: mediji, tekstovi, format, cilj, obrazloženje | ✅ | `D/Objava_N_*` (+ `objava.md`), `preview.html` |
| Instagram profil, izvori, ulazne reference | ✅ | `REPORT.md`, `izvori_i_cinjenice.md`, `examples/gymbeam-hr/` |
| Stvarno korišten recept: promptovi + kod | ✅ | `prompts/`, `src/`, `runs/gymbeam-hr/llm/` |
| Početni prompt/naredba, alati i modeli, postavke, ljudske radnje | ✅ | `README.md`, `AGENT.md` (početni prompt za Claude Code), `appsettings.json`, `D/manifest.json`, PDF §1/§5 |
| Bez ovisnosti o nepredanom razgovoru / neobjašnjenim doradama | ✅ svi zahtjevi i odgovori modela su predani; dorade su zabilježene po krugovima | `llm/`, `05_review/review.md` |
| Kratki PDF (1–2 str.): pokretanje, faze, odluke, provjera, ograničenja, vrijeme, primjer dorade | ✅ 2 stranice | `docs/Upute_i_osvrt.pdf` (izvor: `docs/upute_i_osvrt.html`) |
| Bez ključeva i lozinki; primjer konfiguracije bez ključeva | ✅ | `appsettings.example.json`, `.env.example` |
| Što može varirati i što treba za ponovno izvršavanje | ✅ | PDF §5, `README.md → Ponovljivost`, `REPORT.md` |
| Prijedlog unapređenja: učenje iz komentara, odobrenja i rezultata (podaci, promjene, provjera) | ✅ | PDF §7 |
| Odvojiti vrijeme rada od čekanja na generiranje | ✅ | PDF §6, `REPORT.md` (vrijeme modela po pozivu, render/video) |
