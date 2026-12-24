using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace Floofy;

// Floofy Together: paired interactions (game emotes + an optional /em line), placed with SimpleHeels' temp offset.
// Only an interaction's id crosses the network, never a command: each side runs what it has itself.
public sealed partial class Plugin {
    public sealed class TgItem {
        public string Id { get; set; } = "";
        public string Cat { get; set; } = "Eigen";
        public string Name { get; set; } = "";
        public string Mine { get; set; } = "";    // the inviter's command
        public string Theirs { get; set; } = "";  // the invited one's command
        public string Line { get; set; } = "";    // /em text, said by the inviter
        public float Side { get; set; }           // metres, + = the inviter's left
        public float Front { get; set; } = .6f;   // metres in front of the inviter
        public float Up { get; set; }
        public float Turn { get; set; } = 180;    // 180 = facing them, 0 = same way
        public bool Place { get; set; } = true;
    }
    private sealed class TgData {
        public List<TgItem> Custom { get; set; } = new();
        public Dictionary<string, TgItem> Tuned { get; set; } = new();
        public List<string> Favorites { get; set; } = new();
        public List<string> History { get; set; } = new();
        public bool Bar { get; set; }
    }
    private sealed record TgState(string Peer, int Token, string Id, int Stage, long At); // 1 invite, 2 yes, 3 no

    private static TgItem Entry(string cat, string name, string mine, string? theirs = null, float side = 0, float front = .6f,
                            float turn = 180, float up = 0, bool place = true, string line = "") =>
        new() { Id = name, Cat = cat, Name = name, Mine = mine, Theirs = theirs ?? mine, Side = side, Front = front, Turn = turn, Up = up, Place = place, Line = line };

    private static readonly TgItem[] TgBuiltIn = {
        Entry("Knuffel & lief", "Hug", "/hug", front: .45f), Entry("Knuffel & lief", "Tight Hug", "/embrace", front: .25f),
        Entry("Knuffel & lief", "Cuddle", "/embrace", "/soothe", .2f, .2f), Entry("Knuffel & lief", "Comfort", "/comfort", "/cry"),
        Entry("Knuffel & lief", "Head pats", "/pet", "/blush"), Entry("Knuffel & lief", "Blow kiss", "/blowkiss", "/blush", front: 1.5f),
        Entry("Knuffel & lief", "Dote", "/dote", front: 1.2f), Entry("Knuffel & lief", "Forehead kiss", "/dote", "/smile", front: .3f, line: "drukt een zacht kusje op het voorhoofd."),
        Entry("Knuffel & lief", "Hand holding", "/smile", side: .45f, front: 0, turn: 0, line: "pakt zachtjes een hand vast."),
        Entry("Sit Together", "Sit beside", "/sit", side: .65f, front: 0, turn: 0), Entry("Sit Together", "Sit on the ground", "/groundsit", side: .6f, front: 0, turn: 0),
        Entry("Sit Together", "Sit facing", "/groundsit", front: 1.1f), Entry("Sit Together", "Lap sitting", "/sit", "/sit", front: .18f, turn: 0, up: .18f),
        Entry("Sit Together", "Lean on shoulder", "/groundsit", side: .32f, front: 0, turn: 0, line: "biedt een schouder aan."),
        Entry("Sit Together", "Cuddle while sitting", "/groundsit", side: .25f, front: .1f, turn: 15),
        Entry("Sit Together", "Back to back", "/groundsit", front: -.45f, turn: 180),
        Entry("Liggen & slapen", "Lie together", "/playdead", side: .6f, front: 0, turn: 0), Entry("Liggen & slapen", "Sleep together", "/doze", side: .55f, front: 0, turn: 0),
        Entry("Liggen & slapen", "Nap on lap", "/groundsit", "/doze", .3f, .1f, 90),
        Entry("Samen dansen", "Dance", "/dance", front: 1f), Entry("Samen dansen", "Step dance", "/stepdance", front: 1.1f),
        Entry("Samen dansen", "Harvest dance", "/harvestdance", front: 1.1f), Entry("Samen dansen", "Ball dance", "/balldance", front: .8f),
        Entry("Samen dansen", "Manderville", "/mandervilledance", side: 1f, front: 0, turn: 0),
        Entry("Speels", "High Five", "/highfive", front: .8f), Entry("Speels", "Fist bump", "/fistbump", front: .75f),
        Entry("Speels", "Poke", "/poke", "/huh"), Entry("Speels", "Bow", "/bow", front: 1.3f), Entry("Speels", "Cheer together", "/cheer", side: .8f, front: 0, turn: 0),
        Entry("Speels", "Victory joy", "/joy", front: 1f), Entry("Speels", "Tell a joke", "/me", "/laugh", front: 1f),
        Entry("Delen & geven", "Give gift", "/bow", "/joy", front: .8f, line: "geeft een klein ingepakt cadeautje."),
        Entry("Delen & geven", "Share food", "/smile", front: .8f, line: "breekt iets lekkers in tweeën en deelt het."),
        Entry("Delen & geven", "Pour a drink", "/smile", "/clap", front: .8f, line: "schenkt een drankje voor je in."),
        Entry("Delen & geven", "Cheers", "/cheer", front: .8f, line: "heft het glas: proost!"),
    };
    private static readonly (string Name, string Command)[] TgSolo = {
        ("Zitten", "/sit"), ("Op de grond", "/groundsit"), ("Andere pose", "/cpose"), ("Slapen", "/doze"), ("Liggen", "/playdead"),
        ("Leunen", "/lean"), ("Knielen", "/kneel"), ("Bidden", "/pray"), ("Rekken", "/stretch"), ("Zwaaien", "/wave"),
        ("Glimlach", "/smile"), ("Grijns", "/grin"), ("Knipoog", "/wink"), ("Blozen", "/blush"), ("Blij", "/happy"), ("Huilen", "/cry"),
        ("Lachen", "/laugh"), ("Rillen", "/shiver"), ("Peinzen", "/psych"),
    };

