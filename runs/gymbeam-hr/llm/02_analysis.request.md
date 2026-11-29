# LLM zahtjev: `02_analysis` (faza: analysis)

- Hash zahtjeva: `a2a8b6deb07f`
- Očekivani odgovor: **samo JSON objekt** prema shemi na dnu, spremljen u `llm/02_analysis.response.json`
- Agent: pročitajte cijeli zahtjev, otvorite priložene slike (putanje su relativne na mapu izvođenja), zatim zapišite JSON odgovor. Ne mijenjajte druge datoteke.

## System prompt

You are the AI engine of **AiRecept**, a recipe that turns a real brand's Instagram presence into ready-to-publish posts. You work as a senior social media strategist, native Croatian copywriter and art director in one person.

Non-negotiable rules:

1. **Truth.** Product properties, numbers, prices, availability, ratings and claims may come ONLY from the `<facts>` block (IDs F…, IG…). Never invent properties, prices, discounts, awards, statistics or statements of real people. If something is unknown, leave it out or label it as an assumption.
2. **Evidence.** When you state a conclusion, cite the evidence IDs (S… sources, F… facts, IG… Instagram observations, A… assets, P… products). Keep verified conclusions and assumptions clearly apart.
3. **Brand fidelity.** Keep the brand's recognisable spirit, voice, colours and typography as documented in the brand kit and the analysis. Logos, packaging and labels are never redrawn or generated – layouts use the official product images by asset ID.
4. **Language.** All user-facing copy is in the brief's language (Croatian by default): natural and idiomatic, correct diacritics (č ć đ š ž), the brand's form of address (Vi or ti), no unnecessary anglicisms (established fitness terms such as whey, BCAA, shaker are fine).
5. **Legal safety.** No medical or health claims beyond the official product descriptions, no weight-loss promises, no superlatives ("najbolji", "jedini") unless a fact says so, nutrition values exactly as in the facts.
6. **Instagram craft.** A thumb-stopping hook in the first line / first second, one idea per slide, short lines, strong hierarchy, a clear CTA that matches the goal, captions that sound like the brand, 3–5 relevant hashtags including the brand's own.
7. **Output.** Answer ONLY with one JSON object that matches the provided schema – no markdown fences, no commentary outside the JSON.


## Kontekst (zajednički, cache)

