# We got a order – napredak

Zadnja izmjena: 19. 12. 2026.

## Gdje smo
- **Faza:** kuhinja, živi gosti, AI kuhar, AI šanker i AI konobar su u igri.
- **Trenutni zadatak:** nema otvorenog.

## Gotovo
**Ranije:** konobar s fizikom i tacnom, mapa, gosti koji dolaze, sjedaju, naručuju, jedu i odlaze, roštilj, slaganje burgera, sok, pauza i postavke, glavni izbornik.

**Kvaliteta hrane**
- Burger se može složiti bilo kako i izgleda točno onako kako je složen.
- Ocjena 0–100, loša hrana se smije poslužiti, gost komentira stvarnu grešku ili odbije jesti.
- Zapis svake završene narudžbe (`OrderHistory`), spreman za buduću ekonomiju.

**Kuhinja**
- Aparat za sok i čaše stoje u šanku.
- Ploča narudžbi na zidu: jedna kartica po narudžbi, najstarija lijevo.
- Kanta za smeće: sirovo, zagoreno, krivo složeno. Narudžba se vraća na Pending.
- Dva stacka mesa po 3 komada, zajednička za roštilj i stol za burgere.
- Kitchen Pass sa 6 mjesta. Gotov burger sam ode na njega; ako je pun, burger čeka na stolu.

**AI kuhar i uloge**
- Radi kad nijedan igrač nije Chef. Kad igrač preuzme, dovrši pokret, vrati meso i makne se.
- Koristi iste stanice, stackove i recepte kao igrač.
- Stanica je rezervirana za onoga tko na njoj radi.

**Gosti**
- Status iznad glave, komentari na čekanje, pad hrane i dobru hranu.

**Kava i posebni burgeri**
- Espresso aparat i mlinac u šanku: ručica u mlinac, klik za mljevenje, mala šalica i puna ručica u aparat (bilo kojim redom), kava teče sama.
- Svaki gost želi svoj burger: uvijek pecivo i meso, ostalo nasumično; osam narudžbi zaredom nikad se ne ponovi.
- Kečap i majoneza u bocama na stolu za burgere. Istišću se preko burgera; boca se sama vrati.
- Ploča, popis uz stol, AI kuhar i ocjena hrane čitaju recept tog gosta. Krivi ili višak sastojak gost komentira.

