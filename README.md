# Symbiote · Windows x64

[![Windows](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml/badge.svg)](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml)

Klipp ut en levande del av ett programfönster. Läs av text eller färg, dra en kabel till en annan ruta och visa resultatet som en graf. Svenskt gränssnitt, lokala regler och valfri MCP-koppling. Version 1.2.0 för Windows x64.

![Översikten med en beräknad differens, Bläck och utvalda verktyg](docs/studio.png)

## Kom igång

1. Hämta **Symbiote-win-x64** från en godkänd [Windows-körning](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml). Packa upp och starta Symbiote.exe på Windows 10 version 2004 eller senare, helst Windows 11. .NET följer med. Bygget är osignerat.
2. På en tom arbetsyta öppnas [Studion](docs/welcome.png). Välj **Prova demo** för att skapa två simulerade mätvärden. Välj **Koppla → Differens → Skapa levande graf**. Du får en tredje ruta med A − B. För pekaren över grafen för att läsa av tid och värde. Klicka på **Regel**, skriv ”över 35” och bekräfta.
3. För en riktig källa väljer du **Välj område** på startsidan eller **Nytt utsnitt** i verktygsfältet. **Win + Skift + X** och dubbelklick på ögat i systemfältet fungerar också. Dra över exempelvis siffrorna i Kalkylatorn. Esc avbryter. Markeringens mitt väljer ett fönster, kanterna klipps till fönstret.
4. Flytta en ruta med musen och skala med hjul eller nedre högra hörnet. Högerklicka för att välja vy, genomskinlighet, fästa överst, pausa, kopiera, byta källa, stänga av OCR eller exportera CSV. Ctrl+C kopierar avläst text eller bilden när text saknas.
5. Klickgenomsläpp återställs från systemfältet. Där kan du också starta demon igen, hitta försvunna rutor och avsluta. Ta bort beräknade rutor före deras källor.

![Demon med två fristående mätare och en beräknad differens](docs/preview.png)

## Studion i 1.2

Öppna **Studion** med ögat uppe till vänster på en ruta eller från menyn i systemfältet. Välj källa under **Mina utsnitt**. Översikten visar bilden, avläsningen eller den senaste historiken. **Visa ruta** tar fram originalet på skrivbordet. Fästa rutor lämnar tillfälligt plats när Studion eller en verktygsdialog har fokus.

- **Ctrl + K** söker i alla 13 verktyg. Prova att skriva `what if` med differensen vald. Tryck **Enter** för att öppna första träffen. Testa ett annat värde för A och jämför med grafen, som fortsätter följa mätningarna.
- I [Alla verktyg](docs/library.png) kan du filtrera på arbetsyta, analys eller anslutningar. Klicka på stjärnan eller tryck **Ctrl + D** med fokus på ett verktyg. Favoriter sparas som verktygsnamn bredvid arbetsytan i en fil som slutar på `.favorites`.
- **F1** visar hjälp. **Esc** tömmer sökningen, går tillbaka till översikten eller stänger Studion. Rutor och övervakning fortsätter när du stänger Studion.

## Utvalda verktyg

**Börja i Studion → Evolution Engine → Prova demo.** Tre simulerade rutor visar inkommande jobb, bearbetade jobb och kötryck. Sökningen försöker hitta ett värde som visar om kötrycket går över 20 om sex sekunder. Jämför formeln med vad du själv hade räknat ut. Använd **Ta till rådet** för att granska rapporten eller **Granska larm** för att prova regeln på en ny ruta.

### Ghost Windows

![En Ghost-vy med två levande källor och en beräknad differens](docs/ghost.png)

