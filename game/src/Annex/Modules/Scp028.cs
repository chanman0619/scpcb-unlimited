using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.World;
using ScpcbD.World.Npcs;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-028 "Knowledge" (Dr Gears; image Ian S). A bare 6 x 6 x 3 m concrete room, its single door,
/// and a square taped on the floor where the effect is. Step into the square and you know
/// something you didn't: something useful (the whole facility map, every door code, where an
/// SCP is right now, what an item in your pocket does), something useless (a phone number,
/// Greenland's geology, a recipe), or something that hurts (a truth too big to hold: sanity and
/// sight; very rarely, the realisation that this is not life, which stops the heart).
/// The first two visits are free. After that each one leaves a worse migraine (blur, a stagger),
/// and the odds of the bad result climb.
/// </summary>
public sealed class Scp028 : AnnexModule
{
    public override string Number => "028";
    public override string Title => "Knowledge";
    public override string ObjectClass => "Safe";
    public override float Width => 6.6f;
    public override float Depth => 6.8f;
    public override int EntranceKey => 2; // no level in the article: Safe, Level 2

    const float H = 3f;
    static readonly Vector3 Sq = new(0, 0, 4.0f);
    const float Half = 0.8f;
    bool _in;
    int _visits;
    float _migraine;

    public override (Vector3 eye, Vector3 at) Photo => (new Vector3(-0.3f, 0, 1.0f), new Vector3(0, 0.3f, Sq.Z));

    public override void Build()
    {
        var conc = AnnexKit.Mat("concretewall.jpg");
        Shell(AnnexKit.Mat("concretefloor.jpg"), conc, AnnexKit.Mat("concretewall.jpg"), H);
        Kit.Light(new Vector3(0, H - 0.15f, 3.4f), new Color(1f, 0.97f, 0.9f), 1.0f, 8);
        // the taped square, four strips, the corners overlapped one over the other (staggered heights)
        var tape = AnnexMesh.Solid(new Color(0.85f, 0.85f, 0.82f), 0.9f);
        for (int s = -1; s <= 1; s += 2)
        {
            Kit.Box(Sq + new Vector3(s * Half, 0.003f, 0), new Vector3(0.06f, 0.004f, Half * 2 - 0.07f), tape, 1f, false);   // the sides stop short
            Kit.Box(Sq + new Vector3(0, 0.003f, s * Half), new Vector3(Half * 2 + 0.06f, 0.004f, 0.06f), tape, 1f, false);   // of the full-length ends
        }
        Kit.Plate("SCP-028\nAUTHORISED EXPOSURE ONLY", new Vector3(-1.2f, 1.75f, WallT + 0.004f), 0, 0.6f, AnnexPlates.Style.Caution);
        Doc("Document SCP-028", DocText, new Vector3(Width / 2 - 0.4f, 0.02f, 1.0f));
        Doc("028 Exposure Notes", Notes, new Vector3(-Width / 2 + 0.5f, 0.02f, 1.3f));
    }

