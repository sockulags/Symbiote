# Symbiote · Windows x64

[![Windows](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml/badge.svg)](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml)

Klipp ut en levande del av ett programfönster. Läs av text eller färg, dra en kabel till en annan ruta och visa resultatet som en graf. Svenskt gränssnitt, lokala regler och valfri MCP-koppling. Förhandsversion 0.5.

![Windows-demon med simulerade värden, mätare och en beräknad differens](docs/preview.png)

## Kom igång

1. Hämta **Symbiote-win-x64** från en godkänd [Windows-körning](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml). Packa upp och starta Symbiote.exe på Windows 10 version 2004 eller senare, helst Windows 11. .NET följer med. Bygget är osignerat.
2. Välj **Prova med två simulerade mätvärden**. Dra från **Koppla** på A till B och välj differens. Den nya grafen visar A − B. Klicka på **Regel**, skriv "över 35" och bekräfta. Håll musen över grafen för att läsa av historiken.
3. Tryck **Win + Skift + X** eller dubbelklicka på ögat i systemfältet. Dra över exempelvis siffrorna i Kalkylatorn. Esc avbryter. Markeringens mitt väljer ett fönster, kanterna klipps till fönstret.
4. Flytta med musen, skala med hjul eller nedre högra hörnet. Högerklicka för att välja vy, genomskinlighet, fästa överst, pausa, kopiera, byta källa, stänga av OCR eller exportera CSV. Ctrl+C kopierar avläst text eller bilden när text saknas.
5. Klickgenomsläpp återställs från systemfältet. Där kan du också starta demon igen, hitta försvunna rutor och avsluta. Ta bort beräknade rutor före deras källor.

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

Larm använder Windows-aviseringar med valfritt ljud och valfri kopiering till urklipp. Windows fokusläge kan dölja aviseringar. Upp till en timmes avläsningar i RAM, max 4 000 per ruta. Grafen visar de senaste 180 numeriska mätningarna med jämna avstånd. CSV innehåller tidsstämpel, tal och mittfärg. Historik kan stängas av, vilket rensar avläsningar och tar bort tidsregler.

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

Kärnan i src/Core är plattformsoberoende. Gränssnittet är WinForms med egen rendering. Bildmotorn använder Direct3D 11 och Windows Graphics Capture. Den kopierar hela källfönstret före beskärning, så stora eller många rutor kan bli resurskrävande. Detta är en tidig version för manuell utvärdering.