1. Välj **Ghost Windows → Välj rutor**. Kombinera upp till 48 befintliga bildutsnitt, tal och beräkningar. Ett bildutsnitt kan till exempel visa en tabell från ett annat program. Den underliggande tabellen är en spegling. Använd Stitch och Visual SQL för att bearbeta rader.
2. Välj kolumnantal eller Auto. Dra ett kort till ett annat för att byta plats. Sök på namn, avläst text eller värde och filtrera på exempelvis aktiva larm. Peka i en graf för att jämföra alla tal vid samma mättillfälle. Saknas en mätpunkt visas ett streck. Bildutsnitt förblir live. Flytta pekaren utanför grafen för att återgå till nuläget. Högerklicka för att se kopplingar i vyn eller öppna rådet. Dubbelklick visar originalrutan i Symbiote.
3. **Göm original** döljer flytande rutor tills vyn stängs. Delade och inspelade rutor behålls synliga. Mätningarna fortsätter. Du kan också visa rutorna från ögat i systemfältet.
4. Namnge och spara vyn. Byt namn för att spara en kopia. **Genväg** skapar en Windows-genväg till exe-filen med vyns lokala ID. Välj Start-menyn eller en egen mapp. Öppna sparade vyer från systemfältet eller **Öppna**. Om exe-filen flyttas behöver genvägen ersättas.

Namnet, ordningen, kolumnvalet och rutornas ID sparas lokalt i klartext bredvid arbetsytan i en fil som slutar på `.ghost.json`. Inga mätvärden sparas i profilen. En vy refererar till samma rutor även om du byter källa. Nätverksrutor från Hive är tillfälliga och kan inte sparas. Filtret gäller bara medan fönstret är öppet.

### The Council

![Rådets tre roller, underlag och förhandsvisning i Windows](docs/council.png)

Välj ett utsnitt och öppna **The Council**, skriv en fråga och kontrollera underlaget. **Välj underlag** tar en ögonblicksbild av upp till åtta rutor, högst 60 avläsningar och sex larmtider per ruta. Standardläget använder S1, S2 osv. Namn och avläst text kräver ett eget val. Rapporter som kommer från Bläck eller Evolution kan redan innehålla namn. Läs och redigera alltid underlaget, även om det bara består av tal. Förhandsvisningen visar hela uppdraget för vald roll.

- Codex utreder en möjlig orsak, Claude Code letar motbevis och Antigravity föreslår ett experiment.
- **Kopiera uppdrag** fungerar med alla tre. Klistra in i klienten och kopiera svaret tillbaka till höger. När första svaret fyllts i låses frågan och underlaget för att hålla fallen jämförbara. Växla flik för nästa svar. Varje flik visar om ett svar finns.
- **Kör med klient** finns för moderna, redan inloggade installationer av codex.exe och claude.exe. Välj en betrodd exe och bekräfta varje överföring. Klienterna startas i en tom tillfällig mapp med uppdraget via standardindata. Codex körs med skrivskydd och Claude med tom verktygslista. Tre minuters tidsgräns. Vid inkompatibla flaggor eller installation via kommandoskript använder du kopiering. Antigravity använder manuell överföring.
- **Jämför svar** grupperar svaren lokalt efter de kategorier modellerna själva angivit och visar hypoteser, motbevis och experiment sida vid sida i text. Kontrollera originalsvaret vid avvikande format. Två svar i samma kategori kan beskriva olika orsaker.

Ingen klient startas vid öppning. Att använda en klient kan skicka data till en modellleverantör, belasta ditt abonnemang och skapa loggar där. Behörigheter och lagring beror på klienten och dess konfiguration. Symbiote sparar inga rådsärenden på disk. Urklippshistorik kan behålla det du kopierar.

### Bläck som observatör

Välj Bläck, sätt en gräns för huvudrutan och kryssa i upp till sju andra rutor. Klicka på Bläck för att fråga **Varför?**. Bläck tittar efter ovanligt långa perioder med oförändrade värden, samtidiga avvikelser och stark samvariation på minst 30 gemensamma sekunder. Upp till 240 avläsningar per ruta används. En beräknad ruta och dess källa kan förstås samvariera. Ett samband säger inget säkert om orsaken.

Med **Följ avvikelser** rör sig Bläck till en synlig ruta och kan peka ut ett par med en tillfällig tentakel. Dra i Bläck för att stanna. Välj **Viktigt för mig** eller **Visa mer sällan** för att påverka rangordningen av tips under sessionen. Tre tips av samma typ på en ruta som visats i minst tio sekunder vardera och försvunnit utan att öppnas sänker den relativa prioriteten ett steg. Automatiska sänkningar kan inte dölja tips helt. Bläck kan också föreslå en sparad Ghost-vy som innehåller rutan. Det ändrar inga larm. Återkoppling glöms vid källbyte, borttagning och omstart. Ett godkänt kontrollresultat från Evolution kan visas som ett tips när Bläck följer målet.

