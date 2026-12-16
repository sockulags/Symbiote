using System.Drawing.Drawing2D;
using static Symbiote.Design;
using static Symbiote.Canvas;

namespace Symbiote;

internal sealed partial class Workbench
{
    internal sealed record Feature(string Name, string Icon, int Group, Color Color, string Detail, Action Run, bool NeedsSource = false);
    static readonly string[] groups = ["Alla", "Arbetsyta", "Analys", "Anslutningar"];
    Feature[] Catalog() => [
        new("Ghost Windows","window",1,Sky,"Samla utsnitt från flera program i ett eget fönster.",()=>host.Ghosts(Current)),
        new("Evolution Engine","trend",2,Lilac,"Hitta mönster i historiken och testa nya larmregler.",()=>new EvolutionWindow(host, Current).Show()),
        new("The Council","users",2,Peach,"Låt tre AI-klienter granska samma händelse.",()=>new CouncilWindow(host,Current).Show()),
        new("Portals","stack",1,Mint,"Spegla ett utsnitt i ett annat fönster.",()=>host.Paint(PaintMode.Portal, Required,"",""),true),
        new("What If","sliders",2,Sky,"Simulera ett värde eller räkna baklänges från ett mål.",()=>new Simulator(host.All,Required).Show(),true),
        new("Forensics","clock",2,Peach,"Följ ett larm bakåt och spara en incidentrapport.",()=>new CaseFile(host.All,Required).Show(),true),
        new("Muscle Memory","capture",1,Lilac,"Växla arbetsyta med ett ärende-ID.",()=>host.SwitchDesk(Required),true),
        new("Invisible API","code",3,Mint,"Anslut lokala klienter via REST och WebSocket.",()=>new Sharing(host,Current,false).Show()),
        new("Bläck","pet",2,Mint,"Följ avvikelser och fråga Bläck vad han sett.",()=>host.Pet(Required),true),
        new("Reality Brushes","brush",1,Peach,"Markera ord, räkna om belopp eller skriv en anteckning.",()=>host.BrushesWindow(Current)),
        new("DNA","dna",3,Lilac,"Dela recept och byt källor med en QR-kod.",()=>new Dna(host,Current).Show()),
        new("Hive Mind","network",3,Sky,"Dela ett mätvärde mellan datorer via TLS.",()=>new Sharing(host,Current,true).Show()),
        new("Visual SQL","database",2,Gold,"Koppla tabeller, kör frågor och följ en rad.",()=>host.Tables())
    ];
    void Launch(Feature feature)
    {
        if (feature.NeedsSource && Current is not { IsDisposed: false })
        {
            using var d = new Studio(feature.Name);
            d.Caption("Välj vad du vill följa. Skapa ett utsnitt från ett öppet program eller prova med simulerade värden.", 64);
            d.Button("Nytt utsnitt", host.CaptureFromStudio, true);
            d.Button("Prova med demodata", Demo);
            d.ShowDialog(this);
            return;
        }
        Guard(feature.Run);
    }
    IEnumerable<Feature> Results() => catalog.Where(f =>
        (section != 2 || Query != "" || favorites.Contains(f.Name)) && (group == 0 || group == f.Group) &&
        (f.Name + " " + f.Detail + " " + groups[f.Group]).Contains(Query, StringComparison.CurrentCultureIgnoreCase))
        .OrderByDescending(f => f.Name.StartsWith(Query, StringComparison.CurrentCultureIgnoreCase));
    internal void Favorite(string name)
    {
        if (!catalog.Any(f => f.Name == name)) return;
        Guard(() =>
        {
            var next = new HashSet<string>(favorites);
            if (!next.Remove(name)) next.Add(name);
            Directory.CreateDirectory(Path.GetDirectoryName(host.FavoritesFile)!);
            File.WriteAllLines(host.FavoritesFile + ".tmp", next);
            File.Move(host.FavoritesFile + ".tmp", host.FavoritesFile, true);
            favorites.Clear(); favorites.UnionWith(next);
            if (section == 2 && Query == "") Compose();
            else { page.Invalidate(true); navigation[2].Invalidate(); }
        });
    }
    sealed class Paper(Action<Graphics, int, int> paint) : Control
    {
        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; float s = DeviceDpi / 96f;
            g.Clear(Ink); Prepare(g, s); paint(g, (int)Math.Round(Width / s), (int)Math.Round(Height / s));
        }
        protected override void OnCreateControl() { DoubleBuffered = ResizeRedraw = true; base.OnCreateControl(); }
    }
    void Overview()
    {
        int Hero(int h) => Math.Clamp(h - 382, 288, 400);
        int Monitor(int w) => w - Math.Clamp((int)(w * .31), 208, 324) - 16;
        var heading = new Paper((g, w, h) =>
        {
            Write(g, "Översikt", new(0, 0, w - 178, h), White, 27, true);
            string count = available.Length == 1 ? "1 utsnitt" : $"{available.Length} utsnitt";
            if (available.Length > 0) Write(g, count, new(w - 154, 0, 154, h), Muted, 14, false, StringAlignment.Far);
        })
        { AccessibleName = "Översikt" };
        Place(heading, (w, h) => new(0, 14, w, 52));
        if (Current is Tile selected)
        {
            var monitor = new MonitorPanel(host) { Source = selected, AccessibleName = selected.Node.Name };
            Place(monitor, (w, h) => new(0, 76, Monitor(w), Hero(h)));
            void Action(string text, string icon, Action click, int x, int width, bool top = false)
            {
                var b = new PaintedButton(text, () => Guard(click), (g, w, h, hot) =>
                {
                    if (hot) Plate(g, new(0, 0, w, h), Soft, 7);
                    Glyph(g, icon, icon == "more" ? 7 : 8, (h - 18) / 2, 18, hot ? Mint : Muted);
                    if (!top) Write(g, text, new(32, 0, w - 33, h), hot ? Mint : White, 13.2f, true);
                })
                { BackColor = Design.Panel };
                hints.SetToolTip(b, text);
                Place(b, (w, h) => new(x < 0 ? Monitor(w) + x : x, top ? 91 : 76 + Hero(h) - 44, width, 34));
                b.BringToFront();
            }
            Action(selected.Node.Rule == null ? "Regel" : "Larm", "rule", () => host.Instruct(Required), 12, 86);
            Action("Koppla", "link", () => host.Link(Required, Cursor.Position), 103, 92);
            Action("Visa ruta", "open", () => host.Reveal(Required), -116, 105);
            Action("Fler alternativ", "more", () => host.MenuFor(Required), -48, 32, true);
            var pet = new PaintedButton("Öppna Bläck", () => Guard(() => host.Pet(Required)), (g, w, h, hot) =>
            {
                var r = new RectangleF(.5f, .5f, w - 1, h - 1);
                Plate(g, r, Color.FromArgb(17, 34, 44), 16, hot ? Mint : Color.FromArgb(39, 70, 80));
                var state = g.Save();
                using var crop = Round(r, 16);
                g.SetClip(crop);
                Artwork.SkyField(g, w, h, Mint);
                Glow(g, w * .5f, h * .43f, w * .62f, h * .58f, Fade(Mint, 32));
                var mood = Creature.React(selected.State.Current, false, false, selected.Anomaly || selected.Flash > DateTimeOffset.Now);
                Artwork.Jelly(g, w * .5f, (h - 13) * .46f, Math.Min(w / 210f, (h - 111) / 167f), Environment.TickCount64 % 600000 / 1000f, mood);
                g.Restore(state);
                Write(g, "Bläck", new(20, 12, w - 41, 33), White, 17, true);
                Glyph(g, "open", w - 38, 19, 17, hot ? Mint : Muted);
                string message = mood switch { Mood.Panic => "Kolla larmet", Mood.Faint => "Väntar på data", Mood.Busy => "Jobbar", _ => "Allt ser lugnt ut" };
                Write(g, message, new(8, h - 94, w - 16, 28), White, 15, true, StringAlignment.Center);
                Plate(g, new(19, h - 55, w - 38, 36), hot ? Fade(Mint, 49) : Fade(Mint, 24), 8, Fade(Mint, 80));
                Write(g, "Öppna Bläck", new(19, h - 55, w - 38, 36), Mint, 14, true, StringAlignment.Center);
            })
            { Tag = "pulse" };
            Place(pet, (w, h) => new(Monitor(w) + 16, 76, w - Monitor(w) - 16, Hero(h)));
        }
        else
        {
            var hero = new Paper((g, w, h) =>
            {
                var rect = new RectangleF(.5f, .5f, w - 1, h - 1);
                Plate(g, rect, Design.Panel, 16, Color.FromArgb(38, 70, 81));
                var state = g.Save();
                using var crop = Round(rect, 16);
                g.SetClip(crop);
                Glow(g, w * .81f, h * .5f, w * .56f, h, Color.FromArgb(22, 76, 82));
                Artwork.SkyField(g, w, h, Mint);
                Artwork.Jelly(g, w * .78f, h * .49f, Math.Min(w / 510f, h / 188f), Environment.TickCount64 % 600000 / 1000f);
                using var fade = new LinearGradientBrush(new Point(0, 0), new Point(w * 2 / 3, 0), Design.Panel, Fade(Design.Panel, 0));
                fade.Blend = new Blend { Factors = [0, 0, 1], Positions = [0, .55f, 1] };
                g.FillRectangle(fade, 0, 0, w * 2 / 3, h);
                g.Restore(state);
                Write(g, "KOM IGÅNG", new(32, h / 2 - 106, w - 40, 25), Mint, 12, true);
                Write(g, "Vad vill du följa?", new(30, h / 2 - 73, w * .6f, 45), White, w > 690 ? 32 : 25, true);
                Write(g, "Markera en siffra, en graf eller en del av ett fönster. Symbiote håller koll medan du jobbar.",
                    new(32, h / 2 - 17, Math.Min(385, w * .54f), 82), Muted, 15, false, StringAlignment.Near, true);
            })
            { Tag = "pulse", AccessibleName = "Markera en del av ett öppet fönster eller prova demon." };
            Place(hero, (w, h) => new(0, 76, w, Hero(h)));
            var first = PaintedButton.ActionKey("Välj område", host.CaptureFromStudio, true, "capture");
            var second = PaintedButton.ActionKey("Prova demo", Demo, false, "play");
            foreach (var button in new[] { first, second })
            {
                button.BackColor = Design.Panel;
                Place(button, (w, h) => new(button == first ? 32 : 189, 76 + Hero(h) / 2 + 69, 145, 39));
                button.BringToFront();
            }
        }
        Place(new Paper((g, w, h) => Write(g, "Utvalda verktyg", new(0, 0, w, h), White, 20, true)), (w, h) => new(0, Hero(h) + 96, w - 175, 45));
        Place(new PaintedButton("Visa alla verktyg", () => Navigate(1), (g, w, h, hot) =>
        {
            Write(g, "Visa alla verktyg", new(0, 0, w - 26, h), hot ? White : Mint, 14, true, StringAlignment.Far);
            Glyph(g, "right", w - 19, h / 2 - 9, 18, hot ? White : Mint);
        }), (w, h) => new(w - 164, Hero(h) + 96, 164, 45));
        for (int i = 0; i < 3; i++)
        {
            int k = i;
            TileButton(catalog[k], true, (w, h) =>
            {
                int cols = w < 680 ? 2 : 3, width = (w - 16 * (cols - 1)) / cols;
                return new(k % cols * (width + 16), Hero(h) + 153 + k / cols * 222, width, 207);
            });
        }
    }

    void Library()
    {
        var tools = Results().ToArray();
        string title = Query != "" ? "Sökresultat" : section == 2 ? "Favoriter" : "Alla verktyg";
        var header = new Paper((g, w, h) =>
        {
            Write(g, title, new(0, 0, w / 2, h), White, 26, true);
            Write(g, Current == null ? "Inget utsnitt valt" : "Valt utsnitt   ·   " + Current.Node.Name, new(w * .45f, 0, w * .55f, h), Muted, 14, true, StringAlignment.Far);
        });
        Place(header, (w, h) => new(0, 14, w, 52));
        int left = 0;
        for (int i = 0; i < groups.Length; i++)
        {
            int k = i, x = left, width = new[] { 62, 106, 82, 124 }[i];
            var tab = new PaintedButton(groups[i], () => { group = k; Compose(); }, (g, w, h, hot) =>
            {
                Plate(g, new(.5f, .5f, w - 1, h - 1), group == k ? Fade(Mint, 27) : hot ? Soft : Design.Panel, 8, group == k ? Fade(Mint, 100) : Line);
                Write(g, groups[k], new(0, 0, w, h), group == k ? Mint : Muted, 13.5f, true, StringAlignment.Center);
            });
            Place(tab, (w, h) => new(x, 77, width, 34));
            left += width + 9;
        }
        if (tools.Length == 0)
        {
            string hint = section == 2 && Query == "" && group == 0 ? "Stjärnmarkera ett verktyg i Alla verktyg för att spara det här." : "Prova en annan sökning eller kategori.";
            Place(new PaintedButton("Visa alla verktyg", () => Navigate(1), (g, w, h, hot) =>
            {
                Glyph(g, section == 2 ? "star" : "search", w / 2 - 20, 16, 40, Lilac);
                Write(g, hint, new(0, 72, w, 46), Muted, 15, false, StringAlignment.Center);
                Write(g, "Visa alla verktyg", new(0, 130, w, 34), hot ? White : Mint, 15, true, StringAlignment.Center);
            }), (w, h) => new(0, 162, w, 184));
        }
        for (int i = 0; i < tools.Length; i++)
        {
            int k = i;
            TileButton(tools[k], false, (w, h) =>
            {
                int cols = Math.Clamp(w / 270, 2, 4), width = (w - 14 * (cols - 1)) / cols;
                return new(k % cols * (width + 14), 136 + k / cols * 160, width, 146);
            });
        }
    }
    void TileButton(Feature feature, bool art, Func<int, int, Rectangle> bounds)
    {
        var cell = new PaintedButton(feature.Name, () => Launch(feature), (g, w, h, hot) =>
        {
            Plate(g, new(.5f, .5f, w - 1, h - 1), Design.Panel, 14, hot ? feature.Color : Line);
            if (art)
            {
                var save = g.Save();
                g.TranslateTransform(1, 1);
                Artwork.Cover(g, w - 2, 99, feature.Icon, feature.Color);
                g.Restore(save);
                LineAt(g, Line, 1, 100, w - 1, 100);
            }
            else
            {
                Plate(g, new(17, 15, 37, 37), Fade(feature.Color, 29), 10);
                Glyph(g, feature.Icon, 24, 22, 23, feature.Color);
            }
            int top = art ? 111 : 59;
            Write(g, feature.Name, new(18, top, w - 57, 31), White, 17, true);
            if (art) Glyph(g, "open", w - 36, top + 7, 17, hot ? feature.Color : Quiet);
            Write(g, feature.Detail, new(18, top + 36, w - 32, h - top - 39), Muted, 13.7f, false, StringAlignment.Near, true);
        })
        { AccessibleDescription = feature.Detail };
        cell.MouseDown += (_, e) => { if (e.Button == MouseButtons.Right) Favorite(feature.Name); };
        cell.KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.D) { e.SuppressKeyPress = true; Favorite(feature.Name); } };
        library.Add(cell);
        Place(cell, bounds);
        if (art) return;
        var star = new PaintedButton("Växla favorit för " + feature.Name, () => Favorite(feature.Name), (g, w, h, hot) =>
        {
            bool yes = favorites.Contains(feature.Name);
            Glyph(g, yes ? "heart" : "star", 7, 7, 18, yes ? Gold : hot ? White : Quiet);
        })
        { BackColor = Design.Panel };
        hints.SetToolTip(star, "Växla favorit   ·   Ctrl + D");
        Place(star, (w, h) => { var r = bounds(w, h); return new(r.Right - 44, r.Top + 12, 32, 32); });
        star.BringToFront();
    }
}