    private TgData tg = new();
    private TogetherWindow? tgWindow;
    private TogetherBar? tgBar;
    private readonly Dictionary<string, TgState> tgHeard = new();
    private readonly HashSet<(string, int)> tgDone = new();
    private TgState? tgOut;
    private string tgNote = "", tgSearch = "", tgEdit = "";
    private (double At, TgItem Item)? tgPlace;
    private string tgPlaceOn = "";
    private Vector3? tgPosedAt;
    private TgItem tgNew = new();

    private string TgFile => Path.Combine(Interface.ConfigDirectory.FullName, "together.json");
    private void TgSave() {
        try { Directory.CreateDirectory(Interface.ConfigDirectory.FullName); File.WriteAllText(TgFile, JsonSerializer.Serialize(tg)); }
        catch(Exception e) { Log.Warning(e, "[together] couldn't save"); }
    }
    private void InitTogether() {
        try { if(File.Exists(TgFile)) tg = JsonSerializer.Deserialize<TgData>(File.ReadAllText(TgFile)) ?? new(); }
        catch(Exception e) { Log.Warning(e, "[together] couldn't load"); }
        windows.AddWindow(tgWindow = new TogetherWindow(this));
        windows.AddWindow(tgBar = new TogetherBar(this) { IsOpen = tg.Bar });
        Commands.AddHandler("/together", new Dalamud.Game.Command.CommandInfo((_, _) => tgWindow.Toggle()) { HelpMessage = "Floofy Together: samen zitten, knuffelen, dansen en meer" });
    }
    private void DisposeTogether() { Commands.RemoveHandler("/together"); if(tgPosedAt != null) HeelsOff(); }

    private IEnumerable<TgItem> TgAll() => TgBuiltIn.Concat(tg.Custom);
    private TgItem? TgFind(string id) => tg.Tuned.GetValueOrDefault(id) ?? TgAll().FirstOrDefault(i => i.Id == id);

    private static void TgRun(string command) { if(command.StartsWith('/')) GameCommand(command); }

    private string TgPacket() => tgOut is not { } s ? "" :
        $",\"tg\":[{JsonSerializer.Serialize(s.Peer)},{s.Token},{JsonSerializer.Serialize(s.Id)},{s.Stage}]";