### Evolution Engine

![Evolution testar en regel mot senare mätningar i demon](docs/evolution.png)

**Larmmönster** jämför målet och de markerade rutorna med varandra. Två serier flaggas om minst fem larm sammanfaller inom två sekunder och täcker minst 90 procent av båda serierna. Med minst sju larm letar Symbiote även efter regelbundna intervall på minst 15 sekunder och kontrollerar de två senaste intervallen separat. Analysen omfattar högst 128 larm per ruta från den senaste timmen. Inga regler tas bort.

Välj ett mål, en övre gräns och ett försprång på 1–600 sekunder. Markera 1–8 andra rutor med numerisk historik. För **Sök vid vila** behöver fönstret vara öppet. Efter tre minuter utan tangentbords- eller musaktivitet körs sökningen högst var tionde minut. Windows anger tiden sedan senaste inmatning. Inga tangenttryckningar registreras.

- Sökningen arbetar lokalt på högst en timmes historik i RAM. Den provar enskilda ingångar och kombinerar de bästa uttrycken med ytterligare ingångar i två omgångar. Tillåtna operationer är addition, subtraktion, multiplikation och division. Villkoren är över eller under ett tal.
- Källorna matchas per hel sekund. Saknade punkter hoppas över. Målet och rutor beräknade från målet får inte användas som ingångar. Det behövs minst 60 numeriska mätsekunder i målet, 30 gemensamma träningspunkter och 15 kontrollpunkter. Båda delarna behöver minst fem utfall på vardera sidan av villkoret.
- Ett uttryck väljs på äldre mätningar med ett litet avdrag för fler steg. Träningsutfall som sträcker sig in i kontrollperioden lämnas utanför. Vinnaren prövas på den sista tredjedelen av tidsserien. Balanserad träffsäkerhet är medelvärdet av andelen korrekt identifierade positiva respektive negativa utfall.
- Båda resultaten måste nå 70 procent för att larmet ska kunna godkännas. Ett godkännande skapar en eller två nya rutor och lägger ett larm utan ljud på den sista. Du kan ta bort larmet från rutans regelmeny. Ingen regel aktiveras av sökningen själv.
- Resultaten räknas per mätpunkt. En lång incident ger många relaterade punkter. Larmens spärrtid och flankdetektering innebär att antalet aviseringar blir ett annat. Kontrollera på ny historik före praktisk användning, särskilt efter upprepade sökningar eller om flera rutor delar källa.


## Fler verktyg

### Portals och Reality Brushes

Klicka på **Portals**, rita i ett annat öppet fönster och aktivera det. Portalen är en klickgenomsläpplig spegling som visas när målfönstret är aktivt. Den följer fönstrets flytt och storlek med relativa koordinater. Klick går till programmet bakom. Lagren tas bort från ögats meny och sparas inte vid avslut.

**Reality Brushes** använder rektanglar. Markera ord med Highlight, skriv en anteckning med Explain eller gör en sensor med Monitor. Translate översätter enskilda ord med en lokal engelsk-svensk ordlista och egna par som Invoice=Faktura. Calculate multiplicerar enskilda tal med en angiven faktor och lägger på en enhet. Kontrollera OCR-tolkningen. Redact är bara ett visuellt lager. Använd aldrig Redact för att skydda hemligheter. Underliggande information kan synas vid skärmdelning, fönsterbyte och inspelning.

### What If, Forensics och Muscle Memory

