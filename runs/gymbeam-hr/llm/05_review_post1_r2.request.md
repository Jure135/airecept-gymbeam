# LLM zahtjev: `05_review_post1_r2` (faza: review)

- Hash zahtjeva: `d78e79251dae`
- Očekivani odgovor: **samo JSON objekt** prema shemi na dnu, spremljen u `llm/05_review_post1_r2.response.json`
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

<brand_analysis>
{
  "summary": "GymBeam Hrvatska predstavlja se kao energičan „one-stop shop” za svaki sport (prehrana, oprema, odjeća) s narančastom #FF4100, crnim logotipom i fontom Inter kao prepoznatljivim znakovima. Profil je izrazito „ljudski”: većina objava su reelsi s kreatoricama i trenerima u kućnoj kuhinji ili teretani, uz povremene narančasto-bijele promo grafike. Opisi persiraju, energični su, puni emojija i uvijek vode na link u opisu profila. U promatranom tjednu (23.–29. 11. 2026.) dominiraju prodajne i blagdanske teme (Black Friday, pokloni, adventski kalendar, besplatna dostava), dok edukacije o proizvodima gotovo nema. Reakcije snažno ovise o kreatorima (105–253 lajka) u odnosu na grafike samog brenda (22–25 lajkova), a komentara je malo.",
  "sections": [
    {
      "key": "positioning",
      "title": "Pozicioniranje",
      "claims": [
        {
          "text": "Web se predstavlja kao trgovina dodataka prehrani za sportaše sa „širokim asortimanom, brzom dostavom i fer cijenama”.",
          "status": "verified",
          "evidence": [
            "F1",
            "F2",
            "S1"
          ]
        },
        {
          "text": "Na Instagramu se pozicionira šire – kao „najveći europski one-stop shop za svaki sport” s više od 10.000 proizvoda na zalihi i tri stupa: prehrana, oprema, odjeća.",
          "status": "verified",
          "evidence": [
            "IG0"
          ]
        },
        {
          "text": "Ključni proizvodi za ovu kampanju su vlastite marke GymBeam: Just Whey Grass-Fed Protein, proteinski čips i adventski kalendar s 24 proizvoda marke GymBeam.",
          "status": "verified",
          "evidence": [
            "F7",
            "F23",
            "F29",
            "F30"
          ]
        },
        {
          "text": "Kvaliteta se može komunicirati provjerljivim činjenicama: Just Whey je proizveden u Njemačkoj, laboratorijski ispitan, a proizvodi imaju prosječnu ocjenu 4,7/5 (Just Whey iz 8565 ocjena, čips iz 1430).",
          "status": "verified",
          "evidence": [
            "F8",
            "F10",
            "F22",
            "F28"
          ]
        },
        {
          "text": "Vrijednost za novac je dio obećanja brenda („fer cijene”) i važan argument kupnje u ovoj publici.",
          "status": "assumption",
          "evidence": [
            "F1",
            "IG4"
          ]
        }
      ]
    },
    {
      "key": "audience",
      "title": "Publika",
      "claims": [
        {
          "text": "Velik dio sadržaja cilja aktivne žene: većinom nastupaju kreatorice, a opisi koriste hashtag #gbwomen.",
          "status": "verified",
          "evidence": [
            "IGN14",
            "IG2",
            "IG4",
            "IG10"
          ]
        },
        {
          "text": "Publika uključuje i ozbiljnije vježbače – online trener u POV reelu i Black Friday grafika s treningom u teretani.",
          "status": "verified",
          "evidence": [
            "IG6",
            "A26"
          ]
        },
        {
          "text": "Dio publike osjetljiv je na cijenu proteina: komentar na Black Friday reel traži sniženi protein umjesto poklon shakera.",
          "status": "verified",
          "evidence": [
            "IG4"
          ]
        },
        {
          "text": "U ovom razdoblju publika traži poklone: poklon kartice, adventski kalendar i poruka „Blagdani su pred vratima”.",
          "status": "verified",
          "evidence": [
            "IG2",
            "IG5",
            "IG9",
            "IG10"
          ]
        },
        {
          "text": "Jezgru publike čine mlađi odrasli (otprilike 18–35) koji kupuju online i prate fitness kreatore.",
          "status": "assumption",
          "evidence": [
            "IG2",
            "IG3"
          ]
        }
      ]
    },
    {
      "key": "tone_of_voice",
      "title": "Ton komunikacije",
      "claims": [
        {
          "text": "Brend dosljedno persira: „Ne propustite”, „Saznajte više”, „Vaše narudžbe vam stižu”.",
          "status": "verified",
          "evidence": [
            "IG7",
            "IG2",
            "IG10",
            "IGN16"
          ]
        },
        {
          "text": "Hook je često retoričko pitanje s emojijem: „Još niste iskoristili naš Black Friday? Pa što čekate?! \uD83D\uDC40”, „Ne znate što pokloniti? \uD83C\uDF81”.",
          "status": "verified",
          "evidence": [
            "IG4",
            "IG2"
          ]
        },
        {
          "text": "Promotivni hook piše se velikim slovima u prvom redu: „BESPLATNA DOSTAVA UZ BOX NOW! \uD83D\uDE9A\uD83D\uDCE6”.",
          "status": "verified",
          "evidence": [
            "IG10"
          ]
        },
        {
          "text": "Emojiji služe kao naglasak i kao oznake u listama (\uD83D\uDCAA \uD83C\uDFC3 \uD83E\uDD5C \uD83E\uDDF4), a opis završava CTA-om prema linku u opisu profila.",
          "status": "verified",
          "evidence": [
            "IG2",
            "IGN16"
          ]
        },
        {
          "text": "Lektura nije uvijek dosljedna (npr. „stogs” umjesto „stoga”), što je prilika za kvalitetnije, pažljivo pisane opise.",
          "status": "verified",
          "evidence": [
            "IG10"
          ]
        }
      ]
    },
    {
      "key": "themes",
      "title": "Teme i stupovi sadržaja",
      "claims": [
        {
          "text": "Prodajne akcije i pogodnosti čine trećinu uzorka (4 od 12): Black Friday i besplatna dostava putem BOX NOW paketomata.",
          "status": "verified",
          "evidence": [
            "IG4",
            "IG6",
            "IG7",
            "IG10"
          ]
        },
        {
          "text": "Blagdani i pokloni su druga velika tema: poklon kartica i dva reela s adventskim kalendarom.",
          "status": "verified",
          "evidence": [
            "IG2",
            "IG5",
            "IG9"
          ]
        },
        {
          "text": "Lifestyle s kreatorima u GymBeam odjeći (kuhinja, teretana) te rutine u formatu „spakirajte sa mnom” za vitamine.",
          "status": "verified",
          "evidence": [
            "IG3",
            "IG8",
            "IG11",
            "IG12"
          ]
        },
        {
          "text": "U uzorku od 12 objava nema nijedne edukativne objave o proizvodu (sastav, doziranje, priprema), iako web ima detaljan FAQ s tim podacima.",
          "status": "verified",
          "evidence": [
            "IGN13",
            "F15",
            "F17"
          ]
        },
        {
          "text": "Istaknute priče (Zajednica, Novosti, Članci, Recepti, Outfiti, GymBeam App) pokazuju da brend ima trajne edukativne i community stupove izvan feeda.",
          "status": "verified",
          "evidence": [
            "IG0"
          ]
        }
      ]
    },
    {
      "key": "visual_style",
      "title": "Vizualni stil",
      "claims": [
        {
          "text": "Primarna boja je #FF4100 (najčešća zasićena boja u CSS-u), sekundarna #FF8C32 (theme-color), tamna #282828 i svijetla #E9E9E9.",
          "status": "verified",
          "evidence": [
            "F6"
          ]
        },
        {
          "text": "Logo je „GymBeam” wordmark u crnoj boji (SVG); na narančastoj i tamnoj podlozi treba koristiti bijelu verziju.",
          "status": "verified",
          "evidence": [
            "F4",
            "S2"
          ]
        },
        {
          "text": "Tipografija weba je Inter; prekrivni tekst na Instagramu je bijeli podebljani sans-serif, često na tamnom zaobljenom okviru.",
          "status": "verified",
          "evidence": [
            "F5",
            "IG6",
            "IG10",
            "IG12"
          ]
        },
        {
          "text": "Službene promo slike proizvoda koriste jarko narančastu pozadinu s velikim poluprozirnim znakom „G” i bijelim naljepnicama – to je izvorni „grafički” stil brenda.",
          "status": "verified",
          "evidence": [
            "A1",
            "A2",
            "A3",
            "A4"
          ]
        },
        {
          "text": "Fotografija dominira nad grafikom: stvarni ljudi, prirodno svjetlo, kućni interijeri; grafike su rjeđe i služe za akcije.",
          "status": "verified",
          "evidence": [
            "A25",
            "A26",
            "A27",
            "IGN17"
          ]
        },
        {
          "text": "Sezonski akcent: adventski kalendar 2026 dolazi u tamnozelenoj kutiji „MERRY FITMAS” s ružičasto-bež i narančastim detaljima.",
          "status": "verified",
          "evidence": [
            "A18",
            "A20",
            "IG9"
          ]
        }
      ]
    },
    {
      "key": "product_presentation",
      "title": "Prikaz proizvoda",
      "claims": [
        {
          "text": "Proizvod je najčešće u ruci kreatora ili u unboxingu (kutija, shaker, pločica, adventski kalendar).",
          "status": "verified",
          "evidence": [
            "IG2",
            "IG3",
            "IG5",
            "IG10"
          ]
        },
        {
          "text": "Web ima čiste packshotove na bijeloj pozadini po okusima i veličinama (npr. Just Whey 2 kg čokoladni milkshake, 500 g bez okusa, čips po okusima) – pogodni za izrezivanje bez mijenjanja pakiranja.",
          "status": "verified",
          "evidence": [
            "A6",
            "A7",
            "A9",
            "A10",
            "A11",
            "A12"
          ]
        },
        {
          "text": "Glavne (JSON-LD) slike Just Wheya prikazuju promo pakete s poklonima (čarape, majice); kao neutralna slika proizvoda sugerirale bi akciju koja možda ne vrijedi.",
          "status": "verified",
          "evidence": [
            "A1",
            "A2",
            "A3",
            "A4"
          ]
        },
        {
          "text": "Prva slika adventskog kalendara (A17 „MERRY CHRISTMAS”) i otvoreni A19 prikazuju stariji dizajn; aktualno pakiranje je „MERRY FITMAS” (A18, A20, A22, A24), što potvrđuje i Instagram.",
          "status": "verified",
          "evidence": [
            "A17",
            "A19",
            "A18",
            "A20",
            "A22",
            "IG9"
          ]
        },
        {
          "text": "A15 nije fotografija proizvoda nego placeholder „COMING SOON”; čips čili i limeta (A11) ima drukčiji dizajn vrećice od ostalih okusa i mora se prikazati takav kakav je.",
          "status": "verified",
          "evidence": [
            "A15",
            "A11",
            "A9",
            "A10",
            "A12"
          ]
        }
      ]
    },
    {
      "key": "people_presentation",
      "title": "Prikaz osoba",
      "claims": [
        {
          "text": "Objave nose kreatorice (@zanamari, @vukojaa) i trener (@dinohrenar_fitness), često u GymBeam odjeći.",
          "status": "verified",
          "evidence": [
            "IGN14",
            "IG2",
            "IG3",
            "IG6"
          ]
        },
        {
          "text": "Okruženja su autentična i svakodnevna: kućna kuhinja, dnevni boravak uz božićno drvce, teretana.",
          "status": "verified",
          "evidence": [
            "IG2",
            "IG3",
            "IG5",
            "IG11"
          ]
        },
        {
          "text": "Prepoznatljivost bez osoba nose boja i znak brenda (bijeli G na narančastom krugu u profilnoj slici).",
          "status": "verified",
          "evidence": [
            "IG0"
          ]
        },
        {
          "text": "Kreatori donose doseg, ali se njihov identitet ne smije generirati ni im se smiju pripisivati izjave – objave ovog recepta zato grade na proizvodu, tipografiji i interakciji umjesto na osobama.",
          "status": "assumption",
          "evidence": []
        }
      ]
    },
    {
      "key": "formats_and_cadence",
      "title": "Formati i ritam objavljivanja",
      "claims": [
        {
          "text": "U 7 dana objavljeno je 12 objava, odnosno oko 1,7 dnevno.",
          "status": "verified",
          "evidence": [
            "IGN13"
          ]
        },
        {
          "text": "Reels je dominantan format: 9 od 12 objava, uz 3 foto/karusel objave.",
          "status": "verified",
          "evidence": [
            "IGN13"
          ]
        },
        {
          "text": "5 od 12 objava su zajedničke objave s kreatorima.",
          "status": "verified",
          "evidence": [
            "IGN14"
          ]
        },
        {
          "text": "Jedini karusel u uzorku je lifestyle objava kreatorice; edukativnih karusela u uzorku nema.",
          "status": "verified",
          "evidence": [
            "IG11",
            "IGN13"
          ]
        }
      ]
    },
    {
      "key": "engagement",
      "title": "Angažman",
      "claims": [
        {
          "text": "Reelsi s kreatorima postižu 105–253 lajka, a grafike samog brenda 22–25 lajkova.",
          "status": "verified",
          "evidence": [
            "IGN15",
            "IG2",
            "IG4",
            "IG7",
            "IG10"
          ]
        },
        {
          "text": "Uz 42,2 tis. pratitelja, grafika s 22 lajka znači oko 0,05 % pratitelja koji reagiraju – grafike brenda trebaju jači razlog za interakciju.",
          "status": "verified",
          "evidence": [
            "IG0",
            "IG7"
          ]
        },
        {
          "text": "Komentara je malo (0–11) i većinom su emojiji za kreatoricu; objave rijetko postavljaju pitanje na koje je lako odgovoriti.",
          "status": "verified",
          "evidence": [
            "IG4",
            "IG7",
            "IG10"
          ]
        },
        {
          "text": "Kritika cijene proteina u komentarima pokazuje rizik: „hard-sell” bez jasne vrijednosti može izazvati negativne reakcije.",
          "status": "verified",
          "evidence": [
            "IG4"
          ]
        },
        {
          "text": "Objava s jednostavnim odabirom (npr. „napišite slovo okusa”) mogla bi značajno povećati broj komentara.",
          "status": "assumption",
          "evidence": [
            "IG4",
            "IG7"
          ]
        }
      ]
    }
  ],
  "voice": {
    "address_form": "vi",
    "traits": [
      "energičan",
      "prijateljski, ali persirajući",
      "prodajno motivirajući",
      "razigran (retorička pitanja, POV)",
      "kratak i jasan CTA"
    ],
    "example_phrases": [
      "Ne propustite Black Friday u GymBeamu! \uD83D\uDE09\uD83D\uDCAA",
      "Još niste iskoristili naš Black Friday? Pa što čekate?! \uD83D\uDC40",
      "Ne znate što pokloniti? \uD83C\uDF81 Prepustite izbor svojim najmilijima!",
      "\uD83D\uDD17 Saznajte više na linku u opisu profila!",
      "BESPLATNA DOSTAVA UZ BOX NOW! \uD83D\uDE9A\uD83D\uDCE6"
    ],
    "emoji_usage": "1–3 emojija kao naglasak u rečenici (\uD83D\uDE09 \uD83D\uDCAA \uD83D\uDC40 \uD83C\uDF81 ✨) i emojiji kao oznake u listama; nikad u logotipu ni u tekstu na grafici.",
    "brand_hashtags": [
      "#gymbeamhr",
      "#gbfit",
      "#gbwomen",
      "#gbig"
    ],
    "caption_structure": "Hook (pitanje ili VELIKA SLOVA + emoji) → 1–3 rečenice vrijednosti ili lista s emojijima → CTA (link u opisu profila / poziv na akciju) → 4–7 hashtagova (brand + tematski)."
  },
  "palette": [
    {
      "hex": "#FF4100",
      "role": "primary",
      "evidence": "F6 – najčešća zasićena boja u CSS-u (28×), varijabla --color-secondary"
    },
    {
      "hex": "#FF8C32",
      "role": "secondary",
      "evidence": "F6 – meta theme-color"
    },
    {
      "hex": "#282828",
      "role": "dark",
      "evidence": "F6 – najčešća tamna boja u CSS-u"
    },
    {
      "hex": "#E9E9E9",
      "role": "light",
      "evidence": "F6 – najčešća svijetla boja u CSS-u"
    },
    {
      "hex": "#FFFFFF",
      "role": "accent",
      "evidence": "F4 – bijela verzija logotipa; bijele naljepnice na službenim promo slikama A1–A4"
    },
    {
      "hex": "#274921",
      "role": "seasonal",
      "evidence": "A18/A22 – dominantna tamnozelena boja kutije adventskog kalendara MERRY FITMAS"
    },
    {
      "hex": "#D6C1BA",
      "role": "seasonal",
      "evidence": "A18 – svijetli ružičasto-bež detalji pakiranja MERRY FITMAS"
    }
  ],
  "dos": [
    "Persirajte i otvorite opis hookom (pitanje ili VELIKA SLOVA s emojijem), kao u postojećim opisima.",
    "Koristite #FF4100 kao dominantnu boju, bijeli logo na narančastoj ili tamnoj podlozi i Inter (Black/ExtraBold) za naslove.",
    "Prikazujte isključivo aktualna službena pakiranja: Just Whey packshotove (A6, A7) i adventski kalendar MERRY FITMAS (A18, A20, A22).",
    "Svaku tvrdnju vežite uz službeni opis ili FAQ: 22,5 g proteina po mjerici od 30 g, 21 g proteina na 100 g čipsa, 24 proizvoda u kalendaru.",
    "Uz svaku cijenu navedite datum provjere („cijena na webu 29. 11. 2026.”).",
    "Tražite jednu konkretnu akciju po objavi: spremanje, komentar jednim slovom ili klik na link u opisu profila.",
    "Koristite 3–5 hashtagova: #gymbeamhr i #gbfit (+ #gbwomen kad ciljate žensku publiku) uz 1–2 tematska.",
    "Iskoristite blagdanski kontekst (pokloni, advent), koji je u fokusu cijelog profila u ovom razdoblju."
  ],
  "donts": [
    "Ne koristite promo slike Just Wheya s poklonima (A1–A4) kao neutralnu sliku proizvoda – sugeriraju akciju koja možda ne vrijedi.",
    "Ne koristite stari dizajn adventskog kalendara (A17, A19) ni placeholder „COMING SOON” (A15).",
    "Ne obećavajte mršavljenje ni zdravstvene učinke – FAQ izričito navodi da proizvod nije zamjena za raznoliku prehranu.",
    "Ne izmišljajte popuste, akcije ni superlative; Black Friday je završio.",
    "Ne generirajte niti oponašajte stvarne osobe ili kreatore i ne pripisujte im izjave.",
    "Ne stavljajte emojije u grafike i ne pretrpavajte slajd tekstom.",
    "Ne prelazite 5 hashtagova (ograničenje brifa)."
  ],
  "opportunities": [
    {
      "idea": "Edukativni karusel „Što je u mjerici?” za Just Whey (proteini po mjerici, tri vrste sirutke, priprema).",
      "rationale": "Web FAQ nudi bogat i provjeren sadržaj, a u feedu edukacije nema; spremljiva objava gradi povjerenje i podupire „fer” vrijednost proizvoda.",
      "evidence": [
        "F15",
        "F16",
        "F17",
        "IGN13",
        "IG0"
      ]
    },
    {
      "idea": "Interaktivna objava „Koji okus birate? A, B, C ili D” s proteinskim čipsom.",
      "rationale": "Komentari su rijetki; odgovor jednim slovom je najniža moguća barijera, a četiri okusa iste cijene (1,30 EUR) i ocjena 4,7/5 daju jasan razlog za razgovor.",
      "evidence": [
        "F26",
        "F28",
        "IG4",
        "IG7",
        "IG10"
      ]
    },
    {
      "idea": "Animirani reel adventskog kalendara prije otvaranja prvog prozorčića 1. prosinca.",
      "rationale": "Reels je dominantan format, kalendar je već u fokusu profila, a 24 proizvoda, sadržaj i „ograničen broj komada” daju gotovu priču bez potrebe za osobama.",
      "evidence": [
        "F30",
        "F31",
        "F32",
        "F33",
        "IG5",
        "IG9",
        "IGN13"
      ]
    },
    {
      "idea": "Komunikacija vrijednosti kroz cijenu po mjerici (izračun iz službene cijene i veličine mjerice).",
      "rationale": "Publika reagira na cijenu proteina; transparentan izračun iz službenih podataka daje argument vrijednosti bez izmišljanja popusta.",
      "evidence": [
        "IG4",
        "F13",
        "F15"
      ]
    },
    {
      "idea": "Grafike brenda s jačim hookom i jasnim razlogom za interakciju.",
      "rationale": "Grafike bez kreatora imaju 22–25 lajkova; jedna ideja po slajdu, jak naslov i poziv na spremanje/komentar mogu podići angažman.",
      "evidence": [
        "IGN15",
        "IG7",
        "IG10"
      ]
    }
  ],
  "unavailable_sources": [
    {
      "source": "Instagram – automatsko čitanje (S10)",
      "reason": "Bez prijave Instagram kodu ne vraća meta podatke ni objave.",
      "impact": "Podaci o objavama prikupljeni su ručno (S11); recept u produkciji može koristiti službeni Instagram Graph API uz pristup računu brenda."
    },
    {
      "source": "Instagram – ručna opažanja (S11)",
      "reason": "Bez prijave vidljivo je samo 12 objava (23.–29. 11. 2026.), a opisi i reakcije zabilježeni su za 4 objave.",
      "impact": "Uzorak je mali i sezonski (Black Friday, Božić); zaključci o temama i angažmanu su indikativni, ne statistički."
    },
    {
      "source": "Instagram Insights (doseg, spremanja, dijeljenja)",
      "reason": "Dostupno samo vlasniku računa.",
      "impact": "Angažman je procijenjen samo iz javnih lajkova i komentara; učinkovitost spremanja i dijeljenja nije mjerljiva."
    },
    {
      "source": "Facebook, TikTok i YouTube (F3)",
      "reason": "Nisu analizirani u ovom izvođenju.",
      "impact": "Zaključci se odnose samo na Instagram i službeni web."
    }
  ]
}
</brand_analysis>