    private void TgReceive(string uid, JsonElement d) {
        if(!d.TryGetProperty("tg", out var a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() != 4 ||
           a[0].ValueKind != JsonValueKind.String || a[0].GetString() != syncUid || !a[1].NumInt32(out var token) ||
           a[2].ValueKind != JsonValueKind.String || a[2].GetString() is not { Length: > 0 and <= 64 } id || !a[3].NumInt32(out var stage)) {
            tgHeard.Remove(uid);
            return;
        }
        tgHeard[uid] = new TgState(uid, token, id, stage, Environment.TickCount64);
    }

    private void TgInvite(RemotePlayer r, TgItem item) {
        tgOut = new TgState(r.Uid, Random.Shared.Next(1, int.MaxValue), item.Id, 1, Environment.TickCount64);
        tgNote = $"Uitnodiging voor {item.Name} verstuurd...";
    }

    private void UpdateTogether() {
        var now = Environment.TickCount64;
        if(tgOut is { } mine && now - mine.At > (mine.Stage == 1 ? 30000 : 5000)) { if(mine.Stage == 1) tgNote = "Geen antwoord."; tgOut = null; }
        foreach(var (uid, s) in tgHeard.ToArray()) {
            if(!remotes.TryGetValue(uid, out var r) || r.Owner == 0 || !ObjectAlive(r.Owner)) continue;
            if(tgOut is { Stage: 1 } o && o.Peer == uid && o.Token == s.Token && s.Stage >= 2) {
                tgOut = null;
                if(s.Stage == 3 || TgFind(o.Id) is not { } item) { tgNote = "Niet geaccepteerd."; continue; }
                TgRun(item.Mine);
                if(item.Line.Length > 0) TgRun("/em " + item.Line);
                TgRemember(item, NameOf(r.Owner));
                continue;
            }
            if(s.Stage != 1 || tgDone.Contains((uid, s.Token))) continue;
            var ask = TgFind(s.Id);
            ConsentChoice answer;
            if(ask == null || config.PairEmotes == Settings.EmotePolicy.Deny) answer = ConsentChoice.Deny;
            else answer = ConsentPrompt("together", r, NameOf(r.Owner), $"nodigt je uit: {ask.Name}.", s.Token);
            if(answer == ConsentChoice.Pending) return;
            tgDone.Add((uid, s.Token));
            var yes = answer != ConsentChoice.Deny && ask != null;
            tgOut = new TgState(uid, s.Token, s.Id, yes ? 2 : 3, now);
            if(!yes) continue;
            TgRun(ask!.Theirs);
            TgRemember(ask, NameOf(r.Owner));
            // (after the emote: it may turn you first)
            if(ask.Place) { tgPlace = (clock.Elapsed.TotalSeconds + .7, ask); tgPlaceOn = uid; }
        }
        if(tgPlace is { } p && clock.Elapsed.TotalSeconds >= p.At) { tgPlace = null; TgMove(p.Item); }
        if(tgPosedAt is { } at && Objects.LocalPlayer is { } me && Vector3.Distance(me.Position, at) > .15f) TgStop();
    }

    // You're drawn beside them (SimpleHeels): your real position doesn't change.
    private void TgMove(TgItem item) {
        if(Objects.LocalPlayer is not { } me || !remotes.TryGetValue(tgPlaceOn, out var r)) return;
        var them = Objects.FirstOrDefault(o => o.Address == r.Owner);
        if(them == null) return;
        var target = them.Position + Vector3.Transform(new Vector3(item.Side, item.Up, item.Front), Quaternion.CreateFromAxisAngle(Vector3.UnitY, them.Rotation));
        var delta = Vector3.Transform(target - me.Position, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -me.Rotation));
        if(delta.Length() > 4f) { tgNote = "Kom eerst dichterbij (binnen 4 meter)."; return; }
        var turn = WrapDegrees((them.Rotation + item.Turn * MathF.PI / 180f - me.Rotation) * 180f / MathF.PI);
        if(HeelsPut(delta, turn)) tgPosedAt = me.Position;
        else tgNote = "Installeer SimpleHeels voor het uitlijnen.";
    }
    private void TgStop() { tgPosedAt = null; tgPlace = null; HeelsOff(); }

    private void TgRemember(TgItem item, string who) {
        tgNote = $"{item.Name} met {who}";
        tg.History.Insert(0, $"{DateTime.Now.ToString("dd-MM HH:mm", CultureInfo.InvariantCulture)}  {item.Name} - {who}");
        if(tg.History.Count > 30) tg.History.RemoveRange(30, tg.History.Count - 30);
        TgSave();
    }

    private RemotePlayer? TgTarget() => remotes.Values.FirstOrDefault(r => r.Owner != 0 && r.Owner == Targets.Target?.Address);

    private void TgButton(TgItem item, RemotePlayer? partner) {
        if(ImGui.Button(item.Name + "##tg" + item.Id, new Vector2(190, 0)) && partner != null) TgInvite(partner, TgFind(item.Id) ?? item);
        ImGui.SameLine();
        var fav = tg.Favorites.Contains(item.Id);
        if(ImGui.SmallButton((fav ? "[*]" : "[ ]") + "##f" + item.Id)) {
            if(fav) tg.Favorites.Remove(item.Id); else tg.Favorites.Add(item.Id);
            TgSave();
        }
        ImGui.SameLine();
        if(ImGui.SmallButton("pas aan##e" + item.Id)) tgEdit = tgEdit == item.Id ? "" : item.Id;
        if(tgEdit != item.Id) return;
        var t = TgFind(item.Id) ?? item;
        var c = JsonSerializer.Deserialize<TgItem>(JsonSerializer.Serialize(t))!;
        float side = c.Side, front = c.Front, up = c.Up, turn = c.Turn;
        var changed = ImGui.SliderFloat("opzij##" + c.Id, ref side, -2, 2);
        changed |= ImGui.SliderFloat("voor/achter##" + c.Id, ref front, -2, 2);
        changed |= ImGui.SliderFloat("hoogte##" + c.Id, ref up, -1, 1);
        changed |= ImGui.SliderFloat("draai##" + c.Id, ref turn, -180, 180);
        if(changed) { c.Side = side; c.Front = front; c.Up = up; c.Turn = turn; tg.Tuned[c.Id] = c; TgSave(); }
        ImGui.TextDisabled("Geldt voor wat JIJ doet als je wordt uitgenodigd.");
    }