- **What If** tar en ögonblicksbild av den öppna beräkningskedjan. Ange min, max och värde för varje valfri ingång och tryck på knappen bredvid. Samma min och max låser ingången. Välj målruta och önskat resultat för att söka en lösning. Saknade ingångar simuleras som 0. Titta på restfelet, särskilt vid division och logiska villkor. Sökningen är numerisk och hittar inte alltid en exakt lösning. Simuleringen skriver aldrig till källor, larm, historik, MCP eller nätverk.
- **Forensics** visar upp till 3 000 ändringar och larm från vald ruta och dess källor. Visa alla källor tar med övriga rutor. Dra reglaget, välj en rad eller hoppa till föregående larm. Med Black Box redan aktiverat syns närmaste tillgängliga bilder inom en sekund från upp till fyra rutor. HTML-rapporten täcker ±30 sekunder kring markören och innehåller mätningar och text. Bilder kräver ett aktivt val, högst 20. Granska rapporten före delning. Tidsordning är inte bevis på orsak.
- **Muscle Memory** använder ID som PROJ-42. Skriv ett ID i ärendelistan och välj Öppna, eller ange prefixet PROJ och välj Följ ID på ett snävt textutsnitt. Två mätningar med samma ID krävs för byte. Välj rutor, placera dem och spara anteckningar, filreferenser och ett SQL-utkast. Hämta SQL kopierar den aktuella frågan från Visual SQL. Texten återställs som utkast. Inga dokument öppnas och ingen SQL körs automatiskt. Dolda rutor fortsätter mäta. När fönstret stängs slutar ID-bevakningen. Glöm raderar ett sparat ärende. Vyer gäller befintliga rutor, inte godtyckliga externa program.

### Bläck och DNA

![Bläck reagerar på belastning i demonstrationen](docs/pet.png)

- **Bläck** reagerar på valt mätvärde, en övre eller undre gräns, aktiva larm och några statusord. Till exempel ger failed och error panik, build och deploy rörelse och offline visar att data saknas. Efter 16 sekunder utan ändrat textvärde kan Bläck somna om inget kräver uppmärksamhet. Dra för att flytta, högerklicka för att stänga.
- **DNA** skapar recept i JSON eller som en QR-kod i en PNG-fil. Större recept kräver JSON. Beroenden följer med. Importen binder varje ingång till en lokal ruta som du väljer och skapar nya vyer och beräkningar. Använd rätt typ av källa med samma enhet och eventuell lokal Lab-kalibrering. Kontrollera namn och larmtexter före delning. De ingår i receptet. Bilder, mätvärden, fönsteridentifierare, API-nycklar, delningsrättigheter och automatisk kopiering följer inte med. Ett recept är inte krypterat. Distill används för att paketera själva programmet.

### Invisible API

Tjänsten är avstängd från början. Välj **Starta lokalt**, välj en ruta, ange alias exempelvis order-count, fyll i eventuell enhet och välj **Dela tal**. API:t lyssnar på http://127.0.0.1:47391. Endast den här datorn har åtkomst. Den tillfälliga nyckeln ger åtkomst till alla sensorer som du delar i API-panelen. Kopiera nyckeln, öppna Swagger UI och använd Authorize. Stängning av panelen stoppar inte tjänsten. Återkalla en sensor eller välj **Stoppa och återkalla**. En ny session får en ny nyckel.

| Sökväg | Funktion |
| --- | --- |
| /swagger/index.html | Swagger UI på den lokala datorn |
| /openapi.json | OpenAPI 3-schema utan mätvärden |
| /api/sensors | Alla uttryckligen API-delade värden |
| /api/sensors/order-count | En sensor med valt alias |
| /ws | WebSocket med hela listan vid uppdateringar |
| /metrics | Prometheus-mätvärden |

Använd Authorization med Bearer-nyckeln för data, mätvärden och WebSocket-anslutning. Sätt aldrig nyckeln i en URL. Dokumentationen och schemat är åtkomliga lokalt utan nyckel. Använd en WebSocket-klient som kan ange egna HTTP-huvuden. Anrop från främmande webbsidor blockeras. Skapa SDK skriver en mapp med OpenAPI, Python, TypeScript, C# och PowerShell utan nyckel. Python och PowerShell läser SYMBIOTE_TOKEN. TypeScript-klienten är avsedd för exempelvis Node.js.

~~~powershell
# Kopiera den lokala API-nyckeln i Symbiote först.
$env:SYMBIOTE_TOKEN = Get-Clipboard
$headers = @{ Authorization = "Bearer $env:SYMBIOTE_TOKEN" }
Invoke-RestMethod -Uri http://127.0.0.1:47391/api/sensors -Headers $headers
Remove-Item Env:\SYMBIOTE_TOKEN
~~~