<content_plan>
{
  "strategy_note": "Tri objave rade kao mali lijevak za tjedan nakon Black Fridaya: (1) spremljivi edukativni karusel gradi povjerenje u Just Whey i odgovara na osjetljivost publike na cijenu transparentnim izračunom cijene po mjerici, (2) interaktivna slika s četiri okusa proteinskog čipsa ruši barijeru za komentar na samo jedno slovo, (3) animirani reel pretvara blagdansku namjeru u klik na link prije otvaranja prvog prozorčića adventskog kalendara 1. prosinca. Različiti ciljevi, proizvodi i formati (karusel, slika, reel), ali isti vizualni sustav brenda: #FF4100, bijeli logo, Inter i službena pakiranja.",
  "posts": [
    {
      "number": 1,
      "working_title": "Što je zapravo u jednoj mjerici? – vodič za Just Whey",
      "goal": "education",
      "primary_metric": "spremanja (saves), zatim dijeljenja",
      "format": "carousel",
      "concept": "Edukativni karusel „jedna činjenica po slajdu”: od hooka „Što je zapravo u jednoj mjerici?” preko 22,5 g proteina, tri vrste sirutke, DigeZyme® enzima i podrijetla do pripreme u tri koraka i transparentne cijene po mjerici. Završava pozivom da se objava spremi za sljedeću kupnju.",
      "why_it_fits_brand": "U feedu nema edukacije iako web FAQ nudi bogat i provjeren sadržaj, a istaknute priče „Članci” i „Recepti” pokazuju da publika to traži [IGN13, IG0, F15–F19]. Publika je osjetljiva na cijenu proteina pa izračun cijene po mjerici iz službenih podataka daje argument vrijednosti bez izmišljanja popusta [IG4, F13, F14]. Narančasto-bijele grafike s velikim brojevima produžuju postojeći stil brenda, ali s jačim hookom i razlogom za spremanje [IGN15, IG7].",
      "evidence": [
        "IGN13",
        "IG0",
        "IG4",
        "IG7",
        "IGN15",
        "F15",
        "F16",
        "F17"
      ],
      "product_ids": [
        "P1"
      ],
      "fact_ids": [
        "F7",
        "F8",
        "F10",
        "F13",
        "F14",
        "F15",
        "F16",
        "F17",
        "F18",
        "F19",
        "F21",
        "F22"
      ],
      "outline": [
        {
          "index": 1,
          "purpose": "hook",
          "idea": "Naslov „Što je zapravo u jednoj mjerici?” uz packshot Just Whey 2 kg (A6) i naljepnicu „22,5 g proteina”."
        },
        {
          "index": 2,
          "purpose": "value",
          "idea": "Veliki broj: 22,5 g proteina u mjerici od 30 g (maksimalno 90 g dnevno = tri mjerice)."
        },
        {
          "index": 3,
          "purpose": "value",
          "idea": "Tri vrste sirutke u jednoj formuli: koncentrat, izolat i hidrolizat; membranska ultrafiltracija."
        },
        {
          "index": 4,
          "purpose": "value",
          "idea": "DigeZyme® – mješavina od šest probavnih enzima + cink, magnezij, vitamini B6 i E; iskrena napomena da nije proizvod bez laktoze."
        },
        {
          "index": 5,
          "purpose": "proof",
          "idea": "Podrijetlo i kontrola: mlijeko krava s pašne ispaše, proizveden u Njemačkoj, laboratorijski ispitan; ocjena 4,7/5 iz 8565 ocjena."
        },
        {
          "index": 6,
          "purpose": "value",
          "idea": "Priprema u 3 koraka: mjerica od 30 g (u pakiranju) → 200–300 ml vode ili mlijeka → dobro protresite."
        },
        {
          "index": 7,
          "purpose": "proof",
          "idea": "Cijena po mjerici: 2 kg pakiranje 73,95 € ≈ 1,11 € po mjerici od 30 g (izračun, cijena na webu 29. 11. 2026.)."
        },
        {
          "index": 8,
          "purpose": "cta",
          "idea": "„Spremite za sljedeću kupnju” + ikone spremi/komentar/podijeli + link u opisu profila."
        }
      ],
      "cta": "Spremite objavu za sljedeću kupnju proteina \uD83D\uDD16 – a Just Whey je na linku u opisu profila.",
      "risks": "Rizik: zdravstvene tvrdnje (probava, mršavljenje) i netočne brojke. Zaštita: samo sastav i količine iz službenog opisa/FAQ-a, bez obećanja učinka; cijena po mjerici je deklariran izračun iz službene cijene s datumom provjere; navodi se da proizvod nije bez laktoze; koristi se čisti packshot A6/A7, ne promo paketi s poklonima (A1–A4)."
    },
    {
      "number": 2,
      "working_title": "Koji okus birate? – proteinski čips A/B/C/D",
      "goal": "engagement",
      "primary_metric": "komentari",
      "format": "single_image",
      "concept": "Jedna snažna slika s četiri službena pakiranja proteinskog čipsa označena slovima A–D (morska sol, paprika, čili i limeta, kiselo vrhnje i luk) i pitanjem „Koji okus birate?”. Odgovor je samo jedno slovo u komentaru – najniža moguća barijera za interakciju, uz ključne činjenice u opisu.",
      "why_it_fits_brand": "Grafike brenda imaju samo 22–25 lajkova i gotovo nula komentara jer ne postavljaju pitanje [IGN15, IG7, IG10]; jednostavan odabir daje razlog za komentar i signal algoritmu. Čips je zabavan, pristupačan proizvod (1,30 € za 40 g) s ocjenom 4,7/5, savršen za razgovor bez prodajnog pritiska koji publika kritizira [F26, F28, IG4].",
      "evidence": [
        "IGN15",
        "IG7",
        "IG10",
        "IG4",
        "F26",
        "F28"
      ],
      "product_ids": [
        "P2"
      ],
      "fact_ids": [
        "F23",
        "F24",
        "F25",
        "F26",
        "F28"
      ],
      "outline": [
        {
          "index": 1,
          "purpose": "engagement",
          "idea": "Naslov „Koji okus birate?”, podnaslov s ključnom činjenicom (od slanutka i riže, 21 g proteina na 100 g), mreža 2×2 sa službenim pakiranjima A9, A10, A11, A12 i oznakama A–D, poziv „Napišite slovo u komentar”."
        }
      ],
      "cta": "Napišite slovo svog favorita u komentar \uD83D\uDC47",
      "risks": "Rizik: netočan prikaz pakiranja ili izmišljeni opisi okusa. Zaštita: koriste se četiri službena packshota (uključujući drukčiji dizajn vrećice čili i limeta, A11), ne placeholder A15; nema tvrdnji o okusu ni superlativa, samo službeni opis (bez soje, glutena i prženja, izvor vlakana, 21 g proteina na 100 g); cijena s datumom samo u opisu."
    },
    {
      "number": 3,
      "working_title": "24 dana, 24 iznenađenja – adventski kalendar prije 1. prosinca",
      "goal": "purchase_intent",
      "primary_metric": "klikovi na link u opisu profila i posjeti profilu",
      "format": "reel",
      "concept": "Animirani reel bez osoba (kinetička tipografija + službena pakiranja MERRY FITMAS) u pet scena: hook „Prvi prozorčić otvara se 1. prosinca” → 24 proizvoda marke GymBeam → što se krije iza vratašca → cijena i „ograničen broj komada” → „Idealan dar” s CTA-om na link u opisu profila.",
      "why_it_fits_brand": "Reels je dominantan format profila (9 od 12 objava) i adventski kalendar je već u fokusu (unboxing reelsi IG5, IG9), pa reel produžuje temu koju publika upravo gleda [IGN13, IG5, IG9]. Službeni opis daje gotovu priču s jasnim rokom i razlogom za kupnju – 24 proizvoda, sadržaj, „idealan dar, ograničen broj komada” [F30, F31, F32]. Blagdanski zeleno-narančasti vizual preuzet je s aktualnog pakiranja, a CTA prati brendov „link u opisu profila” [A18, IG2].",
      "evidence": [
        "IGN13",
        "IG5",
        "IG9",
        "IG2",
        "F30",
        "F31",
        "F32",
        "F33",
        "A18",
        "A20"
      ],
      "product_ids": [
        "P3"
      ],
      "fact_ids": [
        "F29",
        "F30",
        "F31",
        "F32",
        "F33"
      ],
      "outline": [
        {
          "index": 1,
          "purpose": "hook",
          "idea": "„Prvi prozorčić otvara se 1. prosinca” na blagdanskoj zelenoj pozadini, kutija MERRY FITMAS (A18) ulazi u kadar."
        },
        {
          "index": 2,
          "purpose": "value",
          "idea": "Veliki broj „24” – 24 proizvoda marke GymBeam, otvoreni kalendar (A20)."
        },
        {
          "index": 3,
          "purpose": "value",
          "idea": "Što se krije iza vratašca: proteinske pločice i grickalice, uzorci, vitamini, shotovi i shaker."
        },
        {
          "index": 4,
          "purpose": "proof",
          "idea": "Cijena 81,95 € (cijena na webu 29. 11. 2026.) i „ograničen broj komada”."
        },
        {
          "index": 5,
          "purpose": "cta",
          "idea": "„Idealan dar” + kutija + pill „Link u opisu profila”."
        }
      ],
      "cta": "Osigurajte svoj kalendar na linku u opisu profila prije prvog prozorčića \uD83C\uDF84",
      "risks": "Rizik: prikaz starog pakiranja, izmišljen sadržaj kutije ili netočan datum adventa. Zaštita: samo aktualno pakiranje MERRY FITMAS (A18, A20, A22), sadržaj doslovno iz službenog opisa, cijena s datumom; formulacija „prvi prozorčić 1. prosinca” umjesto „advent počinje 1. prosinca” (liturgijski advent 2026. počeo je 29. 11.); bez osoba i bez izjava kreatora."
    }
  ]
}
</content_plan>