    private void DrawTogether() {
        var partner = TgTarget();
        ImGui.TextColored(new Vector4(1f, .7f, .85f, 1f), partner == null ? "Target eerst een pair die online is." : "Samen met " + NameOf(partner.Owner));
        if(tgNote.Length > 0) ImGui.TextDisabled(tgNote);
        if(ImGui.Button("Stop / opstaan")) TgStop();
        ImGui.SameLine();
        if(ImGui.Checkbox("Snelbalk", ref tgBarShown)) { tg.Bar = tgBarShown; tgBar!.IsOpen = tgBarShown; TgSave(); }
        ImGui.InputText("Zoeken", ref tgSearch, 40);
        if(!ImGui.BeginTabBar("##tgtabs")) return;
        foreach(var cat in TgAll().Select(i => i.Cat).Distinct().ToArray()) {
            if(!ImGui.BeginTabItem(cat)) continue;
            foreach(var item in TgAll().Where(i => i.Cat == cat && i.Name.Contains(tgSearch, StringComparison.OrdinalIgnoreCase)).ToArray()) TgButton(item, partner);
            ImGui.EndTabItem();
        }
        if(ImGui.BeginTabItem("Solo")) {
            var n = 0;
            foreach(var (name, command) in TgSolo) {
                if(n++ % 3 != 0) ImGui.SameLine();
                if(ImGui.Button(name + "##solo", new Vector2(130, 0))) TgRun(command);
            }
            ImGui.EndTabItem();
        }
        if(ImGui.BeginTabItem("Custom")) {
            ImGui.TextWrapped("Eigen interactie (ook voor emotes die je met een animatiemod vervangt). Je partner heeft dezelfde naam nodig.");
            string name = tgNew.Name, mine = tgNew.Mine, theirs = tgNew.Theirs, line = tgNew.Line;
            if(ImGui.InputText("Naam", ref name, 40)) tgNew.Name = name;
            if(ImGui.InputText("Mijn commando", ref mine, 60)) tgNew.Mine = mine;
            if(ImGui.InputText("Commando partner", ref theirs, 60)) tgNew.Theirs = theirs;
            if(ImGui.InputText("Tekst (/em)", ref line, 200)) tgNew.Line = line;
            if(ImGui.Button("Toevoegen") && name.Trim().Length > 0 && mine.StartsWith('/') && TgAll().All(i => i.Id != name.Trim())) {
                tgNew.Name = tgNew.Id = name.Trim();
                if(!tgNew.Theirs.StartsWith('/')) tgNew.Theirs = tgNew.Mine;
                tg.Custom.Add(tgNew); tgNew = new(); TgSave();
            }
            foreach(var c in tg.Custom.ToArray())
                if(ImGui.SmallButton("verwijder " + c.Name)) { tg.Custom.Remove(c); tg.Tuned.Remove(c.Id); tg.Favorites.Remove(c.Id); TgSave(); }
            ImGui.EndTabItem();
        }
        if(ImGui.BeginTabItem("Geschiedenis")) {
            foreach(var h in tg.History) ImGui.TextUnformatted(h);
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }
    private bool tgBarShown;

    private void DrawTogetherBar() {
        var partner = TgTarget();
        var any = false;
        foreach(var id in tg.Favorites) {
            if(TgFind(id) is not { } item) continue;
            if(any) ImGui.SameLine();
            any = true;
            if(ImGui.Button(item.Name + "##bar") && partner != null) TgInvite(partner, item);
        }
        if(!any) ImGui.TextDisabled("Zet in /together een [*] bij je favorieten.");
    }

    private sealed class TogetherWindow : Window {
        private readonly Plugin p;
        public TogetherWindow(Plugin plugin) : base("Floofy Together###floofytogether") { p = plugin; Size = new Vector2(520, 560); SizeCondition = ImGuiCond.FirstUseEver; }
        public override void OnOpen() => p.tgBarShown = p.tg.Bar;
        public override void Draw() => p.DrawTogether();
    }
    private sealed class TogetherBar : Window {
        private readonly Plugin p;
        public TogetherBar(Plugin plugin) : base("Floofy snelbalk###floofybar", ImGuiWindowFlags.AlwaysAutoResize) { p = plugin; RespectCloseHotkey = false; }
        public override void Draw() => p.DrawTogetherBar();
    }
}