Mätvärden markeras stale när ett tal saknas eller om mätningen är äldre än sex sekunder. Tiden gäller avläsningen. Ett program som visar ett fruset värde kan fortfarande mätas. Ingen OCR-text eller bild skickas via API eller Hive. Delning med MCP är en separat, mer omfattande behörighet.

### Hive Mind

Använd endast datorer och nät där du har tillstånd. Tjänsten gör inga automatiska ändringar i brandväggen. Starta den enbart på sändaren.

1. Välj en lokal privat IPv4-adress i Hive-panelen, starta TLS och bekräfta. Tjänsten använder TCP 47392 på just den adressen. Windows kan fråga om nätverksåtkomst.
2. Välj en sensor, sätt alias och eventuell enhet, välj **Dela tal** och sedan **Kopiera parkod**. Koden är en hemlighet för den sensorn och innehåller adress, nyckel och certifikatets SHA-256. Överför den via en godkänd säker kanal. Alla som får koden och har nätåtkomst kan läsa det delade talet.
3. På mottagaren kopierar du koden, väljer **Anslut via kod**, kontrollerar avsändare och certifikat och bekräftar. Ingen server behövs där. Rutan kan kopplas till lokala beräkningar. Upprepa för fler sensorer.
4. Ta bort mottagarens ruta för att koppla från. Återkalla på sändaren för att göra koden obrukbar för alla. Parkoppling, server och fjärrberoende rutor är sessionsbundna. Starta om och parkoppla på nytt efter högst 72 timmar. Båda datorerna behöver rätt tid.

Nycklar lagras inte av Symbiote på disk. Windows urklippshistorik eller synkronisering kan lagra kopior. Ärendevyerna sparas i klartext i en fil som slutar på .contexts.json intill arbetsytan. Granska även vilka namn, mätvärden och dokumentreferenser du får använda på jobbet.

### Verifiera bygget

Zippen innehåller filen SHA256SUMS.txt för kontroll av Symbiote.exe och packages.json med NuGet-beroenden. Jämför även kontrollsumman med byggloggen i GitHub Actions. En kontrollsumma ersätter inte en digital signatur. Programmet är osignerat. De automatiska TLS-testerna använder två ändpunkter på samma dator.

## Börja med två system på 30 sekunder

Högerklicka på ögat i systemfältet, välj **Stitch och Visual SQL** och sedan **Demo**. Kunder innehåller åtta företag, Fakturor innehåller sju belopp. Klicka på **Saknas i höger**. Lyra, ID 102, är kunden utan matchning. **Koppla** visar alla åtta igen. Demot använder bara fiktiva uppgifter.

Öppna övriga verktyg genom att högerklicka på en ruta och välja **Verktyg**. Bildverktygen kräver ett riktigt bildutsnitt. De två simulerade mätvärdena räcker för att prova grafer, prognoser och export av en egen app.

### Stitch, Visual SQL, Ghost Columns och Follow Me

