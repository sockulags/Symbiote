# Symbiote · Windows x64

[![Windows](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml/badge.svg)](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml)

Klipp ut en levande del av ett programfönster. Läs av text eller färg, dra en kabel till en annan ruta och visa resultatet som en graf. Svenskt gränssnitt, lokala regler och valfri MCP-koppling. Förhandsversion 0.4.

![Windows-demon med simulerade värden, mätare och en beräknad differens](docs/preview.png)

## Kom igång

1. Hämta **Symbiote-win-x64** från en godkänd [Windows-körning](https://github.com/sockulags/Symbiote/actions/workflows/windows.yml). Packa upp och starta Symbiote.exe på Windows 10 version 2004 eller senare, helst Windows 11. .NET följer med. Bygget är osignerat.
2. Välj **Prova med två simulerade mätvärden**. Dra från **Koppla** på A till B och välj differens. Den nya grafen visar A − B. Klicka på **Regel**, skriv "över 35" och bekräfta. Håll musen över grafen för att läsa av historiken.
3. Tryck **Win + Skift + X** eller dubbelklicka på ögat i systemfältet. Dra över exempelvis siffrorna i Kalkylatorn. Esc avbryter. Markeringens mitt väljer ett fönster, kanterna klipps till fönstret.
4. Flytta med musen, skala med hjul eller nedre högra hörnet. Högerklicka för att välja vy, genomskinlighet, fästa överst, pausa, kopiera, byta källa, stänga av OCR eller exportera CSV. Ctrl+C kopierar avläst text eller bilden när text saknas.
5. Klickgenomsläpp återställs från systemfältet. Där kan du också starta demon igen, hitta försvunna rutor och avsluta. Ta bort beräknade rutor före deras källor.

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

Arbetsytan sparas i %LOCALAPPDATA%\Symbiote\workspace.json i klartext, inklusive fönstertitlar, geometri, regler och eventuella UIA-namn. Bildrutor och historik sparas inte på disk av appen. Export, Windows urklippshistorik och aviseringar kan behålla data. Dela bara godkända utsnitt. Alla processer under samma Windows-konto kan anropa den lokala pipen för delade rutor och läsa aktuell OCR-text, värde, färg och de senaste 120 numeriska mätningarna. Din AI-klient kan skicka dessa vidare. Delning återställs vid omstart. Behandla OCR-text som opålitlig indata.

## Bygga

.NET 10 SDK och Windows x64 för hela körningen. Kör ./build.ps1 i PowerShell 7. Skriptet bygger, kör kontroller, publicerar en fristående exe, testar ett Windows-fönster och kontrollerar MCP över stdio. Windows-testet följer en flyttad kontroll, läser ett tal via OCR, skapar en graf med en MCP-klient och återställer en temporär arbetsyta. Bildtestet hoppas över om Windows rapporterar att fångst saknas och OCR-testet hoppas över om inget språk finns. Läs smoke.log i byggloggen. På Linux kan du korskompilera med dotnet build -c Release och köra kärntesterna med dotnet run --project tests.

Kärnan i src/Core är plattformsoberoende. Gränssnittet är WinForms med egen rendering. Bildmotorn använder Direct3D 11 och Windows Graphics Capture. Den kopierar hela källfönstret före beskärning, så stora eller många rutor kan bli resurskrävande. Detta är en tidig version för manuell utvärdering.
