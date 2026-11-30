# AiRecept – izvještaj izvođenja `gymbeam-hr`

**Brend:** GymBeam Hrvatska · **Instagram:** https://www.instagram.com/gymbeamhr/ · **Web:** https://gymbeam.hr/

**Zašto ovaj brend:** Preporučeni brend iz zadatka. Velik i vrlo aktivan hrvatski profil (42,2 tis. pratitelja, ~1,7 objava dnevno) s jasnim vizualnim identitetom (narančasta, crni logo, font Inter) i webshopom sa strukturiranim podacima (cijene, FAQ, službene fotografije proizvoda) – idealan za recept koji ne smije izmišljati činjenice i mora čuvati izgled pakiranja.

## Modeli, alati i postavke

- LLM: **agent** · model `claude-opus-5-5 via Claude Code (agent bridge)` · effort `high` · strukturirani JSON izlaz (shema iz C# modela)
- Slike: **procedural** (proizvodi, logo i tekst se uvijek komponiraju iz službenih asseta)
- Render: SkiaSharp (C#), font `Inter` · video: ffmpeg (H.264 + AAC) · zvuk: podloga složena u kodu (`Audio/Soundtrack.cs`) · .NET 8.0.22

## Faze recepta (ulaz → rad → izlaz) i vrijeme

| Faza | Ulaz | Što radi | Izlaz | Rad računala (zadnje izvođenje) | Čekanje API modela |
|---|---|---|---|---|---|
| Faza 0 · Brif i ulazi | Odgovori interaktivnog brifinga ili brief.json + lokalne reference (logo, fotografije proizvoda, snimke Instagrama, bilješke). | Provjerava obavezna polja i URL-ove, kopira reference u mapu izvođenja. | `00_brief/brief.json + 00_brief/inputs/*` | 0.0 s | 0.0 s |
| Faza 1 · Prikupljanje izvora i činjenica | brief.json (web, proizvodi, Instagram, reference). | Dohvaća web i stranice proizvoda, čita JSON-LD (cijene, opisi, FAQ, slike), CSS (boje, font), logo i favicon, preuzima slike proizvoda, bilježi dostupnost Instagrama i ručna opažanja. | `01_research/research.json (izvori S*, činjenice F*/IG*, proizvodi P*, asseti A*, brand kit) + facts.md + kontaktne slike.` | 11.0 s | 0.0 s |
| Faza 2 · Analiza brenda | brief.json + research.json (izvori, činjenice, brand kit) + kontaktne slike proizvoda i Instagram objava. | Model analizira ton, publiku, teme, stil, boje, prikaz proizvoda i osoba; svaka tvrdnja je označena kao provjerena (s ID-em dokaza) ili pretpostavka. | `02_analysis/brand_analysis.json + brand_analysis.md` | 0.1 s | 0.0 s |
| Faza 3 · Plan sadržaja | brief + research + brand_analysis.json | Model predlaže tri objave: cilj, format, koncept, obrazloženje, proizvodi i činjenice na kojima se temelje, okvirni slajdovi i CTA. | `03_plan/content_plan.json + content_plan.md` | 0.2 s | 0.0 s |
| Faza 4 · Izrada objava | content_plan.json + brand_analysis.json + činjenice + asseti (službene slike proizvoda, logo, font). | Za svaku objavu model piše konačne tekstove slajdova, opis, hashtagove, alt tekst i art direkciju (predložak, pozadina, slike proizvoda); kod renderira PNG slajdove (1080×1350 / 1080×1920) i MP4 sa zvukom za reel. | `04_create/post_N/spec.json, slide_XX.png, reel.mp4, caption.txt, alt_text.txt, render_report.json` | 109.7 s | 0.0 s |
| Faza 5 · Provjera i dorada | spec.json + renderirani slajdovi + činjenice + analiza; opcionalno 05_review/human_feedback.json | Kod provjerava brojeve/cijene naspram činjenica, pravila Instagrama, kontrast, prelijevanje teksta i sigurne zone; model vizualno ocjenjuje slajdove i vraća ispravljenu specifikaciju; ponovno renderiranje; ljudsko odobrenje ili komentar; završni reel i mjerenje njegova zvuka. | `05_review/review.json + review.md (ocjene, problemi, popravci, odobrenja)` | 104.4 s | 0.0 s |
| Faza 6 · Isporuka | Sve prethodne faze. | Slaže Objava_1..3 (mediji + opis + alt tekst + obrazloženje), preview.html (izgled kao na Instagramu), REPORT.md, izvore, promptove i trag svih LLM poziva. Renderi koji nedostaju prvo se ponovno izrade, a prethodna isporuka zamjenjuje se tek potpunom novom. | `06_delivery/ (spremno za predaju)` | 0.4 s | 0.0 s |

Ukupno vrijeme modela (LLM; u agent načinu mjereno od zahtjeva do odgovora, po pozivu): **8.9 min** · lokalno renderiranje i video (sva izvođenja): **704.1 s**. U agent načinu tokeni nisu dostupni (0).

## LLM pozivi

| Poziv | Faza | Provider / model | Status | Ulaz tok. | Izlaz tok. | Cache read | Trajanje |
|---|---|---|---|---|---|---|---|
| `02_analysis` | analysis | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 135.9 s |
| `03_plan` | plan | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 73.5 s |
| `04_create_post1` | create | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 72.2 s |
| `04_create_post2` | create | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 85.0 s |
| `04_create_post3` | create | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 61.2 s |
| `05_review_post1_r1` | review | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 44.8 s |
| `05_review_post1_r2` | review | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 13.8 s |
| `05_review_post2_r1` | review | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 10.7 s |
| `05_review_post3_r1` | review | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 24.0 s |
| `05_review_post3_r2` | review | agent / claude-opus-5-5 via Claude Code (agent bridge) | ok | 0 | 0 | 0 | 11.1 s |

Puni zahtjevi i odgovori: `llm_trace/` (svaki `*.request.md` je točan prompt, `*.response.json` odgovor).

## Izvori

| ID | Vrsta | Status | URL | Napomena |
|---|---|---|---|---|
| S1 | website | Ok | https://gymbeam.hr/ |  |
| S2 | logo | Ok | https://gymbeam.hr/static/version170123/frontend/GymBeam/default/hr_HR/images/logo.svg |  |
| S3 | stylesheet | Ok | https://gymbeam.hr/api/v1/fe-assets/_astro/_slug_.Cur_Or4a.css | 238 KB CSS |
| S4 | stylesheet | Ok | https://gymbeam.hr/api/v1/fe-assets/_astro/_slug_.xTh2hX-w.css | 52 KB CSS |
| S5 | font | Ok | https://fonts.google.com/specimen/Inter | Preuzete težine: 400, 500, 600, 700, 800, 900 (SIL OFL licenca) |
| S6 | logo | Ok | https://gymbeam.hr/media/favicon/default/apple-touch-icon.png | Favicon / app ikona (izvor znaka za vodeni žig) |
| S7 | product_page | Ok | https://gymbeam.hr/protein-just-whey-gymbeam.html |  |
| S8 | product_page | Ok | https://gymbeam.hr/proteinski-chips-gymbeam.html |  |
| S9 | product_page | Ok | https://gymbeam.hr/advent-kalendar-gymbeam.html |  |
| S10 | instagram | Unavailable | https://www.instagram.com/gymbeamhr/ | Stranica dohvaćena, ali bez meta podataka – Instagram blokira automatsko čitanje bez prijave. |
| S11 | manual_observation | Ok | https://www.instagram.com/gymbeamhr/ | čovjek (ručno, javni profil u pregledniku bez prijave); metoda: Otvoren https://www.instagram.com/gymbeamhr/ bez prijave; zabilježeni podaci profila, poveznice i datumi 12 javno vidljivih objava (alt tekst Instagrama), opisi i broj reakcija za objave čije su stranice bile dostupne; snimljene 3 snimke mreže objava. Instagram bez prijave prikazuje samo 12 objava, pa je uzorak 23.–29. 11. 2026. |

Nedostupni ili djelomični izvori i utjecaj na zaključke:
- **Instagram – automatsko čitanje (S10)** – Bez prijave Instagram kodu ne vraća meta podatke ni objave. → Podaci o objavama prikupljeni su ručno (S11); recept u produkciji može koristiti službeni Instagram Graph API uz pristup računu brenda.
- **Instagram – ručna opažanja (S11)** – Bez prijave vidljivo je samo 12 objava (23.–29. 11. 2026.), a opisi i reakcije zabilježeni su za 4 objave. → Uzorak je mali i sezonski (Black Friday, Božić); zaključci o temama i angažmanu su indikativni, ne statistički.
- **Instagram Insights (doseg, spremanja, dijeljenja)** – Dostupno samo vlasniku računa. → Angažman je procijenjen samo iz javnih lajkova i komentara; učinkovitost spremanja i dijeljenja nije mjerljiva.
- **Facebook, TikTok i YouTube (F3)** – Nisu analizirani u ovom izvođenju. → Zaključci se odnose samo na Instagram i službeni web.

## Analiza brenda (sažetak)

GymBeam Hrvatska predstavlja se kao energičan „one-stop shop” za svaki sport (prehrana, oprema, odjeća) s narančastom #FF4100, crnim logotipom i fontom Inter kao prepoznatljivim znakovima. Profil je izrazito „ljudski”: većina objava su reelsi s kreatoricama i trenerima u kućnoj kuhinji ili teretani, uz povremene narančasto-bijele promo grafike. Opisi persiraju, energični su, puni emojija i uvijek vode na link u opisu profila. U promatranom tjednu (23.–29. 11. 2026.) dominiraju prodajne i blagdanske teme (Black Friday, pokloni, adventski kalendar, besplatna dostava), dok edukacije o proizvodima gotovo nema. Reakcije snažno ovise o kreatorima (105–253 lajka) u odnosu na grafike samog brenda (22–25 lajkova), a komentara je malo.

Tvrdnji: 44 (provjereno 40, pretpostavki 4). Detalji: `analiza_brenda.md`.

## Tri objave

### Objava 1 – Što je zapravo u jednoj mjerici? – vodič za Just Whey

- Format: **karusel** · cilj: **edukacija** · metrika: spremanja (saves), zatim dijeljenja
- Obrazloženje: U feedu nema edukacije iako web FAQ nudi bogat i provjeren sadržaj, a istaknute priče „Članci” i „Recepti” pokazuju da publika to traži [IGN13, IG0, F15–F19]. Publika je osjetljiva na cijenu proteina pa izračun cijene po mjerici iz službenih podataka daje argument vrijednosti bez izmišljanja popusta [IG4, F13, F14]. Narančasto-bijele grafike s velikim brojevima produžuju postojeći stil brenda, ali s jačim hookom i razlogom za spremanje [IGN15, IG7].
- Datoteke: `Objava_1_karusel/` (8 slika)
- Provjera: brend 9/10, čitljivost 9/10, proizvod 9/10, tekst 9/10, cilj 9/10 · automatski: sve provjere prošle (neinteraktivno izvođenje – ljudsko odobrenje preko human_feedback.json)

### Objava 2 – Koji okus birate? – proteinski čips A/B/C/D

- Format: **slika** · cilj: **angažman (komentari/reakcije)** · metrika: komentari
- Obrazloženje: Grafike brenda imaju samo 22–25 lajkova i gotovo nula komentara jer ne postavljaju pitanje [IGN15, IG7, IG10]; jednostavan odabir daje razlog za komentar i signal algoritmu. Čips je zabavan, pristupačan proizvod (1,30 € za 40 g) s ocjenom 4,7/5, savršen za razgovor bez prodajnog pritiska koji publika kritizira [F26, F28, IG4].
- Datoteke: `Objava_2_slika/` (1 slika)
- Provjera: brend 9/10, čitljivost 9/10, proizvod 9/10, tekst 9/10, cilj 9/10 · automatski: sve provjere prošle (neinteraktivno izvođenje – ljudsko odobrenje preko human_feedback.json)

### Objava 3 – 24 dana, 24 iznenađenja – adventski kalendar prije 1. prosinca

- Format: **reel (video)** · cilj: **interes za kupnju** · metrika: klikovi na link u opisu profila i posjeti profilu
- Obrazloženje: Reels je dominantan format profila (9 od 12 objava) i adventski kalendar je već u fokusu (unboxing reelsi IG5, IG9), pa reel produžuje temu koju publika upravo gleda [IGN13, IG5, IG9]. Službeni opis daje gotovu priču s jasnim rokom i razlogom za kupnju – 24 proizvoda, sadržaj, „idealan dar, ograničen broj komada” [F30, F31, F32]. Blagdanski zeleno-narančasti vizual preuzet je s aktualnog pakiranja, a CTA prati brendov „link u opisu profila” [A18, IG2].
- Datoteke: `Objava_3_reel-video/` (5 slika + MP4) · zvuk: AAC stereo 48 kHz, −14,1 LUFS, vršna razina −1,5 dBTP
- Provjera: brend 9/10, čitljivost 9/10, proizvod 9/10, tekst 9/10, cilj 9/10 · automatski: sve provjere prošle (neinteraktivno izvođenje – ljudsko odobrenje preko human_feedback.json)

## Ponovljivost

- **Isto pri ponavljanju:** izvori, činjenice, brand kit (boje, font, logo), predlošci i render – deterministički; ponovno pokretanje istog izvođenja koristi spremljene odgovore (hash zahtjeva).
- **Može varirati:** formulacije, izbor koncepta/predloška i rasporeda u novom izvođenju (LLM), aktualne cijene i dostupnost na webu, Instagram opažanja.
- **Potrebno za ponovno izvršavanje:** .NET 8 SDK, internet, `ANTHROPIC_API_KEY` (ili Claude Code u agent načinu), opcionalno ffmpeg (reel) i ključ za slikovni model; ljudska radnja: ručno zabilježiti Instagram opažanja (Instagram blokira automatsko čitanje objava) i odobriti objave.