    public override void Tick(float ft)
    {
        if (_migraine > 0)
        {
            _migraine -= ft;
            if (Rand(0, 400) == 0) { Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 120 + _visits * 30); Player.CameraShake = Mathf.Max(Player.CameraShake, 1.5f); }
        }
        var p = PlayerLocal;
        bool inside = PlayerInside && Mathf.Abs(p.X - Sq.X) < Half && Mathf.Abs(p.Z - Sq.Z) < Half;
        if (inside && !_in) Know();
        _in = inside;
    }

    void Know()
    {
        _visits++;
        // after two free visits: migraines, and the bad result grows likelier
        int extra = Mathf.Max(0, _visits - 2);
        float harmful = 0.15f + extra * 0.15f, deadly = extra == 0 ? 0 : 0.08f + extra * 0.08f;
        double r = Rng.NextDouble();
        GD.Print($"[028] visit {_visits}: harmful {harmful:0.00}, deadly-in-harmful {deadly:0.00}");
        if (r < harmful) Harm(Rng.NextDouble() < deadly);
        else if (r < harmful + (1 - harmful) * 0.55f) Useful();
        else Useless();
        if (extra > 0)
        {
            _migraine = 70 * 60 * (1 + extra);
            Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 400 + extra * 250);
            Say(extra == 1 ? "A migraine settles in behind your eyes." : "The migraine is splitting your skull. The room tilts when you turn.", 5);
        }
    }

    /// <summary>What SCP-028 tells you, as one CB message line (user 2026-12-11: no document pop-up; a line on
    /// screen, about this run where it can be).</summary>
    void Show(string text) { Say(text, 7); GD.Print("[028] " + text); }

    void Useful()
    {
        var options = new List<System.Func<string?>>
        {
            () =>
            {
                for (int x = 0; x < Facility.MapFound.GetLength(0); x++)
                    for (int z = 0; z < Facility.MapFound.GetLength(1); z++) Facility.MapFound[x, z] = true;
                return "You know every corridor of this facility, as if you'd walked them a hundred times. (Your S-NAV shows the whole map.)";
            },
            () =>
            {
                var codes = Facility.Doors.Where(d => d.Data.Code != "").ToList();
                if (codes.Count == 0) return null;
                var d = codes[Rng.Next(codes.Count)];
                // (user 2026-12-11: "the keypad in somewhere off the map wants 1234" wasn't a sentence)
                return $"You know the code for the keypad door {Where(Facility.RoomAt(d.GlobalPosition))}: {d.Data.Code}.";
            },
            () =>
            {
                var scps = ScpsLoose();
                if (scps.Count == 0) return null;
                var sc = scps[Rng.Next(scps.Count)];
                string who = sc switch { Npc173 => "SCP-173", Npc106 => "SCP-106", Npc096 => "SCP-096", _ => "SCP-049" };
                var room = Facility.RoomAt(sc.GlobalPosition);
                return room == null ? $"You know {who} is nowhere at all right now. Just waiting." : $"You know {who} is {Where(room)} right now{(sc.GlobalPosition.DistanceTo(Player.GlobalPosition) < 40 ? " - much too close" : "")}.";
            },
            () =>
            {
                // the best keycard lying loose somewhere in this run
                var cards = Facility.Items.Where(i => GodotObject.IsInstanceValid(i) && i.Data.TempName.StartsWith("key") && i.Data.TempName.Length == 4 && !Inv.Slots.Contains(i)).ToList();
                if (cards.Count == 0) return null;
                var best = cards.OrderByDescending(i => i.Data.TempName[3]).First();
                return $"You know there's a {best.Data.Name} lying {Where(Facility.RoomAt(best.GlobalPosition))}.";
            },
            () =>
            {
                var held = Inv.Slots.Where(i => i != null).Select(i => i!).ToList();
                if (held.Count == 0) return null;
                var it = held[Rng.Next(held.Count)];
                return $"You know what your {it.Data.Name.ToLowerInvariant()} is: {ItemLore(it.Data.TempName, it.Data.Name)}";
            },
            // SCP-074's card (user 2026-12-14): SCP-028 is the only way to learn physics - and the woodlouse knows when you have
            () =>
            {
                if (Scp074.PhysicsKnown) return null;
                Scp074.PhysicsKnown = true;
                return "You understand physics. All of it - mechanics, fields, the quantum states under everything - as clearly as if you'd taught it for thirty years. Somewhere in the facility, something turns towards you.";
            },
            () => A.Modules.Any(m => m is Scp025) ? $"You know the wardrobe room's code is {Scp025.Code}. You know not to put anything on." : null,
            () =>
            {
                var gates = Facility.Layout.Rooms.Where(r => r.Template.Name is "gateaentrance" or "exit1").ToList();
                if (gates.Count == 0) return null;
                var g = gates[Rng.Next(gates.Count)];
                return $"You know the way out: {(g.Template.Name == "exit1" ? "Gate B" : "Gate A")}, through {Place(g)}.";
            },
        };
        foreach (var pick in options.OrderBy(_ => Rng.Next()))
            if (pick() is { } line) { Show(line); return; }
        Useless();
    }

    List<Node3D> ScpsLoose()
    {
        var root = NpcHuman.All.FirstOrDefault(GodotObject.IsInstanceValid)?.GetParent();
        return root == null ? new() : ScpcbD.World.Npcs.ScpNodes.Under(root).Where(n => n is Npc173 or Npc106 or Npc096 or Npc049 && n is Node3D { Visible: true }).Cast<Node3D>().ToList();
    }

    static string ItemLore(string t, string name) => t switch
    {
        "scp500" => "one pill cures anything a body can catch. Anything.",
        "scp006" => "water from a spring in Russia. It cures what SCP-500 can't - curses included.",
        "scp714" => "a jade ring that dulls you. Sleepy, slow, and very hard for some things to reach.",
        "scp513" => "a cowbell. Ring it and something tall and thin will follow you for the rest of your life.",
        "nav" or "navigator" => "it maps what you've walked. It could map more, if you knew more.",
        "gasmask" or "supergasmask" => "it keeps out the air, not what's in your head.",
        "scp025" => "it once belonged to someone who died. It still remembers how.",
        "key0" or "key1" or "key2" or "key3" or "key4" or "key5" or "key6" => "a keycard. The doors don't care who holds it.",
        _ => $"nothing, really. It is exactly what it looks like: {name.ToLowerInvariant()}."
    };

    void Useless()
    {
        string[] facts =
        {
            "You know the phone number of a laundromat in Dayton, Ohio. It closes at nine on Sundays.",
            "You know the geology of Greenland. Mostly gneiss. You could lecture on it for an hour.",
            "You know how to make a perfect béarnaise. It does not help.",
            "You know the middle name of every member of a 1987 Norwegian curling team.",
            "You know the exact number of ceiling tiles in Light Containment. It is not a useful number.",
            "You know that octopuses taste with their arms.",
            $"You know this facility's seed is {Facility.Layout.Seed}. You have no idea what that means.",
            // SCP-055: the one thing it can't leave you knowing (registry: "028's Knowledge can forget the answer")
            "You know what SCP-055 is. You know exactly what it is, and it is so simple that you almost laugh. You know what SCP-055 is. You know what SCP-055",
        };
        Show(facts[Rng.Next(facts.Length)]);
    }

    void Harm(bool deadly)
    {
        if (deadly)
        {
            GD.Print("[028] the deadly result");
            Player.KillAs(DeathKind.Vanish, null, "Subject D-9341 stepped into SCP-028's area of effect and collapsed, eyes open. EEG showed a single burst of activity, then nothing. The last thing the subject said was \"This isn't...\"");
            return;
        }
        Player.Sanity = Mathf.Min(Player.Sanity, -650);
        Drinks.BlurTimer = Mathf.Max(Drinks.BlurTimer, 900);
        Player.CameraShake = Mathf.Max(Player.CameraShake, 3);
        Show("You know how small you are, and how little any of this will ever have mattered. You can't un-know it.");
    }

    /// <summary>Where something is, as you'd say it: "in the server room in Heavy Containment".</summary>
    internal static string Where(Sim.Map.RoomInstance? r) => r == null ? "out in the annex wing" : "in " + Place(r);

    /// <summary>A room as a person would name it, with its zone: "the server room in Heavy Containment".</summary>
    internal static string Place(Sim.Map.RoomInstance r)
    {
        string zone = r.Zone switch { 1 => "Light Containment", 2 => "Heavy Containment", 3 => "the Entrance Zone", _ => "the facility" };
        string n = r.Template.Name;
        string room = n switch
        {
            "start" => "the intro chamber", "lockroom" or "lockroom2" => "the lockdown room", "room012" => "SCP-012's room",
            "914" => "SCP-914's room", "room2sl" => "the security monitoring room", "room205" => "SCP-205's chamber",
            "room1123" => "SCP-1123's room", "room2scps" or "room2scps2" => "the SCP storage corridor", "room860" => "SCP-860's room",
            "room2nuke" => "the warhead control room", "room049" => "SCP-049's chamber", "room106" => "SCP-106's containment",
            "room035" => "SCP-035's chamber", "room079" => "SCP-079's chamber", "room2pipes" => "the pipe corridor",
            "room2tunnel" => "the maintenance tunnel", "room966" => "SCP-966's room", "room2servers" => "the server room",
            "room2cafeteria" => "the cafeteria", "room2offices" or "room2offices2" or "room2offices3" or "room2poffices" or "room2poffices2" => "the offices",
            "gateaentrance" => "the Gate A entrance", "exit1" => "the Gate B exit", "coffin" => "SCP-895's chamber",
            "checkpoint1" or "checkpoint2" => "the checkpoint", "room2testroom2" => "the test room", "room3z3" => "the waiting area",
            "room2tesla_lcz" or "room2tesla_hcz" or "room2tesla" => "the Tesla gate", "room2ccont" => "the electrical centre",
            "room2closets" => "the storage closets", "room2storage" => "the storage room", "room2toilets" => "the toilets",
            "room2elevator" => "the elevator", "room1archive" => "the archive", "room2doors" => "the double doors",
            "room2gw" or "room2gw_b" => "the gas-lock", "room3storage" => "the storage area", "room1162" => "SCP-1162's room",
            "room178" => "SCP-178's room", "room1499" => "SCP-1499's room", "room3pit" or "room4pit" => "the pit",
            "room2_4" or "room2_3" or "room2" => "a corridor", "room3" or "room3_2" => "a T-junction", "room4" or "room4_2" or "room4info" => "a crossroads",
            "endroom" or "endroom2" => "a dead end",
            _ => n.StartsWith("room4") ? "a crossroads" : n.StartsWith("room3") ? "a T-junction" : n.StartsWith("room2c") ? "a corner"
                : n.StartsWith("room2") ? "a corridor" : n.StartsWith("room1") || n.StartsWith("endroom") ? "a dead end" : "a room",
        };
        return $"{room} in {zone}";
    }

    static IEnumerable<Node> Descendants(Node n)
    {
        foreach (var c in n.GetChildren()) { yield return c; foreach (var d in Descendants(c)) yield return d; }
    }

    /// <summary>SCP-030's tincture: the migraine lifts.</summary>
    public void Soothe() { _migraine = 0; Drinks.BlurTimer = 0; }

    public override string Describe() => $"visits {_visits} migraine {_migraine / 70:0}s";

    public override void Test(string arg)
    {
        switch (arg)
        {
            case "useful": Useful(); break;
            case "useless": Useless(); break;
            case "harm": Harm(false); break;
            case "visit": Know(); break;
        }
    }

    const string DocText = @"Item #: SCP-028

Object Class: Safe

Special Containment Procedures: SCP-028 is sealed in a 6 m x 6 m x 3 m concrete room with a single door, guarded by two armed personnel. Exposure is permitted to authorised personnel only. Personnel who enter SCP-028's area of effect without authorisation are to be detained.

Description: SCP-028 is an effect occupying a region of roughly 1.5 m square at the centre of its room (marked with tape). A person entering the region gains a piece of knowledge they did not previously have. The knowledge appears to be chosen at random. Most of it is trivial. Some has proven valuable. Some has proven harmful; see Exposure Notes.

Repeated exposure produces severe migraines, worsening with each visit beyond the second.";

    const string Notes = @"028 EXPOSURE NOTES

Subject D-2214, 1st visit: the telephone number of a laundromat. Confirmed real.
2nd visit: the location of a misplaced pallet of supplies in Storage C. Found.
3rd visit: migraine. Recipe for hollandaise.
4th visit: migraine, vomiting. Subject would not say what he'd learned. Wept for two days.
5th visit: subject collapsed. Last words: ""This isn't ..."" Did not recover.

Recommendation: TWO VISITS. NO MORE. I don't care how good the first one was.";
}