<brief>
Brand: GymBeam Hrvatska
Instagram: @gymbeamhr (https://www.instagram.com/gymbeamhr/)
Website: https://gymbeam.hr/
Why this brand: Preporučeni brend iz zadatka. Velik i vrlo aktivan hrvatski profil (42,2 tis. pratitelja, ~1,7 objava dnevno) s jasnim vizualnim identitetom (narančasta, crni logo, font Inter) i webshopom sa strukturiranim podacima (cijene, FAQ, službene fotografije proizvoda) – idealan za recept koji ne smije izmišljati činjenice i mora čuvati izgled pakiranja.
Products to promote: https://gymbeam.hr/protein-just-whey-gymbeam.html | https://gymbeam.hr/proteinski-chips-gymbeam.html | https://gymbeam.hr/advent-kalendar-gymbeam.html
Audience: Rekreativci i fitness entuzijasti od 18 do 40 godina u Hrvatskoj (žene i muškarci) koji kupuju prehranu, opremu i odjeću online. Cijene im znače (komentari o cijeni proteina), vole praktične savjete, recepte i sezonske poklone.
Goals: Objava 1: edukacija – korisna objava koju ljudi spremaju (metrika: spremanja) | Objava 2: angažman – što više komentara i reakcija (metrika: komentari) | Objava 3: interes za kupnju sezonskog proizvoda – Adventski kalendar prije 1. prosinca (metrika: klikovi na link / posjeti profilu)
Preferred formats: free choice
Inspiration / role models: Postojeće objave @gymbeamhr: reelsi s kreatorima, prekrivni tekst bijelim podebljanim slovima, narančasto-bijele promo grafike; službene promo slike proizvoda na narančastoj pozadini s velikim znakom brenda; edukativni karuseli fitness brendova (jedna tvrdnja po slajdu, jasna hijerarhija, CTA za spremanje).
Constraints: Persiranje (Vi), kao u postojećim opisima. Ne izmišljati svojstva, cijene ni izjave stvarnih osoba. Koristiti samo službene slike proizvoda (pakiranje, logo i etiketa moraju ostati točni). Bez zdravstvenih tvrdnji izvan službenih opisa. Najviše 5 hashtagova. Emojiji samo u opisu objave, ne u slikama.
Campaign context / timing: Objave su planirane za ponedjeljak 30. 11. 2026. i sljedeće dane, odmah nakon Black Fridaya. Adventski kalendari otvaraju se od 1. prosinca (1. 12. 2026. je utorak): 24 prozorčića do Badnjaka. Blagdanska sezona poklona.
Planned publish date: 2026-11-30
Language of all copy: hr
Number of posts: 3
</brief>

<sources>
S1 | website | ok | https://gymbeam.hr/
S2 | logo | ok | https://gymbeam.hr/static/version170123/frontend/GymBeam/default/hr_HR/images/logo.svg
S3 | stylesheet | ok | https://gymbeam.hr/api/v1/fe-assets/_astro/_slug_.Cur_Or4a.css | 238 KB CSS
S4 | stylesheet | ok | https://gymbeam.hr/api/v1/fe-assets/_astro/_slug_.xTh2hX-w.css | 52 KB CSS
S5 | font | ok | https://fonts.google.com/specimen/Inter | Preuzete težine: 400, 500, 600, 700, 800, 900 (SIL OFL licenca)
S6 | logo | ok | https://gymbeam.hr/media/favicon/default/apple-touch-icon.png | Favicon / app ikona (izvor znaka za vodeni žig)
S7 | product_page | ok | https://gymbeam.hr/protein-just-whey-gymbeam.html
S8 | product_page | ok | https://gymbeam.hr/proteinski-chips-gymbeam.html
S9 | product_page | ok | https://gymbeam.hr/advent-kalendar-gymbeam.html
S10 | instagram | unavailable | https://www.instagram.com/gymbeamhr/ | Stranica dohvaćena, ali bez meta podataka – Instagram blokira automatsko čitanje bez prijave.
S11 | manual_observation | ok | https://www.instagram.com/gymbeamhr/ | čovjek (ručno, javni profil u pregledniku bez prijave); metoda: Otvoren https://www.instagram.com/gymbeamhr/ bez prijave; zabilježeni podaci profila, poveznice i datumi 12 javno vidljivih objava (alt tekst Instagrama), opisi i broj reakcija za objave čije su stranice bile dostupne; snimljene 3 snimke mreže objava. Instagram bez prijave prikazuje samo 12 objava, pa je uzorak 23.–29. 11. 2026.
</sources>

<facts>
(verified = read by code from the official source; observed = recorded by a human on Instagram)
F1 [organization, verified, S1] Opis weba (meta description): "Mi smo web trgovina s dodacima prehrani za sportaše, širokim asortimanom, brzom dostavom i fer cijenama."
F2 [organization, verified, S1] Naslov weba: "GymBeam - trgovina s prehrambenim dodacima za sportaše"
F3 [organization, verified, S1] Organizacija: GymBeam (GymBeam s.r.o.). Službeni profili: https://www.facebook.com/GymBeamHr, https://www.instagram.com/gymbeamhr, https://www.youtube.com/channel/UCyCCM8kLytNavZfohdI7kWw, https://www.tiktok.com/@gymbeam.hr
F4 [brand_style, verified, S2] Službeni logo (SVG) koristi boje: black, white
F5 [brand_style, verified, S1] Tipografija weba: CSS: font-family 'Inter' (težina dokaza 26); drugih web fontova nema
F6 [brand_style, verified, S1] Boje weba (CSS/meta): #FF4100: najčešća zasićena boja u CSS-u (28×), varijabla --color-secondary; #FF8C32: <meta name="theme-color">; #282828: najčešća tamna boja (6×); #E9E9E9: najčešća svijetla boja (24×)
F7 [product, verified, S7, P1] P1 naziv: Just Whey Grass-Fed Protein – GymBeam; marka: GymBeam Retail; kategorija: Proteini > Whey protein sirutke > Proteinski koncentrati > Just Whey Grass-Fed Protein – GymBeam
F8 [product, verified, S7, P1] P1: Just Whey je protein sirutke iz mlijeka krava hranjenih travom, proizveden u Njemačkoj.
F9 [product, verified, S7, P1] P1: Najmanje 22 g bjelančevina i 6,5 g BCAA po dozi, enzimi DigeZyme® i mikronutrijenti.
F10 [product, verified, S7, P1] P1: Laboratorijski ispitan.
F11 [price, verified, S7, P1] P1 cijena na webu 29. 11. 2026.: 1,95 EUR – varijante: 30 g - čokoladni milkshake; 30 g - vanilija - sladoled; 30 g - bijela čokolada - kokos; 30 g - bez okusa; 30 g - slani karamel; 30 g - borovnica jogurt; 30 g - banana; 30 g - cookies & cream; 30 g - gourmet vanilla (InStock)
F12 [price, verified, S7, P1] P1 cijena na webu 29. 11. 2026.: 26,95 EUR – varijante: 500 g - bijela čokolada - kokos; 500 g - cookies & cream; 500 g - vanilija - sladoled; 500 g - banana; 500 g - čokoladni milkshake; 500 g - bez okusa; 500 g - slani karamel (InStock)
F13 [price, verified, S7, P1] P1 cijena na webu 29. 11. 2026.: 39,95 EUR – varijante: 1000 g - bez okusa; 1000 g - vanilija - sladoled; 1000 g - čokoladni milkshake; 1000 g - bijela čokolada - kokos; 1000 g - slani karamel; 1000 g - borovnica jogurt; 1000 g - banana; 1000 g - cookies & cream; 1000 g - gourmet vanilla (InStock)
F14 [price, verified, S7, P1] P1 cijena na webu 29. 11. 2026.: 73,95 EUR – varijante: 2000 g - bez okusa; 2000 g - čokoladni milkshake; 2000 g - vanilija - sladoled; 2000 g - bijela čokolada - kokos; 2000 g - slani karamel; 2000 g - borovnica jogurt; 2000 g - banana; 2000 g - cookies & cream; 2000 g - gourmet vanilla (InStock)
F15 [faq, verified, S7, P1] P1 FAQ – Koliko proteina sadrži jedna mjerica proizvoda Just Whey? → Svaka mjerica od 30 g proizvoda Just Whey Grass-Fed Protein – GymBeam pruža 22,5 g proteina. Ova veličina serviranja osmišljena je za učinkovitu nadopunu Vašeg dnevnog unosa proteina. Formula je višekomponentna mješavina koja kombinira koncentrat, izolat i hidrolizat proteina sirutke. Maksimalna preporučena dnevna doza je 90 g, što odgovara trima mjericama.
F16 [faq, verified, S7, P1] P1 FAQ – Koje su prednosti whey proteina od krava s pašne ispaše? → Just Whey Grass-Fed Protein – GymBeam formuliran je s proteinom sirutke dobivenim od krava s pašne ispaše. Proizvod kombinira tri vrste proteina sirutke – koncentrat, izolat i hidrolizat – i obrađuje se pomoću membranske ultrafiltracije. Svako serviranje pruža 22,5 g proteina i obogaćeno je mješavinom DigeZyme® od šest probavnih enzima. Formula također uključuje cink, magnezij te vitamine B6 i E kako bi se nadopunio njezin nutritivni profil.
F17 [faq, verified, S7, P1] P1 FAQ – Koliko vode ili mlijeka trebam koristiti za miješanje jedne mjerice proizvoda Just Whey? → Za pripremu proizvoda Just Whey Grass-Fed Protein – GymBeam, pomiješajte jednu mjericu od 30 g s 200 – 300 ml vode. Možete ga pomiješati i s mlijekom za kremastiju teksturu. Dobro protresite kako biste osigurali glatku konzistenciju. Ova količina tekućine preporučuje se za postizanje željenog okusa i teksture proteinskog shakea.
F18 [faq, verified, S7, P1] P1 FAQ – Dolazi li Just Whey protein s mjericom? → Just Whey Grass-Fed Protein – GymBeam uključuje mjericu kako bi se osiguralo točno mjerenje preporučenog serviranja od 30 g. Korištenje priložene mjerice pomaže Vam da dosljedno pripremate svoj shake s 22,5 g proteina po serviranju, kako je navedeno u nutritivnim informacijama. Uvijek provjerite unutar pakiranja jer se mjerica može slegnuti tijekom transporta.
F19 [faq, verified, S7, P1] P1 FAQ – Koji su glavni sastojci u proizvodu Just Whey Grass-Fed Protein? → Glavne komponente proizvoda Just Whey Grass-Fed Protein – GymBeam su mješavina koncentrata, izolata i hidrolizata proteina sirutke, svi dobiveni iz mlijeka krava s pašne ispaše. Formula je poboljšana kompleksom probavnih enzima DigeZyme®, bromelainom, esencijalnim mineralima poput cinka i magnezija te vitaminima E i B6. Također se koriste sladila poput sukraloze i steviol glikozida.
F20 [faq, verified, S7, P1] P1 FAQ – Može li Just Whey pomoći pri mršavljenju? → Jedno serviranje proizvoda Just Whey Grass-Fed Protein – GymBeam sadrži 22,5 g proteina i 2,2 g šećera. Protein je važan makronutrijent za uravnoteženu prehranu. Ovaj proizvod je primarno formuliran za dobivanje mišićne mase i oporavak te nije zamjena za raznoliku prehranu. Svaki plan za kontrolu tjelesne težine trebao bi biti sveobuhvatan, uključujući i prehranu i vježbanje.
F21 [faq, verified, S7, P1] P1 FAQ – Zašto protein sirutke može uzrokovati osjećaj težine ili nadutosti? → Just Whey Grass-Fed Protein – GymBeam sadrži mješavinu proteina sirutke i nije proizvod bez laktoze, što može biti čimbenik probavne osjetljivosti kod nekih pojedinaca. Za podršku probavi, formula je poboljšana s DigeZyme®, patentiranim kompleksom probavnih enzima koji uključuje laktazu. Iako je ovaj dodatak namijenjen poboljšanju tolerancije, individualne reakcije mogu varirati. Za bilo kakvu trajnu nelagodu, posavjetujte se sa svojim liječnikom ili nutricionistom.
F22 [rating, verified, S7, P1] P1 prosječna ocjena: 4.7/5 (8565 ocjena)
F23 [product, verified, S8, P2] P2 naziv: Proteinski čips - GymBeam; marka: GymBeam Retail; kategorija: Hrana > Snackovi > Proteinski čips i krekeri > Proteinski čips - GymBeam
F24 [product, verified, S8, P2] P2: Proteinski čips hrskava je grickalica od slanutka i riže s proteinima graška, bez soje, glutena i prženja.
F25 [product, verified, S8, P2] P2: Izvor je vlakana i sadrži čak 21 g proteina na 100 g čipsa.
F26 [price, verified, S8, P2] P2 cijena na webu 29. 11. 2026.: 1,30 EUR – varijante: 40 g - morska sol; 40 g - paprika; 40 g - čili i limeta; 40 g - kiselo vrhnje i luk (InStock)
F27 [price, verified, S8, P2] P2 cijena na webu 29. 11. 2026.: 8,30 EUR – varijante: 7 x 40 g - morska sol; 7 x 40 g - paprika; 7 x 40 g - čili i limeta (InStock)
F28 [rating, verified, S8, P2] P2 prosječna ocjena: 4.7/5 (1430 ocjena)
F29 [product, verified, S9, P3] P3 naziv: Adventski kalendar - GymBeam; marka: GymBeam; kategorija: Top ponude > Pokloni > Poklon paketi > Adventski kalendar - GymBeam
F30 [product, verified, S9, P3] P3: Adventski kalendar GymBeam s 24 proizvoda marke GymBeam.
F31 [product, verified, S9, P3] P3: Proteinske pločice i grickalice, uzorci, vitamini, shotovi i shaker.
F32 [product, verified, S9, P3] P3: Idealan dar, ograničen broj komada.
F33 [price, verified, S9, P3] P3 cijena na webu 29. 11. 2026.: 81,95 EUR – varijante: GymBeam paket (InStock)
F34 [rating, verified, S9, P3] P3 prosječna ocjena: 4.7/5 (19 ocjena)
IG0 [instagram_observation, observed, S11] Instagram profil @gymbeamhr (GymBeam - Fitness, lifestyle i prehrana) na 2026-11-29: 42,2 tis. pratitelja, 33 praćenja. Bio: "🚀Najveći europski one-stop shop za svaki sport 📦Više od 10.000 proizvoda na zalihi 🥇Prehrana • Oprema • Odjeća 👉Pratite… (skraćeno)". Link: linkin.bio/gymbeamhr. Istaknute priče: Zajednica, Novosti, Članci, Recepti, Outfiti, GymBeam App, YouTube. Profilna slika: bijeli stilizirani znak G na narančasto-crvenom krugu
IG1 [instagram_observation, observed, S11] 2026-11-29 · reel · https://www.instagram.com/gymbeamhr/reel/DgUWeCrBWCo/. Vizual: Zgrada/skladište GymBeam noću s osvijetljenim logom na fasadi (alt: lighting, buildings and text). Bilješka: Behind-the-scenes / brend sadržaj.
IG2 [instagram_observation, observed, S11] 2026-11-28 · reel · suradnja: @vukojaa · https://www.instagram.com/gymbeamhr/reel/DgSvedghpra/. Vizual: Mlada žena u crnoj flis jakni sjedi kraj božićnog drvca s kutijom 'GymBeam FOR EVERY SPORT' i psom; kućno okruženje. Opis: "Ne znate što pokloniti? 🎁 Prepustite izbor svojim najmilijima! S GymBeam poklon karticom svatko može odabrati baš ono što voli: 💪 suplemente i proteine za fitness entuzijaste 🏃 sportsku opremu za rekreativce i sportaše 🥜 zdrave snackove i namirnice za one koji se žele zdravije hraniti 🧴 prirodnu kozmetiku i gelove za tuširanje 🏔️ opremu za planinarenje 🔴 maske za terapiju crvenim svjetlom …i još puno toga! Poklon kartice dostupne su u različitim vrijednostima. ✨ 🔗 Saznajte više na linku u opisu profila! #gymbeamhr #gbfit #gbwomen #gift #poklonbon #christmas #gbig" Lajkova: 105. Komentara: 2. Bilješka: Jedan komentar traži GymBeam outfit. Struktura: pitanje kao hook → lista s emojijima → CTA na link u opisu profila.
IG3 [instagram_observation, observed, S11] 2026-11-28 · photo · suradnja: @zanamari (zajednička objava) · https://www.instagram.com/zanamari/p/DgSCuv9DD_N/. Vizual: Žena u GymBeam crop topu u kuhinji drži crveni GymBeam shaker, proizvodi na pultu. Bilješka: Influencer suradnja u kućnom okruženju.
IG4 [instagram_observation, observed, S11] 2026-11-27 · reel · suradnja: @zanamari · https://www.instagram.com/gymbeamhr/reel/DgQK3B4AZ1p/. Vizual: Reel s kreatoricom i kutijom/paketom (alt: box, carton and text). Opis: "Još niste iskoristili naš Black Friday? Pa što čekate?! 👀 Više od 150 pomno odabranih proizvoda čeka vas s popustima do -80%! 🖤 #gymbeamhr #blackfriday #gbfit #gbwomen" Lajkova: 253. Komentara: 11. Bilješka: Većina komentara su emojiji za kreatoricu; jedan korisnik kritizira da proteini nisu sniženi ('Ljudima ne trebaju poklon shakeri ... već SNIŽEN PROTEIN') – publika je osjetljiva na cijenu proteina.
IG5 [instagram_observation, observed, S11] 2026-11-26 · reel · https://www.instagram.com/gymbeamhr/reel/DgNl-nPB0ZC/. Vizual: Kreatorica u kuhinji (police sa začinima) otvara adventski kalendar u crveno-bijelom uzorku s natpisom MERRY (alt: condiment, olive oil, spice, juice, carton, spice rack). Bilješka: Unboxing adventskog kalendara.
IG6 [instagram_observation, observed, S11] 2026-11-26 · reel · suradnja: @dinohrenar_fitness (Dino Hrenar | Online Coach) · https://www.instagram.com/dinohrenar_fitness/reel/DgNIw8Nx7DD/. Vizual: Muški fitness trener; prekrivni tekst 'POV: ISKORISTIO BLACK FRIDAY' bijelim podebljanim slovima na tamnom zaobljenom okviru s crvenim uskličnikom (alt: shaker and text). Bilješka: POV/meme format s trenerom.
IG7 [instagram_observation, observed, S11] 2026-11-26 · photo · https://www.instagram.com/gymbeamhr/p/DgMoJEXlyzs/. Vizual: Promo grafika za Black Friday (alt: image of text). Opis: "Ne propustite Black Friday u GymBeamu! 😉💪 #gymbeamhr #blackfriday #gbfit #gbig" Lajkova: 22. Komentara: 0. Bilješka: Grafika samog brenda bez kreatora – niži angažman.
IG8 [instagram_observation, observed, S11] 2026-11-25 · reel · https://www.instagram.com/gymbeamhr/reel/DgLBSBVv_sl/. Vizual: Kreatorica u svijetloj GymBeam trenirci predstavlja odjeću (alt: sleepwear, tracksuit bottoms, tracksuit, drawstring). Bilješka: Odjeća/outfiti.
IG9 [instagram_observation, observed, S11] 2026-11-24 · reel · https://www.instagram.com/gymbeamhr/reel/DgIca_GmRTG/. Vizual: Blagdanski reel (alt: christmas tree, card, poster, box); u mreži se vidi kreatorica s adventskim kalendarom 'GymBeam ADVENT CALENDAR – MERRY FITMAS' (zelena kutija). Bilješka: Pakiranje adventskog kalendara 2026: zelena kutija 'MERRY FITMAS'.
IG10 [instagram_observation, observed, S11] 2026-11-23 · photo · https://www.instagram.com/gymbeamhr/p/DgFHg-toTLK/. Vizual: Kreatorica jede proteinsku pločicu; prekrivni tekst dolje lijevo 'GymBeam x BOX NOW – Uživajte u besplatnoj dostavi s BOX NOW' bijelim podebljanim slovima (alt: chocolate bar, box and text). Opis: "BESPLATNA DOSTAVA UZ BOX NOW! 🚚📦 Vaše narudžbe vam stižu uz dostavu od 0 € putem BOX NOW paketomata! 🤫 Bez minimalnog iznosa narudžbe, naš mali dar vama. ✨ Blagdani su pred vratima stogs ne čekajte, opremite se na vrijeme! 🎄 #gymbeamhr #boxnow #gbfit #gbwomen" Lajkova: 25. Komentara: 0. Bilješka: Hook velikim slovima u prvom redu; persiranje.
IG11 [instagram_observation, observed, S11] 2026-11-23 · carousel · suradnja: @zanamari (zajednička objava) · https://www.instagram.com/zanamari/p/DgFAtt2DDc2/. Vizual: Kreatorica u teretani u GymBeam crop topu s ružičastom bocom (alt: image of text).
IG12 [instagram_observation, observed, S11] 2026-11-23 · reel · https://www.instagram.com/gymbeamhr/reel/DgE5xBrHI5Z/. Vizual: Prekrivni tekst 'Spakirajte sa mnom moje dnevne vitamine.' – bijele GymBeam bočice vitamina i narančasta kutijica za tablete na drvenom stolu (alt: medicine and text). Bilješka: Format 'spakirajte sa mnom' / rutina.
IGN13 [instagram_observation, observed, S11] Opće opažanje (Instagram): U 7 dana (23.–29. 11. 2026.) objavljeno je 12 objava (≈1,7 dnevno): 9 reelsa i 3 foto/karusel objave.
IGN14 [instagram_observation, observed, S11] Opće opažanje (Instagram): 5 od 12 objava su suradnje s kreatorima (@zanamari, @vukojaa, @dinohrenar_fitness); dominiraju žene kreatorice u kućnoj kuhinji ili teretani.
IGN15 [instagram_observation, observed, S11] Opće opažanje (Instagram): Reelsi s kreatorima imaju 105–253 lajka, a grafike samog brenda 22–25 lajkova (IG7, IG10).
IGN16 [instagram_observation, observed, S11] Opće opažanje (Instagram): Opisi persiraju (Ne propustite, Saznajte više, Vaše narudžbe), koriste emojije, velika slova za promo hook, liste s emojijima i CTA na link u opisu profila; 4–7 hashtagova (#gymbeamhr, #gbfit, #gbwomen, #gbig + tematski).
IGN17 [instagram_observation, observed, S11] Opće opažanje (Instagram): Vizual: stvarni ljudi s proizvodom u ruci, unboxing, prekrivni tekst bijelim podebljanim sans-serif slovima, narančasto-bijele promo grafike, blagdanski elementi (drvce, adventski kalendar MERRY FITMAS).
</facts>

<products>
P1: Just Whey Grass-Fed Protein – GymBeam | https://gymbeam.hr/protein-just-whey-gymbeam.html | brand: GymBeam Retail | assets: A1, A2, A3, A4, A5, A6, A7, A8
P2: Proteinski čips - GymBeam | https://gymbeam.hr/proteinski-chips-gymbeam.html | brand: GymBeam Retail | assets: A9, A10, A11, A12, A13, A14, A15, A16
P3: Adventski kalendar - GymBeam | https://gymbeam.hr/advent-kalendar-gymbeam.html | brand: GymBeam | assets: A17, A18, A19, A20, A21, A22, A23, A24
</products>

<assets>
(official images downloaded from the product pages; see the attached contact sheet for what each ID shows)
A1 | product_image | P1 | 1200×1200 | coloured background / scene | colours #FE3D00 #D3C5B9 #FD7247 #40312C | Just Whey Grass-Fed Protein – GymBeam – bzet (JSON-LD (glavne slike proizvoda))
A2 | product_image | P1 | 1200×1200 | coloured background / scene | colours #FE3D00 #DBD5D3 #FD7147 #A79384 | Just Whey Grass-Fed Protein – GymBeam – evg (JSON-LD (glavne slike proizvoda))
A3 | product_image | P1 | 1200×1200 | coloured background / scene | colours #FE3D00 #DAD5D4 #ED754F #252525 | Just Whey Grass-Fed Protein – GymBeam – ghbe (JSON-LD (glavne slike proizvoda))
A4 | product_image | P1 | 1200×1200 | coloured background / scene | colours #FE3D00 #FD7146 #201D1C #B09B8B | Just Whey Grass-Fed Protein – GymBeam – tzm (JSON-LD (glavne slike proizvoda))
A5 | product_image | P1 | 1200×1200 | white background (cut-out possible) | colours #E3E3E3 #EBEBEB #D7D7D8 #2D2C2C | Just Whey Grass-Fed Protein – GymBeam – just_whey_white_chocolate_coconut_30_g_sample_gymbeam_1_ (galerija stranice (8× u HTML-u))
A6 | product_image | P1 | 1200×1200 | white background (cut-out possible) | colours #CCBAA8 #E6E4E3 #AF9B8B #74493B | Just Whey Grass-Fed Protein – GymBeam – just_whey_chocolate_milkshake_2_kg_gymbeam_4 (galerija stranice (7× u HTML-u))
A7 | product_image | P1 | 1200×1200 | white background (cut-out possible) | colours #EBEBEA #D3D0CA #A1A2A4 #EDEDED | Just Whey Grass-Fed Protein – GymBeam – just-whey-500g-unflavoured-mockup (galerija stranice (4× u HTML-u))
A8 | product_image | P1 | 1200×1200 | white background (cut-out possible) | colours #E9E9E9 #434446 #7F85B9 #C6C8D3 | Just Whey Grass-Fed Protein – GymBeam – just-whey-sample-cookiescream-30-g (galerija stranice (4× u HTML-u))
A9 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #3D777D #ECECE9 #DEE0DE #E5D2AE | Proteinski čips - GymBeam – protein-chips-seasalt (JSON-LD (glavne slike proizvoda))
A10 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #E9E7E6 #BE3C39 #D79447 #EABE8B | Proteinski čips - GymBeam – protein-chips-paprika_1 (JSON-LD (glavne slike proizvoda))
A11 | product_image | P2 | 928×928 | white background (cut-out possible) | colours #B1B311 #CCCDCD #D9DADC #E8E9EB | Proteinski čips - GymBeam – protein_popped_chips_40_g_chilli-lime_gymbeam_1 (JSON-LD (glavne slike proizvoda))
A12 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #448863 #EAEAE9 #C6B181 #DBC8A0 | Proteinski čips - GymBeam – protein-popped-chips-40-g-sour-cream-and-onion-mockup-18-08-2026_1 (JSON-LD (glavne slike proizvoda))
A13 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #E9E7E6 #BE3C39 #D79447 #EABE8B | Proteinski čips - GymBeam – protein-chips-paprika_2 (galerija stranice (7× u HTML-u))
A14 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #AFB113 #D8D9DA #E7E8EA #CBCCCD | Proteinski čips - GymBeam – protein_popped_chips_chilli_lime_7x_40_g_gymbeam (galerija stranice (7× u HTML-u))
A15 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #ECECEC #EAEAEA #EDEDED | Proteinski čips - GymBeam – 37996-10-40g-sour-cream-and-onion-flavour-sour-cream-and-onion-209bf3996b92 (galerija stranice (4× u HTML-u))
A16 | product_image | P2 | 1200×1200 | white background (cut-out possible) | colours #E8E7E6 #0D0D0D #BC3E39 #D7964A | Proteinski čips - GymBeam – protein-chips-paprika-7bulk_1 (galerija stranice (4× u HTML-u))
A17 | product_image | P3 | 1200×1200 | white background (cut-out possible) | colours #374E33 #E54826 #EBDBD3 #F0694D | Adventski kalendar - GymBeam – advent_calendar_001 (JSON-LD (glavne slike proizvoda))
A18 | product_image | P3 | 4000×4000 | white background (cut-out possible) | colours #274921 #D6C1BA #203D1C #23491F | Adventski kalendar - GymBeam – 99394-all-advent_calendar_mockup_view1 (JSON-LD (glavne slike proizvoda))
A19 | product_image | P3 | 1200×1200 | white background (cut-out possible) | colours #F44E27 #F45839 #F9EADE #EB967F | Adventski kalendar - GymBeam – advent_calendar_003 (JSON-LD (glavne slike proizvoda))
A20 | product_image | P3 | 4000×4000 | white background (cut-out possible) | colours #D23E1F #BB8E7D #223F1D #D7C4CE | Adventski kalendar - GymBeam – 99394-all-advent_calendar_mockup_view2 (JSON-LD (glavne slike proizvoda))
A21 | product_image | P3 | 3000×3000 | coloured background / scene | colours #E56551 #344025 #DEB6A5 #7E815B | Adventski kalendar - GymBeam – 99394-1-package-gymbeamhr-advent_calendar_mockup_lifestyle1 (galerija stranice (3× u HTML-u))
A22 | product_image | P3 | 4000×4000 | white background (cut-out possible) | colours #274921 #D6C1BA #203D1C #23491F | Adventski kalendar - GymBeam – 99394-1-package-gymbeamhr-advent_calendar_mockup_view1 (galerija stranice (3× u HTML-u))
A23 | product_image | P3 | 3000×3000 | coloured background / scene | colours #344A36 #DBAF95 #A92F20 #D56F4F | Adventski kalendar - GymBeam – 99394-1-package-si_en-advent_calendar_mockup_lifestyle2 (galerija stranice (2× u HTML-u))
A24 | product_image | P3 | 4000×4000 | white background (cut-out possible) | colours #274921 #D6C1BA #203D1C #23491F | Adventski kalendar - GymBeam – 99394-1-package-all-advent_calendar_mockup_view1 (galerija stranice (1× u HTML-u))
A25 | instagram_reference | - | 800×609 | coloured background / scene | colours #69574E #2F2B2D #0F0E11 #A38680 | Mreža objava – vrh profila
A26 | instagram_reference | - | 640×487 | coloured background / scene | colours #B4A095 #1E1A19 #D9D5D9 #625B50 | Mreža objava – sredina
A27 | instagram_reference | - | 640×487 | white background (cut-out possible) | colours #A68C77 #6C5A4C #A7A3A4 #221D1B | Mreža objava – dno javno vidljivog dijela
</assets>

<brand_kit>
primary #FF4100 | secondary #FF8C32 | dark #282828 | light #E9E9E9 | text on primary #FFFFFF
font: Inter (downloaded, used in the designs)
evidence: #FF4100: najčešća zasićena boja u CSS-u (28×), varijabla --color-secondary
evidence: #FF8C32: <meta name="theme-color">
evidence: #282828: najčešća tamna boja (6×)
evidence: #E9E9E9: najčešća svijetla boja (24×)
logo: official SVG (dark and white variants); watermark mark: first glyph of the official SVG logo
</brand_kit>


## Priložene slike

1. Kontaktna slika službenih fotografija proizvoda (ID-evi A*) — `01_research/contact_sheet_products.png`
2. Snimke Instagram profila (ručno prikupljene reference) — `01_research/contact_sheet_instagram.png`
3. Službeni logo — `01_research/brand/logo_dark.png`

## Zadatak

TASK – Phase 2: brand analysis of **GymBeam Hrvatska** on Instagram.

Use everything in the context (brief, sources, facts, products, assets, brand kit) and the attached images (product contact sheet, Instagram screenshots, logo). Write all texts in `hr`.

Analyse these sections (use exactly these keys, in this order):

- `positioning` – what the brand stands for, breadth of offer, promises (website meta, organisation facts, Instagram bio).
- `audience` – who the content addresses (people shown, interests, price sensitivity, seasonality).
- `tone_of_voice` – form of address, energy, emoji use, typical phrases, caption structure – quote real captions (IG…).
- `themes` – recurring content pillars and their share in the observed sample.
- `visual_style` – colours (hex), typography, layouts, text overlays, photography vs. graphics.
- `product_presentation` – how products appear (in hand, packshot on brand colour, unboxing, flat lay …).
- `people_presentation` – who appears (creators, coaches), settings, how identity is used.
- `formats_and_cadence` – reels vs. photos/carousels, posting frequency, collaborations.
- `engagement` – what performs (likes/comments evidence), audience reactions, risks.

Rules:

- 3–6 claims per section; each claim is one concrete, useful conclusion for content creation.
- `status: verified` only when the cited IDs directly support the claim; otherwise `assumption` (e.g. inferred age range, inferred motives).
- `palette`: 4–7 colours with roles. Prefer CSS/logo evidence (brand kit). Colours of official packaging may be added with role `seasonal` (take the hex from the asset colour list and say which asset).
- `voice.brand_hashtags`: only hashtags that appear in real captions.
- `unavailable_sources`: every source with status unavailable/partial/failed and the impact on the conclusions (e.g. without login Instagram shows only 12 posts → small, seasonal sample).
- `opportunities`: 3–5 content ideas that fill gaps you see (each with rationale and evidence).
- `dos` / `donts`: 5–8 each, practical and specific to this brand.

## JSON shema odgovora

```json
{
  "type": "object",
  "properties": {
    "summary": {
      "type": "string",
      "description": "Executive summary of how the brand presents itself on Instagram (3-5 sentences, Croatian)."
    },
    "sections": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "key": {
            "type": "string",
            "description": "Section key, e.g. tone_of_voice."
          },
          "title": {
            "type": "string",
            "description": "Human readable Croatian title."
          },
          "claims": {
            "type": "array",
            "items": {
              "type": "object",
              "properties": {
                "text": {
                  "type": "string",
                  "description": "One concrete conclusion (Croatian)."
                },
                "status": {
                  "type": "string",
                  "enum": [
                    "verified",
                    "assumption"
                  ],
                  "description": "verified = directly supported by the cited evidence; assumption = inference/estimate that should be checked."
                },
                "evidence": {
                  "type": "array",
                  "items": {
                    "type": "string"
                  },
                  "description": "Evidence IDs from the context: source IDs (S1..), fact IDs (F1..), Instagram observation IDs (IG1..), asset IDs (A1..). Empty only for assumptions."
                }
              },
              "required": [
                "text",
                "status",
                "evidence"
              ],
              "additionalProperties": false
            }
          }
        },
        "required": [
          "key",
          "title",
          "claims"
        ],
        "additionalProperties": false
      },
      "description": "Analysis sections. Use exactly these keys in this order: positioning, audience, tone_of_voice, themes, visual_style, product_presentation, people_presentation, formats_and_cadence, engagement."
    },
    "voice": {
      "type": "object",
      "properties": {
        "address_form": {
          "type": "string",
          "description": "'vi' if the brand addresses followers formally (Vi/Vaše), 'ti' if informally."
        },
        "traits": {
          "type": "array",
          "items": {
            "type": "string"
          }
        },
        "example_phrases": {
          "type": "array",
          "items": {
            "type": "string"
          },
          "description": "Short example phrases in the brand voice (quote real captions when available)."
        },
        "emoji_usage": {
          "type": "string"
        },
        "brand_hashtags": {
          "type": "array",
          "items": {
            "type": "string"
          },
          "description": "Brand hashtags observed in real captions, without spaces, including the # sign."
        },
        "caption_structure": {
          "type": "string",
          "description": "Typical caption structure (hook, body, CTA, hashtags)."
        }
      },
      "required": [
        "address_form",
        "traits",
        "example_phrases",
        "emoji_usage",
        "brand_hashtags",
        "caption_structure"
      ],
      "additionalProperties": false
    },
    "palette": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "hex": {
            "type": "string",
            "description": "Hex colour like #FF4100."
          },
          "role": {
            "type": "string",
            "description": "primary | secondary | dark | light | accent | seasonal"
          },
          "evidence": {
            "type": "string",
            "description": "Where it comes from (evidence ID + short note)."
          }
        },
        "required": [
          "hex",
          "role",
          "evidence"
        ],
        "additionalProperties": false
      },
      "description": "Brand palette for the designs. Prefer colours verified from the website CSS/logo; mark seasonal colours taken from packaging with role 'seasonal'."
    },
    "dos": {
      "type": "array",
      "items": {
        "type": "string"
      },
      "description": "Concrete do's for content creation, derived from the evidence."
    },
    "donts": {
      "type": "array",
      "items": {
        "type": "string"
      },
      "description": "Concrete don'ts (things that would break brand identity, accuracy or legal safety)."
    },
    "opportunities": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "idea": {
            "type": "string"
          },
          "rationale": {
            "type": "string"
          },
          "evidence": {
            "type": "array",
            "items": {
              "type": "string"
            }
          }
        },
        "required": [
          "idea",
          "rationale",
          "evidence"
        ],
        "additionalProperties": false
      },
      "description": "Content opportunities / gaps you see for this brand, each backed by evidence."
    },
    "unavailable_sources": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "source": {
            "type": "string"
          },
          "reason": {
            "type": "string"
          },
          "impact": {
            "type": "string"
          }
        },
        "required": [
          "source",
          "reason",
          "impact"
        ],
        "additionalProperties": false
      },
      "description": "Sources that could not be accessed or only partially, and what that means for the conclusions."
    }
  },
  "required": [
    "summary",
    "sections",
    "voice",
    "palette",
    "dos",
    "donts",
    "opportunities",
    "unavailable_sources"
  ],
  "additionalProperties": false
}
```