1. Välj ett område med tabellens rubrik och några rader i ett öppet fönster. Använd ett unikt stabilt ID i första kolumnen. Aktivera OCR.
2. Välj **Verktyg → Stitch**. Klicka på **Läs rubriker** för att prova automatisk kolumnindelning. Justera med klick mellan kolumner. Klick nära en linje tar bort den. Kontrollera rubrikerna eller skriv dem med kommatecken, exempelvis ID,Kund,Belopp. Ange ett unikt tabellnamn. Klicka på **Använd**.
3. Scrolla långsamt i källan med överlapp. Låt varje sida ligga stilla minst ett par sekunder. Insamlingen läser de synliga raderna ungefär en gång per sekund. Systemet kan missa rader och feltolka ID. Samma ID uppdaterar en befintlig rad. **Granska** pausar inläsningen och visar ändrade eller ofullständiga rader i orange. Redigera vid behov och klicka på **Kör SQL**. Nya källvärden kan ersätta manuella korrigeringar.
4. Lägg till fler utsnitt eller välj **Klistra in tabell** för tabulatorseparerade rader med rubrik från t.ex. Excel. Välj vänster och höger tabell och vilken kolumn som ska hämtas från höger. **Koppla** och **Saknas i höger** använder första kolumnen i vardera tabellen.
5. Under **Visual SQL** kan du också skriva en läsande SQLite-fråga. **Live** uppdaterar resultatet när källdata förändras. Välj **Fäst resultat** för att få en kompakt widget över andra fönster. **Kopiera AI-underlag** ger dig tabell- och kolumnnamn i urklipp, utan datarader. Lägg till din fråga i en godkänd AI-klient och klistra in SQL för granskning. Kolla att namnen får delas. Applikationen skickar inga tabeller till en AI-tjänst.
6. Klicka på en rad och **Följ vald rad**. När samma ID flyttar sig följer statusfältet senast synliga värden. När det saknas eller är tvetydigt markeras värdet som inaktuellt. Klicka igen för att sluta följa. Första resultatkolumnen ska vara ID från vänster.
7. **Ghost Column** använder första resultatkolumnen som ID och andra som visningsvärde. Aktivera det ursprungliga källfönstret. Ett klickgenomsläppligt lager följer området och lägger värden vid OCR-raderna. Det fungerar med en levande vänstertabell, inte inklistrad data eller demon. Uppdateringen kan släpa vid snabb scrollning. Stäng med samma knapp.
8. **Export** sparar CSV, JSON, SQLite eller Excel XML. Stäng tabellfönstret för att kasta insamlade tabeller. Alla inlästa celler är TEXT så att inledande nollor bevaras. För beräkningar kan du använda CAST. Högst 50 000 rader per tabell eller sökresultat.

Exempel på en fråga i demon som också ger en kolumn för Ghost.

~~~sql
SELECT k.OrgNr, COALESCE(f.Kronor, 'Saknas') AS Belopp, k.Kund
FROM Kunder k LEFT JOIN Fakturor f ON k.OrgNr = f.OrgNr
ORDER BY k.OrgNr
~~~

### Freeze, Black Box och X-Ray Diff

- **Ctrl + Win + Skift + F** fryser bildskärmen vid muspekaren. Det finns också en meny i systemfältet. **Freeze** via en ruta tar bara en kopia av utsnittet. Dra för att mäta eller välja ett område, läs pixelns färg, sök i OCR-ord, kopiera text, rita ramar med Anteckna eller spara en PNG. **Nytt utsnitt** använder fönstret på motsvarande skärmposition när inspektören döljs. Kontrollera resultatet om du har flyttat fönster. Esc stänger.
- **Black Box** är avstängd från början. Slå på bildbufferten separat för varje ruta du vill kunna spela upp. REC visas vid inspelning. Nya bilder hämtas upp till ca 8 gånger per sekund, JPEG, högst 960 px på längsta sidan. Bufferten omfattar upp till 60 sekunder eller 32 MiB per ruta. Dessutom bevaras senaste larmklippet med upp till fem sekunder före och efter, högst 32 MiB. Inga garantier för mycket korta händelser. **Spela upp** öppnar en ögonblicksbild av bufferten. Välj en annan aktiv inspelning för närmaste bild inom en halv sekund. Sök i den senast uppmätta OCR-texten, bläddra med pilarna, visa ändringar och exportera OCR-logg eller högst 80 bildrutor fram till markören som GIF. Avmarkera för att släppa bufferten. Stäng även öppna uppspelningar.
- **X-Ray Diff** jämför två aktiva rutor. Dra delningsreglaget, välj pixelmarkering, text, tal, OCR-layout, mittfärg eller olika textrader. Justera positions- och färgtolerans. Bilderna normaliseras till samma storlek för jämförelsen. Regexfältet ignorerar mönster i texten, inte i bildpixlarna.

### Reflex

Öppna Reflex från en ruta med en stabil textkälla. Fyll manuellt i ett vanligt sökfält med exempelvärdet i ett annat program. Klicka på **Lär från fält** och markera en liten yta inuti fältet. Exempelvis kan ABC-120 bli order/120. När källan ändras föreslår Reflex det nya värdet. **Granska och fyll** kräver bekräftelse inför varje skrivning. Reflex använder Windows UI Automation för ett entydigt, synligt, redigerbart textfält. Lösenordsfält är spärrade. Fält kan starta sökningar direkt. Använd bara avsedda sökfält. Inget Enter skickas. Markera eventuellt resultatet som ett andra utsnitt. Stäng Reflex för att glömma kopplingen.