## Priložene slike

1. Objava 1 – renderirani slajd 1 — `04_create/post_1/slide_01.png`
2. Objava 1 – renderirani slajd 2 — `04_create/post_1/slide_02.png`
3. Objava 1 – renderirani slajd 3 — `04_create/post_1/slide_03.png`
4. Objava 1 – renderirani slajd 4 — `04_create/post_1/slide_04.png`
5. Objava 1 – renderirani slajd 5 — `04_create/post_1/slide_05.png`
6. Objava 1 – renderirani slajd 6 — `04_create/post_1/slide_06.png`
7. Objava 1 – renderirani slajd 7 — `04_create/post_1/slide_07.png`
8. Objava 1 – renderirani slajd 8 — `04_create/post_1/slide_08.png`
9. Službene fotografije proizvoda za usporedbu točnosti (ID-evi A*) — `01_research/contact_sheet_products.png`

## Zadatak

TASK – Phase 5, review round 2 for **post 1**.

The attached images are the rendered slides of this post (in order), followed by the official product contact sheet. Below are the current spec and the results of deterministic checks done by code – treat those results as facts.

Current spec:

```json
{
  "post_number": 1,
  "format": "carousel",
  "title": "Što je zapravo u jednoj mjerici? – vodič za Just Whey",
  "slides": [
    {
      "index": 1,
      "template": "cover",
      "background": "brand_solid",
      "ai_background_prompt": "",
      "kicker": "Vodič za Just Whey",
      "headline": "Što je u **jednoj mjerici**?",
      "subheadline": "Sastav, priprema i cijena po mjerici – na jednom mjestu",
      "body": "",
      "bullets": [],
      "items": [],
      "badge": "22,5 g proteina",
      "stat_value": "",
      "stat_label": "",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 2,
      "template": "stat",
      "background": "light",
      "ai_background_prompt": "",
      "kicker": "Po mjerici od 30 g",
      "headline": "",
      "subheadline": "",
      "body": "Maksimalna preporučena dnevna doza je 90 g, odnosno tri mjerice.",
      "bullets": [],
      "items": [],
      "badge": "",
      "stat_value": "22,5 g",
      "stat_label": "proteina u jednoj mjerici",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "Izvor: gymbeam.hr (FAQ), 29. 11. 2026.",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 3,
      "template": "fact",
      "background": "light",
      "ai_background_prompt": "",
      "kicker": "01",
      "headline": "Tri vrste sirutke u **jednoj** formuli",
      "subheadline": "",
      "body": "Koncentrat, izolat i hidrolizat proteina sirutke iz mlijeka krava s pašne ispaše, obrađeni membranskom ultrafiltracijom.",
      "bullets": [],
      "items": [],
      "badge": "",
      "stat_value": "",
      "stat_label": "",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "Izvor: gymbeam.hr, opis i FAQ proizvoda",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 4,
      "template": "fact",
      "background": "light",
      "ai_background_prompt": "",
      "kicker": "02",
      "headline": "Što je još **u formuli**?",
      "subheadline": "",
      "body": "",
      "bullets": [
        "DigeZyme® – mješavina od šest probavnih enzima",
        "Cink i magnezij",
        "Vitamini B6 i E"
      ],
      "items": [],
      "badge": "",
      "stat_value": "",
      "stat_label": "",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "Napomena: Just Whey nije proizvod bez laktoze.",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 5,
      "template": "fact",
      "background": "light",
      "ai_background_prompt": "",
      "kicker": "03",
      "headline": "Podrijetlo i **kontrola**",
      "subheadline": "",
      "body": "",
      "bullets": [
        "Mlijeko krava s pašne ispaše",
        "Proizveden u Njemačkoj",
        "Laboratorijski ispitan",
        "Ocjena kupaca 4,7/5 (8565 ocjena)"
      ],
      "items": [],
      "badge": "",
      "stat_value": "",
      "stat_label": "",
      "asset_ids": [
        "A7"
      ],
      "product_style": "cutout",
      "footnote": "Izvor: gymbeam.hr, 29. 11. 2026.",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 6,
      "template": "steps",
      "background": "light",
      "ai_background_prompt": "",
      "kicker": "",
      "headline": "Savršen shake u **3 koraka**",
      "subheadline": "",
      "body": "",
      "bullets": [],
      "items": [
        {
          "label": "1",
          "title": "Odmjerite 30 g",
          "text": "Mjerica je u pakiranju.",
          "asset_id": ""
        },
        {
          "label": "2",
          "title": "Dodajte 200–300 ml",
          "text": "Vode ili mlijeka – s mlijekom je tekstura kremastija.",
          "asset_id": ""
        },
        {
          "label": "3",
          "title": "Dobro protresite",
          "text": "Za glatku konzistenciju shakea.",
          "asset_id": ""
        }
      ],
      "badge": "",
      "stat_value": "",
      "stat_label": "",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "Izvor: gymbeam.hr (FAQ)",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 7,
      "template": "stat",
      "background": "light",
      "ai_background_prompt": "",
      "kicker": "Cijena po mjerici",
      "headline": "",
      "subheadline": "",
      "body": "Pakiranje od 2000 g stoji 73,95 €. Ono od 1000 g (39,95 €) izlazi 1,20 € po mjerici.",
      "bullets": [],
      "items": [],
      "badge": "",
      "stat_value": "1,11 €",
      "stat_label": "za mjericu od 30 g iz pakiranja od 2 kg",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "Izračun: cijena ÷ broj mjerica od 30 g. Cijene na gymbeam.hr 29. 11. 2026.",
      "cta": "",
      "duration_seconds": 0
    },
    {
      "index": 8,
      "template": "cta",
      "background": "brand_solid",
      "ai_background_prompt": "",
      "kicker": "",
      "headline": "Spremite za **sljedeću kupnju**",
      "subheadline": "",
      "body": "Pošaljite prijatelju koji uvijek pita koji protein uzeti.",
      "bullets": [],
      "items": [],
      "badge": "",
      "stat_value": "",
      "stat_label": "",
      "asset_ids": [
        "A6"
      ],
      "product_style": "cutout",
      "footnote": "",
      "cta": "Link u opisu profila",
      "duration_seconds": 0
    }
  ],
  "caption": "Što je zapravo u jednoj mjerici proteina? \uD83E\uDD14\uD83D\uDCAA\n\nSve smo spremili na jedno mjesto – bez nagađanja:\n✅ 22,5 g proteina u mjerici od 30 g\n✅ koncentrat, izolat i hidrolizat sirutke iz mlijeka krava s pašne ispaše\n✅ DigeZyme® – mješavina od šest probavnih enzima\n✅ proizveden u Njemačkoj i laboratorijski ispitan\n✅ oko 1,11 € po mjerici u pakiranju od 2 kg*\n\nSpremite objavu \uD83D\uDD16 da vam bude pri ruci kod sljedeće kupnje, a Just Whey Grass-Fed Protein potražite na linku u opisu profila! \uD83D\uDD17\n\n*Izračun iz cijene na gymbeam.hr na dan 29. 11. 2026. (73,95 € za 2000 g).",
  "hashtags": [
    "#gymbeamhr",
    "#gbfit",
    "#justwhey",
    "#whey",
    "#proteini"
  ],
  "alt_text": "Narančasta grafika GymBeam s naslovom „Što je u jednoj mjerici?” i pakiranjem Just Whey Grass-Fed Protein od 2 kg (čokoladni milkshake) uz okruglu naljepnicu „22,5 g proteina”.",
  "calculations": [
    {
      "display": "1,11 €",
      "expression": "73.95 / (2000 / 30)",
      "fact_ids": [
        "F14",
        "F15"
      ],
      "explanation": "Cijena pakiranja od 2000 g podijeljena s brojem mjerica od 30 g."
    },
    {
      "display": "1,20 €",
      "expression": "39.95 / (1000 / 30)",
      "fact_ids": [
        "F13",
        "F15"
      ],
      "explanation": "Cijena pakiranja od 1000 g podijeljena s brojem mjerica od 30 g."
    }
  ],
  "fact_ids_used": [
    "F7",
    "F8",
    "F10",
    "F13",
    "F14",
    "F15",
    "F16",
    "F17",
    "F18",
    "F19",
    "F21",
    "F22"
  ],
  "design_rationale": "Hook i CTA na punoj narančastoj #FF4100 s bijelim logom i velikim znakom brenda, kao službene promo grafike; sadržajni slajdovi na svijetloj podlozi s bijelim karticama, velikim brojevima i jednom činjenicom po slajdu radi lakog čitanja i spremanja. Kroz karusel se ponavlja isti packshot Just Whey 2 kg (A6), a izračun cijene po mjerici prikazan je transparentno, s formulom i datumom."
}
```