**Zadovoljstvo i reputacija**
- Svaki gost ima zadovoljstvo 0–100, počinje na 60. Sretan od 70, neutralan od 40, ispod toga ljut. Mijenjaju ga samo stvarni događaji, svaki najviše jednom.
- Pozdrav (`[E] Greet Customer`) od vrata do stolca. Propušten pozdrav oduzima malo.
- Predugo čekanje oduzima postupno. Brza loša hrana ne donosi bonus za brzinu.
- Emotikon i raspoloženje iznad glave, ljuto lice (obrve i kapci), ljut gost češće maše. Komentari odgovaraju stvarnom razlogu ljutnje.
- Reputacija restorana 0–100 (zvjezdice gore lijevo): svaki gost koji završi posjet povuče je prema svom zadovoljstvu.
- Gost koji ostane ljut 25–40 s ustane, kaže zašto odlazi („One star. And that's generous.“) i ode bržim korakom. Zadnjih 10 s piše „About to leave“. Preuzimanje narudžbe ili posluživanje vraća mu strpljenje.
- **Broj gostiju cijeli dan ovisi o ocjeni na kraju prethodnog dana** (`RestaurantManager.Rating`, sprema se kao `yesterday`). Prvi dan je običan (kao ocjena 50). Ekran na kraju dana i jutarnji ekran kažu kakav dan slijedi.
  - Ispod 50 (`Few Below`): najviše 1 do 4 gosta odjednom, novi svakih 45 do 95 s.
  - Od 50 do 70: običan dan, 6 do 8 gostiju odjednom (`Customers`, `Quiet Arrivals`, `Busy Arrivals`).
  - Od 70 (`Waves From`): uz to valovi, svake 2,5 do 3,5 minute 4 do 7 ljudi odjednom, najviše 15 gostiju. Što je ocjena bliža 100, valovi su veći i češći. Tih dana su gosti strpljiviji (`Patience`), AI osoblje brže (`Hurry`), a sretni gosti ostave 10 do 25 % više napojnice (`Extra Tip`).
  - Proba sa svim AI osobljem, 13 minuta rada: ocjena 35 donese 75 €, 50 donese 151 €, 75 donese 218 €, 95 donese 350 € (jedan gost otišao). Bez strpljenja i bržeg osoblja je 95 donosila manje od 50.
- AI kuhar s passa baca burgere gostiju koji su otišli, kad nema drugog posla ili je pass pun.

**AI šanker i izbor uloge**
- Play u glavnom izborniku pita za ulogu: Waiter, Chef ili Bartender. Igrač kreće na tom radnom mjestu, a AI radi ostala dva posla.
- Šanker radi sok i kavu na istim aparatima kao igrač. Kava ide prva jer traje najdulje, sok se toči usput.
- Gotova pića stoje na prednjem pultu, na šest podmetača s brojem stola.
- Tacna se ostavlja na podlozi `TRAY` (`[E] Leave Tray`) ili bilo gdje na tom pultu. Šanker na nju stavi sva gotova pića, po dva odjednom, i rasporedi ih da tacna ostane u ravnoteži.
- Bez tacne se naljuti: viče, maše objema rukama, zvoni ili lupa po pultu. Smiri se čim tacna stigne.
- Piće gosta koji je otišao dobije sljedeći koji naruči isto.

**Brži AI kuhar**
- Što više burgera čeka, to brže radi (`Speed Up` i `Rush At` na AI kuharu). Jedan burger 24 s (prije 58), šest odjednom oko 3 minute (prije skoro 6).
- Dok je mirno, ispeče dva komada mesa unaprijed (`Spare Meat`). Burger slaže dok se ostalo meso peče.

**AI konobar**
- Radi kad nijedan igrač nije Waiter. Pozdravlja goste na vratima, zapisuje narudžbe u blokić, nosi hranu s passa i piće sa šanka.
- Nosi više stvari odjednom i prvo skuplja sve za isti stol. Gosta koji čeka u blizini pita usput, i s punom tacnom.
- Punu tacnu nosi uz rame, praznu pod rukom. Kad je gužva, hoda brže.
- Ako gost ode prije posluživanja, hranu nosi drugome tko ju je naručio ili je vraća na pass.

**Friteza i pomfrit**
- Novo jelo na jelovniku: otprilike svaki drugi gost naruči i pomfrit (`Chance` na Order Manageru).
- Kod friteze pritisni E. Primi vreću mišem, drži je iznad košare i povuci miš prema dolje da je okreneš. Pomfrit ispada dok je vreća okrenuta.
- Košaru mišem spusti u ulje i izvuci je kad piše Golden (13 do 30 s). Prije toga je blijed, poslije taman, nakon 42 s izgoren.
- Izvučena košara visi na nosaču i cijedi se. Ako zagrabiš prerano, pomfrit je mastan i gost to kaže.
- Kutijicom zagrabi iz košare. Puna porcija sama ide na pass.
- Zagorjeli pomfrit baciš gumbom Throw Fries Away.
- AI kuhar sam puni, prži, cijedi i grabi, usput uz burgere. Gosti jedu pomfrit štapić po štapić.

**Tanjuri i nošenje u rukama**
- Burger i pomfrit dolaze na tanjuru. Na stolu tanjur ostaje kad gost digne hranu, a kad padne, razbije se.
- Bez tacne: do 4 tanjura, po dva na svakoj strani (šaka i podlaktica). Čaša ili šalica zauzme cijelu ruku, pa idu najviše dvije stvari ako nisu tanjuri.
- S tacnom: još jedna stvar u drugoj ruci. Tacna se tada malo jače ljulja (Busy Motion, Busy Wander i Busy Slip na tacni).
- Zadnje uzeto prvo se spušta, i to s punije strane. Q mijenja ruku.
- Tanjure treba balansirati kao tacnu (desna tipka i miš). Točkica na sredini ekrana pocrveni kad je tanjur blizu pada. Što više tanjura, to teže; četiri u trku već znaju pasti.
- Tko se hodajući zabije u zid, sve mu ispadne. Lagano hodanje (C) preživi sudar. Postavke su na `WaiterGrab`.

**Točionik za pivo**
- U šanku, desno od kave: krigle i točionik. Uzmi kriglu, klikni točionik, pivo teče samo i digne se pjena.
- Gosti naručuju i pivo, najviše dva pića po gostu (`Most Drinks` na Order Manageru). AI šanker toči pivo, AI konobar ga nosi.

**Pranje suđa**
- Na desnom kraju šanka. Tanjuri gostiju koji su otišli slažu se lijevo, najviše deset.
- `[E] Wash Dishes`: tanjur se digne, drži miš i gađaj mrlje mlazom (3 do 5 po tanjuru). Čist tanjur sam ode desno i digne se sljedeći.
- Prati može svaka uloga. AI zaposlenici ne peru. Puna hrpa čistih (deset) odnese se u kuhinju.

**Dotjerivanje (19. 12.)**
- Ispod šanka su prazne gajbe (plastične i drvene) umjesto bijelih nosača. Stupovi s lampicama stoje na vrhu kamenog zida.
- Stoljnjak je jedna ploha bez preklapanja, pa ne titra.
- Aparat s lopticama je prava kutija: 17 loptica leži na dnu iza stakla.
- AI konobar nosi tacnu vodoravno na dlanu i kad je prazna. Uz stol stane ukoso od gosta (`Turned`), da mu tacna ne dođe do glave. Položaji su `Tray Up` i `Tray Down` na konobaru te `Tray Palm` i `Tray Grip` na tijelu.
- Kapci pokrivaju zjenice na svim likovima.
**Novac, blagajna i računalo (19. 12.)**
- Cijene su na podacima u `Assets/Data`: svaki sastojak ima `Price` (meso 3, ostalo 1, sve zajedno 10), pomfrit i pića imaju `Price` 3. Svaka druga porcija istog sastojka je +1 (`Extra Price` na receptu). Cijene se vide kad gost naručuje.
- `RestaurantEconomy` (na objektu Restaurant): sretan gost ostavi 1, 2 ili 3 % napojnice (od 70, 80 i 90 bodova), neutralan točan iznos, a ljut u pola slučajeva plati samo 60 do 95 % računa. Tko ode bez jela ne plaća, a vraćena hrana se ne naplaćuje. Sve se mijenja u Inspectoru.
- Stanje je gore desno (`MoneyHud`), na blagajni na šanku (`CashRegister`) i na računalu.
- Računalo je u spremištu (`ComputerStation`). Ponude su `Place ...` u `Assets/Data`; zasad se samo listaju. Za novu lokaciju dodaj Place Offer i sličicu na dnu ekrana.
- Modeli, ikona novca i slike lokacija: `Tools/make_office.py`.
**Detalji okoliša, vjetar i more (19. 12.)**
- Slike površina (trava, žbuka, pločice, pijesak) su u `Assets/Textures`, crta ih `Tools/make_textures.py`. Samo posvjetljuju i potamnjuju, a boja je na materijalu u `Assets/Materials/Surfaces`.
- Koji dio dobije koju sliku i koliko se što njiše piše u `RestaurantBuilder.cs` (`Painted` i `Windy`).
- Vjetar je shader `Restaurant/Sway`: `Strength` je pomak u metrima, `Speed` brzina. More je `Restaurant/Sea` na materijalu `Waves`: `Height` je visina valova, `Run` koliko se voda diže i spušta uz plažu.
- Prozori kuhinje su prave rupe u zidu (`windowed` u `make_map.py`), a stakla `Kitchen Window` imaju collider pa ništa ne ispadne van.
- Vlati, cvijeće i more nemaju collider.
**Istrošene površine i obli likovi (19. 12.)**
- Svaki model u restoranu dobiva površinu po vrsti: drvo, boja, metal, kamen, pluto, tkanina, hrana, posuđe, koža. Koja boja je koja vrsta piše u `Tools/surfaces.py` (`KINDS`).
- Slike crta `Tools/make_worn.py` (`Assets/Textures/Worn*`, uz svaku ide `_N` za neravnine). Jačina prljavštine je tamo.
- Veličina uzorka, sjaj i dubina neravnina su u `Assets/Editor/WornSurfaces.cs` (`Wear`). Materijali su u `Assets/Materials/Worn`, a model sam pokazuje na njih pa vrijede u svakoj sceni i prefabu.
- Novi model: prije izvoza pozvati `dress(objekti)` iz `surfaces.py`. To ujedno zagladi obline i daje koordinate u metrima.
- Likovi: broj segmenata i obris su u `Tools/make_characters.py` (`N`, `PROFILE`), koža i tkanina su shader `Restaurant/Fish` na materijalu `Guests`.
- Brisanje šanka: `Guest.Wipe(krpa, točka)` drži dlan na krpi i ruka vodi krpu, nikad obrnuto. Potezi su u `BartenderAI.Clean()`. Zjenice su zakrivljene pločice na oku (`pupil` u `make_guests.py`), da ih oko ne reže nazubčano.

### Cijeli stol prima hranu, parovi na početku (19. 12.)
- `TableService` je na svakom stolu (doda ga `SeatingManager` pri pokretanju): pogled na stol + E ili klik poslužuje, a hrana odložena bilo gdje na stolu sama se računa. Prvo gost kojem je napravljena, zatim najbliži koji je želi.
- Nakon otvaranja prva četiri dolaska su parovi: `RestaurantManager.couplesAtStart`. Manja narudžba: `OrderManager.coupleDrink`. Strpljenje: `Habits.couplePatience` (1,4) na objektu Guests.
- Test: FlowTest dio `party`.

## Preostalo
- Mrežni multiplayer (logika je odvojena od unosa, ali ništa se još ne šalje preko mreže).
- Trošenje novca: kupnja lokacija preko računala, nabava.
- Pisane recenzije.
- Više jela i pića.
- Spremanje: novac, povijest narudžbi i reputacija žive samo dok igra radi.

## Poznati problemi
- Unity pri pokretanju igre u testnom načinu ispiše jedan vlastiti `ArgumentOutOfRangeException`; ne dolazi iz koda igre.

## Rezultati testova
18. 12. 2026., automatski prolazi kroz igru u testnoj kopiji projekta (kuhinja, AI kuhar, friteza, raspoloženje, gužva, šanker, konobar, izbornik): **0 grešaka**.
- Kuhinja: otvaranje, narudžba, roštilj, stackovi, slaganje, kanta, pass, sok, kava (oba redoslijeda, kriva šalica, izgubljena ručica), umaci, posluživanje, krivi burgeri, pad hrane.
- AI kuhar: cijela narudžba (jedan burger 24 s na mirnom, oko 33 s zajedno s čitanjem narudžbe), burger točno po želji gosta, dva mesa odjednom, predaja uloge, gašenje i reset, bačanje otpada, igrač na putu.
- Raspoloženje: pozdrav (jednom, samo unutra i prije sjedanja), propušten pozdrav, brza i spora usluga, postupna ljutnja, pad hrane, brza sirova hrana, reputacija, lica svih 16 gostiju.
- Smjena (7 minuta, jedan konobar, AI kuhar i AI šanker: 6 burgera i 13 pića): odlazak ljutog gosta prije i poslije narudžbe, čišćenje passa, najviše 7 gostiju odjednom, ocjena s 50 na 66.
- Gužva (10 gostiju odjednom, 7 minuta): nitko ne ostane zaglavljen, na vratima zna nastati zastoj do 16 s; do stola najdulje 30 s, do izlaza 25 s.
- AI šanker: sok i kava, ljutnja bez tacne, slaganje na tacnu (dva pića 8 s, šest 30 s), tacna maknuta usred slaganja, gost koji ode, predaja uloge.
- AI konobar: od pozdrava do posluženog stola (tri gosta, zadovoljstvo 92–100), svih 68 stolaca dostupno, predaja uloge s punom tacnom, gost koji ode.
- Cijela smjena bez igrača (8 minuta, svo troje AI, s pomfritom): 6 gostiju završilo obrok, jedan otišao ljut, najviše 8 odjednom, ocjena s 50 na 69. Prije pomfrita obroci su bili manji pa ih je prošlo 10.
- Friteza mišem: istresanje, prženje, cijeđenje, grabljenje, blijed, mastan, izgoren i prepuna košara, izlazak usred posla. AI kuhar: tri burgera i tri pomfrita za 110 s.
- Izbornik: sve tri uloge, povratak i Esc.
- Tanjuri (19. 12.): četiri u rukama, peti odbijen, spuštanje, posluživanje, razbijanje, jedenje s tanjura. Burger, pomfrit i dva pića stanu gostu na stol u svih 24 redoslijeda.
- Balans s punom drugom rukom: hodanje i okretanje s 1, 3 i 5 stvari na tacni, ništa ne padne; najveći nagib s pet stvari 7,7° umjesto 5°.
- Balans tanjura (19. 12.): hodajući u zid padne sve (1, 2 i 4 tanjura), lagano hodanje preživi. Slobodno hodanje s četiri: ništa ne padne; trčanje s četiri: 2 od 12.
- Točionik i pranje suđa: cijeli put od krigle do gosta, deset tanjura oprano (2 do 4 s po tanjuru), izlazak usred pranja, puna hrpa čistih. AI konobar: svi gosti posluženi, ali sporije od roka u testu.
- Igrač na putu: kuhar potraži drugi put; ako igrač stoji točno na njegovom radnom mjestu, čeka da se makne.
- Nije testirano: više igrača, duga smjena (preko 10 minuta) i build izvan editora.

- Zalihe i dućan (19. 12.): trošenje, upozorenja i prazne kutije; ulazak u dućan, košara, plaćanje, nošenje kutije i bačve, slaganje na police; narudžba na računalu, kombi i palete; kombi staje pred igračem; izlazak iz dućana s neplaćenom košarom.
- Nije testirano: dostava dok gosti hodaju cestom ispred kombija.

## Zalihe, dućan i dostava
- **`StockManager`** (na objektu `Restaurant`) jedini zna koliko čega ima. Na početku je 100 porcija svega (`start`), upozorenje je na 15 (`low`). Tko god nešto uzme iz kutije, igrač ili AI, uzima odavde; vraćeno se vraća.
- **`Assets/Data/Supply ...`** su namirnice: cijena, porcija u paketu, što ih troši, model i ikona. Nova namirnica = novi `Supply`, dodan u `BuildGoods` (`SupplyBuilder.cs`), i polica u `BuildShop` i `BuildStoreRoom`.
- Gosti naručuju samo ono čega ima. Bez kruha i mesa nema burgera; kad nema ničega, novi gosti ne dolaze.
- **Dućan** stoji u selu umjesto jedne bijele kuće. Košara prima 8 paketa, a bačve (najviše dvije) čekaju kraj blagajne. Kutija i bačva traže obje ruke; prazna tacna sama ode na šank.
- **Web shop** je kartica "Supplies" na računalu, dostava je 5 € (`DeliveryManager.fee`). Kombi stane na ulazu nekoliko sekundi i otvori vrata (`unloading`), a roba se stvori na paletama desno od vrata skladišta.
- **Neplaćena košara** nestane čim igrač izađe iz dućana (`BasketStack.outside`); ništa se ne naplati.
- Roba vrijedi tek kad je netko odnese na police u skladištu (`SupplyRack`).
- Za testiranje: Developer Tools > "Use Up Most Supplies" i "Refill Supplies".
- Kasnije, uz dan i noć: automatska kupnja. Može zvati `DeliveryManager.Order`.

## Dan, noć i vrijeme
- **`DayCycle`** (na objektu `Restaurant`) je sat: dan kreće u 9:30, restoran se sam otvara u 10 i zatvara u 22, noć je od 20. Jedna minuta traje 1,6667 s (`secondsPerMinute`), pa radno vrijeme traje 20 minuta.
- Poslije 22 više nitko ne dolazi. Kad odu zadnji gosti, na užetu na ulazu piše "End the Day": sažetak dana, pa novo jutro. Sat do tada čeka, najkasnije na 23:58.
- **`Weather`** (objekt `World`) mijenja vrijeme svakih 2 do 4,5 sata; omjeri su `sunny` 65, `cloudy` 23, `rainy` 12. Kiša uvijek dođe nakon oblaka. Gosti tada dolaze sporije i sjedaju pod krov.
- **`SkyLight`** miješa boje po satima (`moods`) i pali svjetiljke. Kiša (`Rain.shader`) ne pada kroz krov jer zna visinu svega na karti.
- Za testiranje: Developer Tools > "Skip One Hour" i "Sunny / Cloudy / Rainy Weather".
- Sljedeće: automatska kupnja navečer (`DeliveryManager.Order`).

## Izgled sučelja

- Stil: tamnosmeđe trake, krem kartice, zlatni, zeleni i crveni gumbi. Sličice u `Assets/UI/Wood` i ikone `star` i `coin` crta `Tools/make_ui.py`. Rubovi za rastezanje su u `Wood()` u `UiBuilder.cs`.
- Font `Assets/UI/Fonts/BeachRounded.ttf` pravi `Tools/make_font.py` iz fonta Inter (slobodna licenca OFL, tekst je pokraj fonta).
- Na ekranu: novac i ocjena lijevo, sat desno, ispod sata narudžbe. Namirnice kojih ponestaje su samo sličica i broj.
- `ActiveOrdersHud` ima jednu karticu po stolu (`OrderTicket`), a ista jela svih gostiju za stolom se zbrajaju. Kartica odlazi kad cijeli stol dobije sve.
- `FitWidth` drži obavijest i uputu široke koliko i tekst. `OrderPanel` se smanji kad je stavki malo.

## Odluke o arhitekturi
- **`OrderManager` je jedino mjesto koje zna stanje narudžbi.** Status se računa iz stvarne hrane (`served`, `ready`, `worker`), pa ne može otići u krivo. Ploča, pass i gosti samo čitaju.
- **Stanice imaju zajedničke metode** (`TakeRaw`, `LayOnGrill`, `Make`, `Add`, `Finish`) koje zovu i miš i AI kuhar. AI nema prečaca.
- **`Station.Reserve/Release`** primaju bilo koga (igrača ili AI); tko nestane, sam oslobađa stanicu.
- **`StaffManager`** svaki put pita tko je trenutno tu, pa ulazak, izlazak i promjena uloge ne trebaju posebnu obradu.
- **`StaffAI`** je zajednička osnova AI zaposlenika (hodanje, nošenje, govor, predaja uloge); `ChefAI`, `BartenderAI` i `WaiterAI` samo odlučuju što je sljedeće. Novi zaposlenik = nova klasa, uloga u `StaffManager` i `Employ` u `GuestBuilder`.
- **Izabrana uloga** je `PlayerRoles.Chosen`; scena pokrenuta bez izbornika kreće kao konobar.
- **Meso je cijelo vrijeme isti objekt** (roštilj → stack → burger), pa se ne može udvostručiti.
- **Ruke igrača** su u `WaiterGrab`: po strani jedno mjesto u šaci i jedno na podlaktici. Što ide na podlakticu, odlučuje `Carryable.plate`.
- **Tacna ne dira** hranu na passu (`Carryable.OnPass`) ni šalicu u aparatu (`Pin`).
- **Pass gleda što stvarno stoji na mjestu**, a ne pamti zauzetost.
- **Rečenice gostiju su u `Assets/Data/Customer Dialogue`**, pravila ukusa u `Customer Taste`, pravila kvalitete u `Food Quality Rules`. Mijenjaju se bez koda.
- **Zadovoljstvo se mijenja samo kroz `CustomerController.Experience(događaj, o čemu)`**; isti par se broji jednom, tko god ga javio. Bodovi, pragovi i strpljenje su u `Assets/Data/Customer Taste`. Novi događaj = ime u `SatisfactionEvent`, bodovi u assetu i jedan poziv.
- **`RestaurantReputation`** sluša `OrderHistory.Finished`; ekonomija i popularnost mogu slušati njezin `Changed`.
- **Pozdrav** ide kroz `CustomerController.Greet`, a posluživanje kroz `CustomerController.Bring`; igrač i AI konobar koriste isto.
- **Želja gosta** je `Order.Line.recipe`, složena iz `Recipe.everything` (`Recipe.MadeToOrder`). Šanse se mijenjaju na assetu `Assets/Data/Classic Burger Recipe`.
- **Aparati za piće** dijele `CupMachine`; novi aparat samo odlučuje kada smije točiti. Ručicu drži `FilterDock`.
- **`DishStation`** prima tanjure kroz `Bring()`; zove ga `CustomerController` kad raščisti stol. Točionik je `DrinkStation` s ručicom (`lever`) i `startsItself`.
- **Novo jelo** = novi `Recipe` dodan u `RecipeManager` i `Product` u jelovnik na objektu `Restaurant`.

## Gdje je što
| Što | Gdje |
|---|---|
| Narudžbe, recepti, osoblje, dijalog | `Assets/Scripts/Restaurant` |
| Stanice, stackovi, pass, kanta, ploča | `Assets/Scripts/Kitchen` |
| Zalihe, dućan, web shop i dostava | `Assets/Scripts/Supplies` |
| Tijelo gostiju i kuhara | `Assets/Scripts/Guests` |
| Izgradnja scene | `Assets/Editor` (izbornik Tools > Beach Restaurant) |
| Izvor 3D modela i zvukova | `Tools` |

## Treperenje, collideri, tacna i kuhar
- `Editor/FlatFaces.cs`: svaki uvezeni model traži plohe različitih boja na istom mjestu (one trepere) i manji dio digne 2 mm. Radi sam i za nove modele; `Land.fbx` je izuzet.
- `GuestWork.OutOfFurniture` / `StandClear`: osoblje (`Nimble`) ima trbuh polumjera `belly` (mjeri ga `GuestBuilder`) i staje ispred namještaja; pri sagibanju kukovi idu natrag, a ruke se malo produže.
- `PlayerSceneBuilder.Solid`: živice, grmlje, čempresi, zavjese i hladnjaci s pićem imaju jednostavne collidere; popis `_Deco` dijelova koji su čvrsti je na istom mjestu.
- `ServingTray`: preko tankih dasaka i glava se penje (`rise`), `WaiterBody`: ruka pri prebacivanju prolazi ispod tacne.

## Život na otoku
- Cijeli otok je sada u istom navmeshu kao restoran (`GuestBuilder.AddGuests`, `Scenes/RestaurantFloor.asset`), pa stanovnici hodaju istim kodom kao gosti: `Guest.Travel` (put preko više mjesta: parametar `over`), `Steer`, `GuestRoom.KeepApart`. Vlastito izbjegavanje, guranje iz prepreka i ravne dionice iz starog `GuestIsland.cs` su uklonjeni.
- `IslandLife.cs` samo odlučuje tko kamo ide: šetnja plažom (većinom u istom smjeru), zastajanje i gledanje mora, pozdrav ili kratak razgovor kad se dvoje sretne (`chatty`), ležaljke (`targetLoungers`, `sunbathing`), odlazak kući. Nestaju i pojavljuju se samo kad ih igrač ne vidi.
- `GuestIsland.cs` drži pokrete: `Stroll`, `StepTo` (do ležaljke), `StandAndLook` i lijeganje/ustajanje.
- Tko je vani može postati sljedeći gost (`TryPromoteResident`). Nova prepreka na otoku: staviti joj collider na sloj World i ponovno izgraditi mapu, navmesh je tada zaobiđe.

- Bačve za pivo (`KegBay.cs`, `BeerKeg.cs`, otvor u šanku iz `make_map.py`) nastaju u igri same pod točionikom; spojene su u ovu verziju bez izmjena.

## Kad pada kiša
- **Gosti bez krova** (`CustomerShelter.cs`): ustanu u razmaku od nekoliko sekundi, uzmu što je na stolu i sjednu pod krov; parovi ostaju zajedno. Narudžba ide s njima (`Order.table`, `OrderManager.Moved`), a put se ne računa kao čekanje. Krov = objekt `Roof` ili `Building` (`SeatingManager.UnderRoof`); suncobrani su tek drugi izbor. Ako nigdje nema mjesta, ostaju sjediti i pokušavaju ponovno.
- **Kišobrani** (`GuestUmbrella.cs`, `Brolly.cs`, model radi `Editor/BrollyBuilder.cs`): otvara ih svatko tko hoda vani, a pod krovom se zatvore. Osoblje ih nema. Boje su u `HandUmbrella()`, uvijek po dvije.
- **Otok** (`IslandLife.Rained`): s ležaljki se ustaje i nitko ne liježe, `homeInRain` je udio ljudi koji idu kući, hoda se brže i novi izlaze rjeđe.

## Pića u bocama
- Spunkin, Cunka Cunka i Fentnana (prodaju se po 3 €) i Vino (18 €, kibla s bocom i dvije čaše). Cijene i broj boca u paketu su u `Assets/Data` (`Cunka Cunka`, `Supply Cunka Cunka` ...). Paket od 6 košta 5 €, vino 42 €.
- Sve je prefab `Resources/Drinks Bar` (`DrinksBar.cs`) koji sam dolazi u igru. Stari frižideri u sceni ostaju, a igra ih isključi. Na istom prefabu su i koliko se često što naručuje (`chance`) i koliko boca ima prvi dan (18).
- **Mali frižideri** (`BottleFridge.cs`) su ispod šanka kraj blagajne, svaki sa svojim pićem. Bocu vadi igrač (E ili klik) ili `BartenderAI` (`GetBottle`) i stavlja je na šank ili tacnu.
- **Veliki frižideri** su zaliha: gajba se isprazni s E, a vrata se otvaraju samo dok netko nosi gajbu ili je prazni. Zaliha je zajednička s malima, kao police i kutije u kuhinji.
- **Kupnja**: prazna polica u Beach Marketu i kompjuter (`WebShop.Add`). Pića dolaze u gajbi (`DrinkCrate`). Ako se u dućanu kupe zajedno s hranom, dođu u istoj kutiji, a svaki dio se prazni na svom mjestu (`Supply.bottled`).
- Boca je `Cup` s `bottled`, puna od početka. Iz vina gost pije iz čaša (`Cup.Sip`).
- Veličina boca je u `Tools/make_drinks.py` (`SODA`, `WINE`) i `DrinksBuilder.cs` (`Bottle`); oba broja moraju biti ista. Frižideri, gajba i paketi su složeni za tu veličinu.
- Hvat: sve tanje od 6 cm (`Girth`) igrač, osoblje i gosti drže u šaci (`slimCurl` na `WaiterBody`, `slim` u `GuestPose`). Vino je `onPalm`: nosi se na dlanu kao tanjur, ali se ne prevrće.
- Modeli su iz `Tools/make_drinks.py`, a slaže ih `Editor/DrinksBuilder.cs` (`RunDrinks`).

## Otočić s ribom i brodić
- Sve je jedan prefab, `Assets/Resources/Fish Island.prefab`; `FishIsland.cs` ga sam stavi u igru, pa ga u sceni `Restaurant` nema. Gradi ga `Editor/FishIslandBuilder.cs` (Tools > Beach Restaurant > Rebuild fish island), modele rade `Tools/make_islet.py` i `make_fish.py`.
- Mol glavnog otoka je ispred žute kuće na sjeveroistoku. Mjesto i okret otočića su na dva mjesta koja moraju biti ista: `SeaSurface.Islet` / `IsletYaw` i `CENTRE` / `TURN` u `make_islet.py` (more se tada ponovno izrađuje, `Sea.fbx`).
- `MotorBoat.cs`: iz broda se izlazi samo pristajanjem (E blizu mola, `Dock`). Pri ulasku se tacna sa svime na njoj vrati na šank (`TrayMat.SendBack`). Kutije voze u `BoatCargo`.
- `IRide` je zajednički za romobil i brod (`WaiterMotor.Ride`), natpis na dnu je `RideHud`.
- Sloj `GameLayers.Edge`: nevidljive ograde uz more zaustavljaju samo igrača, s tacnom i bez nje.
- Riba (`Assets/Data/Supply Fresh Fish`) se kupuje samo na otočiću u kutiji, a kutija se prazni u frižider za ribu. Od nje je jelo `Fish of the Day` (8 €).
- **Trgovina za pecanje** (`Tackle Shop`, umjesto desne kuće; model i štapovi iz `Tools/make_tackle.py`): tri štapa (80, 300 i 900 €, svaki se kupuje jednom) i tri mamca u pakiranju od 10 (5, 15 i 40 €). Cijene su u `BuildTackleShop` (`FishIslandBuilder.cs`) ili na prefabu, na svakom `TackleItem`.
- `FishingGear.cs` pamti što igrač ima i sprema se u `SaveGame`. Tu je i ulov koji još nije predan (`Catch`, `AddCatch`, `TakeCatch`).
- **Pecanje** (`Fishing.cs` na brodu, prozori `FishingPanel.cs` / `Resources/Fishing UI`): kupljeni štapovi stoje u brodu. **F** na dubokoj vodi (8 m od obale) gasi motor i otvara izbor mamca (klik ili 1–3). Kad plovak potone klikneš, pa držiš lijevu tipku i puštaš kad riba vuče, inače pukne konac. Q mijenja mamac, F prekida. Uvijek se koristi najbolji štap; jači štap drži jače ribe.
- **Ribe** su u `Assets/Data/Fish *.asset` (udio, udio u hot zoni, snaga, cijena): gliste 70 % Common Fish (10 €) i 30 % Rare Fish (20 €), škampi 75 % Big Fish (30 €) i 25 % Sunset Jewelfish (40 €), varalice 75 % Midnight Marlin (70 €) i 25 % Golden Emperor (120 €). Cijene prve tri su na jelu (`Assets/Data/Common Fish.asset` itd.).
- **Hot zone** (`HotZones.cs`, na prefabu `Fish Island`): tri plutače sa zastavicom na nasumičnim mjestima, vide se i na karti. Ondje riba grize dvostruko brže, a bolja vrsta je češća (gliste 50/50, ostali 55/45). Nakon 6–10 ulova zona se preseli. Položaj zona se ne sprema.
- **Ulov**: kad brod pristane kod restorana, prve tri vrste dođu u kutiji igraču u ruke (`FishGrill.PackCatch`) i nosi ih u skladište. Egzotične ostaju na ledu u brodu i prodaju se ribaru u Fish Shopu (`FishBuyer.cs`). Pri učitavanju igre jestivi ulov ide ravno u frižider (`BringIn`).
- **Frižider za ribu** (`FishFridge.cs` uz `SupplyRack`, na prefabu `Resources/Fish Grill`) stoji u skladištu između polica s povrćem i umacima. Vrata se otvaraju samo kad se prilazi s kutijom u kojoj je riba i dok se ona slaže.
- **Pečenje ribe** (`FishGrill.cs`, `GrillFish.cs`) je ručna igra kao meso: riba s leda na rešetku, klik je okrene, pa na tanjur; zagorjela u kantu. Svaka strana: 10 s pečena, 19 s prepečena, 28 s zagorjela (`Assets/Data/Fish Cooking`). Roštilj stoji iza kuhara umjesto stola sa začinima; taj stol (`AssemblyTable`) u sceni ostaje, a igra ga sama isključi. Kad nijedan igrač nije kuhar, ribu isto tako peče `ChefAI`.
- **Gosti i riba**: dok je ima, 45 % gostiju naruči ribu umjesto burgera (`fishChance` u `OrderManager`).
- Modeli su iz `Tools/make_catch.py`, a sve slaže `Editor/FishingBuilder.cs` (`RunFishing`). Podatke koji već postoje u `Assets/Data` ne prepisuje.

## Mapa
- `MapScreen.cs`: gusarska karta na svitku. Mala dolje lijevo, velika na M (zatvara se s M ili Esc). Uz otvorenu mapu se normalno hoda i vozi; kotačić miša približava i udaljava, do oba otoka. Lik je u sredini, sjever je gore. Prozor ili kuhinjska stanica zatvori mapu. Prefab `Resources/Map UI` sam dolazi u igru.
- Crtež nastaje iz scene: `Editor/MapBuilder.cs` (Tools > Beach Restaurant > Rebuild map). Pokrenuti ponovno kad se na otocima nešto veće pomakne ili doda.
- Koliko se vidi: `walking`, `riding`, `opens`, `nearest`, `widest` (u metrima) na prefabu.
- Novo mjesto na mapi = jedan `Add(...)` u `MapScreen.Start` i sličica (`SaveSign`).
- Držanje M (`hold`, pola sekunde) makne ili vrati malu mapu; izbor se pamti (PlayerPrefs `map.away`). Kratki M zato djeluje tek kad se tipka pusti.

## Tech Market
- Dućan za romobile i robote na mjestu jedne roze kuće (`HouseD`, desno od kamene u ulici Beach Marketa). Prefab `Resources/Tech Market` dolazi u igru sam i makne kuću; `TechMarketPreview.cs` ga pokazuje i u Scene pogledu, ništa od toga se ne sprema u scenu.
- Romobil se sada prodaje ovdje (`ScooterShopDisplay` s poljima `price`, `park`, `where`, `keeper`), a ne više u Beach Marketu.
- Tri mjesta za romobile (`scooterPlaces`) i tri za robote (`robotPlaces`); prazna imaju natpis COMING SOON. Robot se zasad samo gleda (`ShowPiece`).
- Modeli: `Tools/make_tech.py`. Slaganje: Tools > Beach Restaurant > Rebuild tech market. Trava ispod dućana izrezana je u `make_map.py` (`grass`).

## Plaža s ležaljkama
- Velika plaža na zapadu s 15 ležaljki i suncobrana, štandom i drvenom stazom. Prefab `Resources/Beach Club` dolazi u igru sam; `BeachClubPreview.cs` ga pokazuje u Scene pogledu, ništa se ne sprema u scenu.
- `BeachClub.cs`: cijena posla (`price` 8000), najam (`fee` 10), najviše najmova na dan (`perDay` 30, dakle 300 €), sati (`hours`) i trajanje (`stay`). Sve se mijenja na prefabu. `BeachSeller.cs` je razgovor s prodavačem: prvi klik ponuda, drugi kupnja.
- Ljudi s otoka (`IslandLife`, ciljevi `ToStand` i `AtStand`) dođu do štanda, plate i legnu. Prije kupnje novac ide prodavaču. Kad pada kiša, ne iznajmljuje se. Tko je platio, ne može postati gost restorana dok leži, osim ako nema nikog drugog.
- Nova obala je na dva mjesta koja moraju biti ista: `COAST` u `Tools/make_islet.py` i `mainPoints` u `SeaSurface.cs`. More i pijesak radi `Tools/make_beach.py` (sada ono izrađuje `Sea.fbx`).
- Hodanje: pijesak ima svoj navmesh (`Scenes/BeachFloor.asset`), spojen sa starom plažom kroz `bridges`. Nevidljivu ogradu u moru slaže `BeachClub.MoveEdge`.
- Slaganje: Tools > Beach Restaurant > Rebuild beach club.

## Spremanje igre
- `Core/SaveGame.cs` sprema sam: svakih pola minute, sekundu nakon kupnje, svako jutro (natpis "Game saved") i pri izlasku. Jedna igra, datoteka `save.json` u `Application.persistentDataPath`; `save-backup.json` je prethodno spremanje (uzima se ako je prva oštećena), `save-previous.json` igra prije zadnjeg "New Game".
- Pamti se: dan, sat, vrijeme, današnji rezultat, novac, ugled, zalihe, bačva pod točionikom, brod, plaža i romobili (boja i mjesto). Roba koja je plaćena, a nije na policama (kutije, dostava, bačve), sljedeći put je na policama.
- Ne pamte se gosti, narudžbe, hrana u izradi, neplaćena košarica i mjesto igrača. Posao se bira svaki put.
- Glavni izbornik: uz spremljenu igru Play postaje Continue i dođe New Game (dva klika). Gumbe dodaje `MainMenu.OfferSaved`, scena je ista. Play iz scene `Restaurant` u Unityju nastavlja spremljenu igru.
- Nova stvar koja se kupuje: polje u `SaveGame.Data`, red u `Collect` i red u `Restore`.

## Robot konobar
- Kupuje se u Tech Marketu (`RobotShopDisplay`, `cost` 3000), jedan od tri boje; isključen se stvori na svom mjestu u skladištu, između računala i bačvi (`WaiterRobot.Home`). Baterije su na pultu (`BatteryStand`).
- `WaiterRobot.cs`: izgled, prekidač (E) i baterija. Puna traje `Life` 6 sati na satu, troši se samo dok je uključen i dok je restoran otvoren ili ima gostiju. `BatteryPrice` 30. Nova se stavlja s E kad padne na 20 %. Na 5 % (`Reserve`) ili kad ga se isključi, robot odnese ono što je na policama i vrati se u skladište (`WaiterAI.Finishing`).
- Posao radi `WaiterAI` (`Become`): robot preuzme mjesto AI konobara, nosi na četiri police (`RobotShelves`) i ne pozdravlja goste. Radi i kad je igrač konobar; dok je igrač u restoranu (`nearby`), goste i hranu mu prvo prepušta `politeness` 12 sekundi.
- Gosti: `Habits.robotLimit` 55 (nikad sretni, zato nema napojnice), `robotGrudge` 0.08 (toliko ih je na kraju ljuto). Vrijedi čim robot uzme narudžbu ili nešto donese.
- Dok robot radi, barmen pića stavlja na šank, a ne na tacnu igrača.
- `TechMarket.SellRobots` pri pokretanju igre postolja pretvara u prodajna. Sprema se u `SaveGame` (boja, uključen, baterija, rezervne baterije).

## Beach Café (nova scena)
- Scena `Scenes/BeachCafe.unity`: dugačka drvena promenada preko slane močvare i kroz borovu šumu na pijesku, završava iza šanka. Kafić ima tamni drveni pod, stupove i krov od trske, 23 okrugla stola s narančastim stolicama, kućicu brze hrane s prozorom i dugi šank ispod njene desne strane. Na plaži suncobrani od slame s ležaljkama, preko mora planine.
- Ulaz: gumb "Beach Café" u glavnom izborniku (`MainMenu.OfferCafe`). Esc pauza, Enter iz pauze natrag u glavni izbornik. Scena je u build listi (`SceneList`).
- Igra (`Scripts/Cafe`): gosti dolaze promenadom i plažom (`CafeService`), sjednu i iznad stola piše što žele (piće, često i hrana). Pića se uzimaju za šankom s E (`CafeStation`: kava, pivo, sok, boce u frižiderima, vino). Hrana se naručuje na slikama izbornika lijevo od prozora (burger, pomfrit, riba dana, velika riba) i nakon `cookTime` 7 s stoji na pultu prozora. Donešeno se poslužuje E (ili klik) na stolu (`CafeTable`); gosti pojedu, plate s napojnicom i odu. Tko čeka dulje od `patience` (170 s) ode bez plaćanja.
- Novac kafića je zaseban (gore desno) i ne sprema se. Nema AI konobara ni kuhara, nema dana/noći ni vremena.
- Modeli: `Tools/make_cafe.py` (u `Models/Cafe`), slaganje: Tools > Build Beach Cafe (`CafeBuilder.cs`). Obala je na dva mjesta: `shore()` u make_cafe.py i `Shore()` u CafeBuilder.cs.
- Kuće (HouseA do HouseG, na svim otocima) radi `Tools/make_houses.py`. Boja zida mora ostati prva u zidovima i četvrta u `_Deco` dijelu, jer scene na ta mjesta stavljaju svoju žbuku.
- Letenje za testiranje: Developer Tools > Fly ili F9 (`WaiterMotor.Fly`). Space gore, Ctrl dolje, Shift brzo.
- Ljudi izlaze iz kuća i idu kući kroz vrata (`HouseDoor.cs`, `GuestHouse.cs`); restoran i `IslandLife` više ne stvaraju nikoga na cesti.
- Stanovnici Covea: `CoveLife.cs` (broj ljudi, koliko ih sjedi). Pod za hodanje i stolce slaže `CafeIslandBuilder.cs` (`Scenes/CoveFloor.asset`).
- Cove Bar: `CoveBar.cs` (cijena 10 000, dnevno 500, plaće 70 + 70, isplata na kraju dana), `CoveBartender.cs`, `CoveWaiter.cs`, kupnja `CoveOffer.cs`. Opremu i osoblje slaže `CoveBarBuilder.cs`.

## Co-op (this copy only)
- Step 1 done: `Assets/Scripts/Net` (NetLink = Unity Transport, Coop = session, CoopWorld = clock/weather/money/open, RemotePlayer = how others are seen, CoopPage = menu). Port 7777 UDP, up to 4 players, the host owns the world and the save.
- Step 2 done: guests, staff, food on tables, chairs, doors, speech, sounds, orders, money (`CoopCast`, `CoopLooks`, `CoopTrack`, `GuestCoop`, `CustomerCoop`). The host simulates, the others only show it. A friend can greet, take orders, say hello and open/close (`Coop.Wish`).
- Step 3 done: carrying, tray, serving, kitchen, bar, dishes, trash (`RemoteHands`, `CoopThings`, `CoopKitchen`). Everything runs at the host: `RemoteHands` is a friend's PlayerInteractor there. A friend grabs at once and claims it (`Claim`), owns it until it lies still (`Release`); the host can refuse (`Taken`) or give (`Given`).
- Stations: the friend only views (`Station.Viewing`) and sends his mouse; the host works for him (`Station.Engaged`, `Player.Remote`). Use `PointerRay/PointerDown/PointerHeight` in stations, never `Player.Input`. Moving parts go through `CoopCast.Gears`.
- Models that can break need Read/Write enabled, otherwise broken plates report errors in a build.
- Step 4 done: ball, scooters, boat, fishing, van, orders, boxes, kegs, baskets, shops, robot, Cove people. `CoopKeepers`: whoever holds or rides a thing (`IKept`) simulates it and tells the others, the host decides who gets it. `CoopGoods`: what is owned, keg, stock of the van, fishing gear, hot zones (host tells, friends report). `CoopStand`: a box, keg or the robot of the host in a friend's game. `BoatGuest`: passengers in the boat.
- Use `p.CanTake(item)` and `p.Both` on `PlayerInteractor`, never `p.Grab`: a friend has none at the host. `p.Hear(text)` and `Coop.SayToAll/SayTo` for messages.
- The beach cafe is a scene of its own and not part of co-op.
- Step 5 done: invites and saving. `Router` asks the host's router for a way in (UPnP) only when he clicks "Invite over the Internet", `Invite` is the 12-letter code (address, port, secret, checksum). Friends have names, and the save keeps `friends` with job and place (`SaveGame.Remember/Known`, `Coop.PutBack`).
- `RelayWay` (Unity Relay, package com.unity.services.multiplayer) is used as soon as the project has a cloudProjectId, otherwise `Router` (UPnP). `NetLink` has several `Road`s: friends in the house come straight, the others through the relay. Linked to the Unity Cloud project "We Got an Order"; tested with the real service, two games on one computer.
- The pause menu can host the running game: it is saved and loaded again (`Coop.HostFromHere`).
- Whoever's job a player takes goes home (`StaffManager.Update`, `StaffAI.GoHome`), also for a friend, and comes back when the job is free. Only the host decides this.
- `NetLink.Far` (development builds) plays with lag and loss. Test builds have their own save folder (product name + " TEST") and use another port, because the owner may be playing.
- Raise `Coop.Version` whenever a message changes.

## Start of the game
- No Unity splash screen. `TrailerIntro` plays `Assets/StreamingAssets/Trailer.mp4` before the main menu; any key or click skips it. To change the film, replace the file (also possible in a finished build).