Den här versionen kan härleda prefix, suffix, skiftläge eller enbart siffror från ett exempel. Den spelar inte in tangenttryckningar eller allmänna arbetsflöden.

### Precognition och Causality

**Precognition** räknar medelvärde, standardavvikelse och linjär trend för högst 180 föregående numeriska avläsningar. Efter minst 13 mätningar kan du se avvikelser och få en linjär prognos för ett målvärde inom ett dygn. Kryssa i avisering för avvikelser på minst tre standardavvikelser. **Causality** jämför par av öppna rutor med Pearson-korrelation vid olika tidsförskjutningar (±30 sekunder). Minst 20 överlappande sekunder behövs. Positiv tid betyder att B följer A. Gemensamma trender och härledda rutor kan ge höga korrelationer utan orsakssamband.

### Lab

Öppna ett utsnitt från en synlig mätare eller kameraförhandsvisning. För analog visare väljer du riktning och klickar på centrum, skalans minpunkt, maxpunkt och en pixel på själva visaren. För staplar väljer du **Stapelmätare** och klickar på början, slutet och en pixel med fyllnadsfärgen. Ange min,max med punkt som decimaltecken. Granska värdet och bekräfta. Avläsningarna kan kopplas, exporteras, visas i graf eller användas i larm. Kalibreringen bygger på färgkontrast och en linjär skala. Använd inte som säkerhetsinstrument.

### Distill

Kör den publicerade exe-filen. Välj **Distill** från systemfältet eller en ruta, markera rutor och välj ett nytt namn, exempelvis Byggstatus.exe. I mappen Byggstatus skapas en fristående kopia av programmet och Byggstatus.exe.symbiote.json med valda rutor och deras beräkningskällor. Behåll filerna tillsammans. Starten kräver godkännande första gången och använder sedan en egen lokal arbetsyta per sökväg.

Sparade regler, kalibreringar och fönsteridentifierare följer med. Automatisk kopiering, MCP-delning, bildbuffertar, tabeller, SQL-vyer, Reflex-kopplingar och historik följer inte med. Det krävs fortfarande källprogram och behörigheter på den andra datorn. Kontrollera konfigurationen innan den delas. Kopian är lika stor som den ursprungliga appen.

### Snip

Windows Graphics Capture hämtar bild från ett namngivet fönster. Andra fönster kan ligga ovanpå. Markeringen sparas relativt fönstret. Efter omstart söker Symbiote efter exakt ett synligt fönster med samma processnamn och titel. Markera om området om titeln ändrats. En minimerad eller stängd källa pausar värden. Skyddade ytor, fjärrskrivbord och vissa grafiklägen kan visa svart eller fryst bild. En Windows-indikator för skärmfångst kan synas.

### Watch

Windows OCR läser första talet ungefär en gång per sekund. Installera språkets OCR-stöd i Windows om det saknas. Välj ett litet område med god kontrast. En ensam punkt eller ett kommatecken tolkas som decimaltecken. Mellanslag fungerar som tusentalsavgränsare. Granska OCR-värden innan du använder dem.

Regler använder ett begränsat lokalt språk. Kontrollera alltid den tolkade regeln före godkännande. En aktiv regel per ruta, minst tio sekunder mellan larm. Nivåregler larmar när villkoret blir sant, även vid första avläsningen.

| Skriv till exempel | Effekt |
| --- | --- |
| Säg till när den här blir grön | Grönt dominerar i mittpixeln. Rött och blått stöds också. |
| Bilden ändras | Jämför nedskalade bildsignaturer mellan mätningar |
| Texten ändras | Jämför OCR-text |
| Texten innehåller klar | Sök oberoende av versaler |
| Värdet går över 80 | Strikt större än 80. Även "under 5,5" fungerar. |
| Ökar 15 % inom 5 minuter | Mer än 15 % upp från någon tidigare mätning inom tidsfönstret. Även "minskar" och 1–60 minuter stöds. |
| Visa graf | Ändra vy. Även "visa mätare" eller "visa värde". |