Deterministic checks:

No deterministic issues found (all numbers verified, platform rules OK, contrast/overflow/safe zones OK).

Act as a strict creative director and fact checker:

1. Look at every slide image and score 1–10: **brand_consistency** (colours, logo, typography, spirit), **legibility** (hierarchy, contrast, text size on a phone screen), **product_accuracy** (right product and current packaging, not distorted, matches the copy), **copy_quality** (Croatian grammar, diacritics, form of address, tone, clarity), **goal_fit** (does it drive the planned metric).
2. List concrete issues (severity blocker/major/minor) with a precise fix. Every deterministic issue with severity blocker or major MUST be fixed in your revision.
3. Return `revised_spec`: the complete corrected spec (same post_number and format). Shorten copy that overflows, remove or correct unverified numbers (exact fact values only), change background/template for contrast problems, swap assets that show the wrong product. Keep what works – do not rewrite for its own sake.
4. Set `spec_changed` truthfully and `approved: true` only if no blocker/major issue remains after your revision.

Template catalogue (reference):

| template | best for | fields used (others ignored) | copy limits |
|---|---|---|---|
| cover | first slide / hook, product teaser | kicker, headline (**highlight**), subheadline, badge (round sticker), asset_ids[0] (product, bottom-right) | headline ≤ 7 words, subheadline ≤ 14 words |
| product_hero | product showcase, single-image product post | kicker, headline, subheadline, asset_ids[0] (big, centred), badge, cta, footnote | headline ≤ 8 words |
| fact | one educational point per slide | kicker (use "01", "02"… as big number), headline, body OR bullets (≤ 4), asset_ids[0] (small, optional), footnote | headline ≤ 9 words, body ≤ 35 words, bullet ≤ 9 words |
| stat | one big verified number | kicker, stat_value (e.g. "22,5 g"), stat_label, body, asset_ids[0] (optional), footnote | stat_value ≤ 8 characters, body ≤ 30 words |
| split | compare two things (A vs B) | headline, items[0..1] (label, title, text, asset_id), badge (connector word e.g. "ILI"/"VS", optional), body, footnote | item text ≤ 14 words |
| grid | 2–4 options to vote on in comments (e.g. flavours) | headline, subheadline, items[0..3] (label = A/B/C/D, title, text, asset_id), body (instruction), footnote | title ≤ 3 words, text ≤ 6 words |
| steps | how-to / process / routine | headline, items[0..4] (label = 1..5, title, text), asset_ids[0] (optional), footnote | ≤ 5 steps, step text ≤ 14 words |
| cta | last slide: save / comment / share / link | headline, body, cta (pill), asset_ids[0] (optional), badge | headline ≤ 8 words |