Larm använder Windows-aviseringar med valfritt ljud och valfri kopiering till urklipp. Windows fokusläge kan dölja aviseringar. Upp till en timmes avläsningar i RAM, max 4 000 per ruta. Grafen visar upp till 180 numeriska mätningar med deras faktiska tidsavstånd. Vid mer än fyra sekunder mellan mätningarna lämnas en lucka. CSV innehåller tidsstämpel, tal och mittfärg. Historik kan stängas av, vilket rensar avläsningar och tar bort tidsregler.

### Connect

Dra en kabel eller välj **Koppla till**. Bygg kedjor med summa, differens, produkt, kvot, procentandel eller jämförelse (1 eller 0). Division med noll och saknade värden stoppar beräkningen. Kabeln syns medan du drar. Kopplingen sparas i arbetsytan. Mätaren visar 0–100.

### Intelligence

Välj **Nytt utsnitt som följer en kontroll** i systemfältet. Markera inuti ett element med unikt AutomationId eller namn och kontrolltyp. Windows UI Automation söker efter det i samma fönster vid varje mätning. Om målet saknas eller är tvetydigt pausar avläsningen. Funktionen beror på programmets tillgänglighetsstöd. Undvik konfidentiellt innehåll vid automatisk återanslutning.

Agentläge är frivilligt. Starta skrivbordsappen och välj **Dela med MCP** för en specifik ruta. Registrera samma exe med argumentet --mcp i en klient som stöder MCP över stdio, exempelvis i klientens mcpServers-konfiguration:

~~~json
{
  "mcpServers": {
    "symbiote": {
      "command": "C:\\Tools\\Symbiote\\Symbiote.exe",
      "args": ["--mcp"]
    }
  }
}
~~~

För Codex CLI kan du använda följande i PowerShell med din sökväg.

~~~powershell
codex mcp add symbiote -- 'C:\Tools\Symbiote\Symbiote.exe' --mcp
~~~

Be agenten att lista delade utsnitt, läsa historik och föreslå en graf eller ett larm. Verktygen är list_snips, read_snip, get_history, propose_widget och propose_monitor. Förslag granskas i systemfältet. Agenten kan skapa en ny namngiven ruta från ett värde eller föreslå en beräkning på två delade källor (title, otherId och operation). Den väljer bland graf, mätare och tal samt samma villkor som den lokala tolken. Ingen godtycklig kod, inga automatiska klick. Klienten sköter modellen, inloggningen och eventuella kostnader.

### Integritet

Arbetsytan sparas i %LOCALAPPDATA%\Symbiote\workspace.json i klartext, inklusive fönstertitlar, geometri, regler och eventuella UIA-namn. Bildrutor, tabeller och historik ligger normalt i RAM. Export och bildlagring sker på ditt initiativ. Export, Windows urklippshistorik och aviseringar kan behålla data. Dela bara godkända utsnitt. Alla processer under samma Windows-konto kan anropa den lokala pipen för delade rutor och läsa aktuell OCR-text, värde, färg och de senaste 120 numeriska mätningarna. Din AI-klient kan skicka dessa vidare. Delning återställs vid omstart. Behandla OCR-text som opålitlig indata.

## Bygga

.NET 10 SDK och Windows x64 för hela körningen. Kör ./build.ps1 i PowerShell 7. Skriptet bygger, kör kontroller, publicerar en fristående exe, testar ett Windows-fönster och kontrollerar MCP över stdio. Windows-testet följer en flyttad kontroll, läser ett tal via OCR, skapar en graf med en MCP-klient och återställer en temporär arbetsyta. Bildtestet hoppas över om Windows rapporterar att fångst saknas och OCR-testet hoppas över om inget språk finns. Läs smoke.log i byggloggen. På Linux kan du korskompilera med dotnet build -c Release och köra kärntesterna med dotnet run --project tests.

Kärnan i src/Core är plattformsoberoende. Gränssnittet är WinForms med egen rendering. Bildmotorn använder Direct3D 11 och Windows Graphics Capture. Den kopierar hela källfönstret före beskärning, så stora eller många rutor kan bli resurskrävande. Prova med demodata innan du använder system med känslig information.