Backgrounds: brand_solid (brand colour + big logo mark), brand_gradient (brand gradient with light beams), dark (near-black with brand glow), light (light grey with brand circle), festive (seasonal colour, bokeh, stars – for holiday content), ai_photo (photographic background from an image model – only if available).
Product style: cutout (white-background packshots are cut out automatically; others are shown on a white card), card (always on a white card), none.
Feed posts are 1080×1350 (4:5). Story/reel frames are 1080×1920 (9:16) and keep text inside the safe zone automatically.

Hashtag limit: 5.

## JSON shema odgovora

```json
{
  "type": "object",
  "properties": {
    "post_number": {
      "type": "integer"
    },
    "scores": {
      "type": "object",
      "properties": {
        "brand_consistency": {
          "type": "integer",
          "description": "1-10"
        },
        "legibility": {
          "type": "integer",
          "description": "1-10"
        },
        "product_accuracy": {
          "type": "integer",
          "description": "1-10"
        },
        "copy_quality": {
          "type": "integer",
          "description": "1-10"
        },
        "goal_fit": {
          "type": "integer",
          "description": "1-10"
        }
      },
      "required": [
        "brand_consistency",
        "legibility",
        "product_accuracy",
        "copy_quality",
        "goal_fit"
      ],
      "additionalProperties": false
    },
    "issues": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "severity": {
            "type": "string",
            "enum": [
              "blocker",
              "major",
              "minor"
            ]
          },
          "slide": {
            "type": "integer",
            "description": "Slide index (1-based), 0 for caption/whole post."
          },
          "category": {
            "type": "string",
            "description": "accuracy | brand | legibility | language | layout | goal | legal | other"
          },
          "description": {
            "type": "string"
          },
          "fix": {
            "type": "string"
          },
          "fixed": {
            "type": "boolean",
            "description": "true if the fix is already applied in revised_spec."
          }
        },
        "required": [
          "severity",
          "slide",
          "category",
          "description",
          "fix",
          "fixed"
        ],
        "additionalProperties": false
      }
    },
    "approved": {
      "type": "boolean",
      "description": "true if the post can be delivered as-is (no blocker or major issue left after your revision)."
    },
    "summary": {
      "type": "string",
      "description": "Short Croatian summary of the review."
    },
    "spec_changed": {
      "type": "boolean",
      "description": "true if revised_spec differs from the input spec."
    },
    "revised_spec": {
      "type": "object",
      "properties": {
        "post_number": {
          "type": "integer"
        },
        "format": {
          "type": "string",
          "enum": [
            "single_image",
            "carousel",
            "story_sequence",
            "reel"
          ]
        },
        "title": {
          "type": "string",
          "description": "Internal title of the post."
        },
        "slides": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "index": {
                "type": "integer"
              },
              "template": {
                "type": "string",
                "enum": [
                  "cover",
                  "product_hero",
                  "fact",
                  "stat",
                  "split",
                  "grid",
                  "steps",
                  "cta"
                ]
              },
              "background": {
                "type": "string",
                "enum": [
                  "brand_solid",
                  "brand_gradient",
                  "dark",
                  "light",
                  "festive",
                  "ai_photo"
                ]
              },
              "ai_background_prompt": {
                "type": "string",
                "description": "Only for background ai_photo: English prompt for a photographic background WITHOUT text, logos or products. Otherwise empty string."
              },
              "kicker": {
                "type": "string",
                "description": "Small uppercase label above the headline (e.g. VODIČ, ADVENT). Empty if not used."
              },
              "headline": {
                "type": "string",
                "description": "Main headline. Wrap 1-3 words in **double asterisks** to highlight them in the accent colour."
              },
              "subheadline": {
                "type": "string"
              },
              "body": {
                "type": "string"
              },
              "bullets": {
                "type": "array",
                "items": {
                  "type": "string"
                }
              },
              "items": {
                "type": "array",
                "items": {
                  "type": "object",
                  "properties": {
                    "label": {
                      "type": "string",
                      "description": "Short label such as A, B, 1, 2 or a word."
                    },
                    "title": {
                      "type": "string"
                    },
                    "text": {
                      "type": "string"
                    },
                    "asset_id": {
                      "type": "string",
                      "description": "Optional asset ID for the item image, empty if none."
                    }
                  },
                  "required": [
                    "label",
                    "title",
                    "text",
                    "asset_id"
                  ],
                  "additionalProperties": false
                },
                "description": "Items for split (2), grid (2-4) and steps (3-5) templates."
              },
              "badge": {
                "type": "string",
                "description": "Short badge/pill text, e.g. '24 iznenađenja'. Empty if not used."
              },
              "stat_value": {
                "type": "string",
                "description": "For the stat template: the big number with unit, e.g. '22,5 g'."
              },
              "stat_label": {
                "type": "string"
              },
              "asset_ids": {
                "type": "array",
                "items": {
                  "type": "string"
                },
                "description": "Asset IDs (A..) of product images to show, chosen from the asset catalogue."
              },
              "product_style": {
                "type": "string",
                "enum": [
                  "cutout",
                  "card",
                  "none"
                ]
              },
              "footnote": {
                "type": "string",
                "description": "Small source / legal note, e.g. 'Izvor: gymbeam.hr, 29. 11. 2026.'"
              },
              "cta": {
                "type": "string",
                "description": "Call-to-action pill text, e.g. 'Link u opisu profila'."
              },
              "duration_seconds": {
                "type": "number",
                "description": "Reel/story scene duration in seconds (2-5). Use 0 for feed images."
              }
            },
            "required": [
              "index",
              "template",
              "background",
              "ai_background_prompt",
              "kicker",
              "headline",
              "subheadline",
              "body",
              "bullets",
              "items",
              "badge",
              "stat_value",
              "stat_label",
              "asset_ids",
              "product_style",
              "footnote",
              "cta",
              "duration_seconds"
            ],
            "additionalProperties": false
          },
          "description": "Slides in order. single_image = exactly 1, carousel = 3-10, story_sequence = 2-6, reel = 3-6 scenes."
        },
        "caption": {
          "type": "string",
          "description": "Instagram caption WITHOUT hashtags, in the brand voice. First line is the hook (max ~125 characters). Use line breaks and emojis like the brand does."
        },
        "hashtags": {
          "type": "array",
          "items": {
            "type": "string"
          },
          "description": "3-5 hashtags including brand hashtags, each starting with #."
        },
        "alt_text": {
          "type": "string",
          "description": "Accessibility alt text describing the visual (Croatian, max 2 sentences)."
        },
        "calculations": {
          "type": "array",
          "items": {
            "type": "object",
            "properties": {
              "display": {
                "type": "string",
                "description": "The value exactly as it appears in the copy, e.g. '1,20 €'."
              },
              "expression": {
                "type": "string",
                "description": "Arithmetic expression using only numbers from the facts, + - * / and parentheses, e.g. '39.95 / (1000 / 30)'."
              },
              "fact_ids": {
                "type": "array",
                "items": {
                  "type": "string"
                }
              },
              "explanation": {
                "type": "string"
              }
            },
            "required": [
              "display",
              "expression",
              "fact_ids",
              "explanation"
            ],
            "additionalProperties": false
          },
          "description": "Every number that is NOT literally present in the facts but derived from them (e.g. price per serving) must be declared here."
        },
        "fact_ids_used": {
          "type": "array",
          "items": {
            "type": "string"
          }
        },
        "design_rationale": {
          "type": "string",
          "description": "Short art-direction rationale: layout, colours, hierarchy (Croatian)."
        }
      },
      "required": [
        "post_number",
        "format",
        "title",
        "slides",
        "caption",
        "hashtags",
        "alt_text",
        "calculations",
        "fact_ids_used",
        "design_rationale"
      ],
      "additionalProperties": false,
      "description": "Complete corrected spec (copy the input spec unchanged if no change is needed)."
    }
  },
  "required": [
    "post_number",
    "scores",
    "issues",
    "approved",
    "summary",
    "spec_changed",
    "revised_spec"
  ],
  "additionalProperties": false
}
```
