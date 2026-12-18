using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.World;
using ScpcbD.World.Npcs;
using static ScpcbD.Annex.AnnexComics;
using Panel = ScpcbD.Annex.AnnexComics.Panel;

namespace ScpcbD.Annex;

/// <summary>SCP-095's comics as drawn pages (user 2026-12-18: "make the scp-095 comic books have actual panels and look like
/// whats described in lore"): each original is a cover, two pages of panels and the back-page ad; each lost issue a cover and a
/// page whose panels show the run as it stands when you open it. Art: tools/annex_assets/comic095.py.</summary>
public sealed partial class Scp095
{
    void RegisterBooks()
    {
        for (int i = 0; i < 3; i++) { int k = i; Books[Originals[k].name] = () => OriginalPages(k); }
        for (int i = 0; i < LostTitles.Length; i++) { int k = i; Books[IssueName(k)] = () => LostPages(k); }
    }

    static Panels Layout(string header, params Panel[] ps) => ps.Length switch
    {
        1 => new Panels(new[] { ps }, null, header),
        2 => new Panels(new[] { new[] { ps[0] }, new[] { ps[1] } }, null, header),
        3 => new Panels(new[] { new[] { ps[0] }, new[] { ps[1], ps[2] } }, new[] { 1f, 1.1f }, header),
        _ => new Panels(new[] { new[] { ps[0] }, new[] { ps[1], ps[2] }, ps.Skip(3).ToArray() }, null, header),
    };

    static readonly Color Red = new(0.78f, 0.2f, 0.16f);

    static List<Page> OriginalPages(int n) => n switch
    {
        0 => new List<Page>
        {
            new Cover("cover1", 1, "Space Admiral Carter", "THE VENUSIANS ATTACK!", Red),
            Layout("SPACE ADMIRAL CARTER",
                new Panel("saturn", "The rocket-ship VALIANT streaks past the rings of Saturn, RONNIE RAY-GUN at the wheel!"),
                new Panel("wheel", "", "Steady as she goes! Not a Venusian in sight..."),
                new Panel("viewscreen", "Then - an urgent call from Earth!", "Ronnie! The Venusian fleet has crossed the Neutral Line!", 1, true)),
            Layout("",
                new Panel("saturn", "Ronnie outflies the whole fleet, out-thinks its commander...", "Too slow, Venus!"),
                new Panel("duel", "...and finally out-punches him in a duel on the hull of the enemy flagship!", "Take THAT, you Venusian varmint!", 1, true),
                new Panel("medal", "LATER, AT SPACE COMMAND...", "Just doing my job, Admiral. The galaxy needs a man who doesn't blink.", 1, true)),
            new Back(LostTitles),
        },
        1 => new List<Page>
        {
            new Cover("cover2", 2, "Space Assassin!", "A KILLER ON THE STATION!", new Color(0.16f, 0.24f, 0.47f)),
            Layout("SPACE ASSASSIN!",
                new Panel("assassin", "A masked figure in a black space-suit creeps through the corridors of Space Station Seven..."),
                new Panel("hatch", "RONNIE, ON WATCH:", "Funny... I could've sworn that hatch was closed."),
                new Panel("viewscreen", "The President of the Earth Federation lands within the hour.", "Guard him with your life, Ronnie!", 1, true)),
            Layout("",
                new Panel("shot", "The assassin strikes! Ronnie takes the shot meant for the President - on his chest-plate!", "Not today, mister!"),
                new Panel("run", "...and chases the killer down into the station's reactor!", "You can't hide in there!"),
                new Panel("unmask", "UNMASKED - the station's own security chief!", "Sometimes the danger's already inside the walls.", 1, true)),
            new Back(LostTitles, Circled: 7),
        },
        _ => new List<Page>
        {
            new Cover("cover3", 3, "Jungle Planet!", "LIZARD-MEN!", new Color(0.16f, 0.43f, 0.2f)),
            Layout("JUNGLE PLANET!",
                new Panel("crash", "The VALIANT crash-lands in a steaming jungle of purple ferns!"),
                new Panel("ferns", "", "Atmosphere's breathable. Wildlife... less so.", 1, true)),
            Layout("",
                new Panel("ferns", "Across the jungle Ronnie and his crew fight - past a swamp that eats men whole!", "Keep moving! Don't let it get your boots!"),
                new Panel("lizards", "The lizard-people's sacred machine is broken. Ronnie fixes it - and makes friends for life!", "Hand me that wrench, pal.", 1, true),
                new Panel("liftoff", "LIFT-OFF!", "Every place has a way out, if you're brave enough to look for it.", 1, true)),
            new Back(LostTitles, Scrawl: "find them all"),
        },
    };

    static readonly string[] Blurbs = { "DON'T BLINK!", "HE COMES THROUGH WALLS!", "DON'T LOOK!", "THE CURE IS WORSE!", "TRAITORS!", "TICK TICK TICK!", "LIGHTS OUT!", "THE WAY OUT!", "THE WAY OUT!" };

    List<Page> LostPages(int i)
    {
        string title = LostTitles[i][(LostTitles[i].IndexOf(' ') + 1)..];
        var pages = new List<Page> { new Cover($"cover{i + 4}", i + 4, title, Blurbs[i], i % 2 == 0 ? Red : new Color(0.16f, 0.24f, 0.47f)) };
        var scps = Player == null ? new List<Node3D>() : Scps();
        string h = title.ToUpperInvariant();
        switch (i)
        {
            case 0:
            {
                var s = scps.OfType<Npc173>().FirstOrDefault();
                pages.Add(s == null
                    ? Layout(h, new Panel("plinth", "Space-Station Seven. The plinth is empty.", "Gone? But where?"),
                                new Panel("ronnie_watch", "NOT EVERY MONSTER IS STILL OUT THERE..."))
                    : Layout(h, new Panel("statue", $"A concrete figure, daubed red and green, standing in a corridor {Where(s.GlobalPosition)}."),
                                new Panel("ronnie_watch", "", "It only moves when nobody's watching - so I'll watch it every second!"),
                                new Panel("statue_close", "His eyes water. He blinks. The figure is closer. DON'T BLINK, SPACEMAN!")));
                break;
            }
            case 1:
            {
                var s = scps.OfType<Npc106>().FirstOrDefault();
                pages.Add(WorldState.Contained106
                    ? Layout(h, new Panel("cylinder", "A bent old man in a glass cylinder, sinking into black tar.", "Corrosion Man is caged at last - by a scream, of all things!"),
                                new Panel("slime", "BUT FOR HOW LONG?"))
                    : s == null || s.Idle
                    ? Layout(h, new Panel("ronnie_watch", "Walls running with black slime.", "Something's rotting its way through this station."),
                                new Panel("slime", "A grinning face in the floor. HE HASN'T COME FOR YOU... YET."))
                    : Layout(h, new Panel("oldman", $"A rotting old man steps out of a wall {Where(s.GlobalPosition)}, the floor bubbling black under him."),
                                new Panel("run", "THE CORRIDORS ARE HIS!", "Run, cadet! Don't let him drag you down into his pocket of space!", 1, true)));
                break;
            }
            case 2:
            {
                var s = scps.OfType<Npc096>().FirstOrDefault();
                pages.Add(s == null
                    ? Layout(h, new Panel("cell", "An empty cell, its walls scored. THE GIANT WEEPS ELSEWHERE."))
                    : Layout(h, new Panel("giant", $"A pale, starved giant sits with its face in its hands, {Where(s.GlobalPosition)}."),
                                new Panel("shield", "", "Whatever you do - don't look at its face!"),
                                new Panel("monitor", "A camera monitor flickers on in the corner. NOT EVEN ON A SCREEN!")));
                break;
            }
            case 3:
            {
                var s = scps.OfType<Npc049>().FirstOrDefault();
                pages.Add(s == null
                    ? Layout(h, new Panel("mask", "A beaked mask on an empty table. THE DOCTOR IS OUT."))
                    : Layout(h, new Panel("doctor", $"A robed figure in a beaked mask {Where(s.GlobalPosition)}, bending over a fallen trooper.", "Do not be afraid. I am the cure."),
                                new Panel("risen", "The trooper stands up again, wrong. HIS PATIENTS NEVER STAY DEAD!")));
                break;
            }
            case 4:
            {
                int n = 0;
                if (Player != null)
                {
                    var pr = Facility.RoomAt(Player.GlobalPosition);
                    foreach (var g in NpcHuman.All)
                        if (GodotObject.IsInstanceValid(g) && !g.IsDead && g.Type == NpcHuman.Kind.Guard && pr != null && Facility.RoomAt(g.GlobalPosition)?.Zone == pr.Zone) n++;
                }
                pages.Add(n == 0
                    ? Layout(h, new Panel("empty_post", "Empty guard posts, helmets on the floor.", "Where did all the troopers go?"),
                                new Panel("ronnie_watch", "FOR NOW, THE IRON MOON IS QUIET."))
                    : Layout(h, new Panel("troopers", $"{n} trooper{(n == 1 ? "" : "s")} in iron helmets on these very decks, rifles up."),
                                new Panel("ronnie_hands", "", "Hold your fire, men - it's me!"),
                                new Panel("troopers", "THEY'LL SHOOT ON SIGHT!", "Orders are orders, spaceman. Nobody leaves.", 1, true)));
                break;
            }
            case 5:
            {
                bool armed = ScpcbD.Game.Events.EventSystem.Current?.Find("room2nuke") is { State: 1 };
                pages.Add(armed
                    ? Layout(h, new Panel("levers_armed", "Two levers thrown down in a concrete room. A dial reads ARMED."),
                                new Panel("ronnie_hands", "TICK... TICK... TICK...", "If anyone reaches the surface gate, the whole base goes up with them!", 1, true))
                    : Layout(h, new Panel("levers_safe", "Two great levers in a concrete room, both up. A dial reads SAFE."),
                                new Panel("ronnie_watch", "THE BOMB SLEEPS - FOR NOW.", "One pull and Base Zero is a crater. Leave them be, cadet.", 1, true)));
                break;
            }
            case 6:
            {
                bool on = DoorNode.RemoteDoorOn;
                pages.Add(on
                    ? Layout(h, new Panel("control_lit", "BUT WHO ELSE IS AT THE CONTROLS?", "Mercury Control has power to every door!"))
                    : Layout(h, new Panel("control_dark", "IN THE DARK, THEY CAN'T SEE YOU... AND YOU CAN'T SEE THEM.", "The remote doors are dead - we'll have to find the switch!")));
                break;
            }
            case 7:
                pages.Add(Layout(h, new Panel("stair", "RONNIE at the foot of a great concrete stair, daylight far above."),
                                    new Panel("ronnie_watch", "", "Two gates out of this place, cadet. Only one of them is the right one."),
                                    new Panel("torn", "CONCLUDED IN ISSUE #12!")));
                if (HasBoth()) pages.Add(Spread());
                break;
            default:
                pages.Add(Layout(h, new Panel("sky", HasBoth() ? "Daylight, sky, wind - the other half of the picture in issue #11." : "Daylight, sky, wind. The rest of the page is the other half of a picture - it needs issue #11 beside it. (Hold issue #11 as well to read the spread.)")));
                if (HasBoth()) pages.Add(Spread());
                break;
        }
        return pages;
    }

    bool HasBoth() => Inv != null && Inv.Slots.Any(s => s?.Data.Name == IssueName(7)) && Inv.Slots.Any(s => s?.Data.Name == IssueName(8));

    /// <summary>The two-page spread (#11 + #12): both gates as they stand now.</summary>
    Panels Spread()
    {
        bool armed = ScpcbD.Game.Events.EventSystem.Current?.Find("room2nuke") is { State: 1 };
        var a = WorldState.Contained106
            ? new Panel("gate_a_open", "GATE A: an open sky, a helicopter's searchlight. The way is clear of the Corrosion Man - but men in black with rifles wait on the bridge, and they are not here to rescue anyone.")
            : new Panel("gate_a_106", "GATE A: the Corrosion Man rising out of the tarmac at the top of the stair, a turret hammering at him. Behind him, a helicopter and men with rifles.");
        var b = armed
            ? new Panel("gate_b_armed", "GATE B: a giant scaled beast tearing at a helicopter over the gate - and beneath it all, the bomb is ARMED. Step out and the base goes up behind you.", "CHOOSE WELL, SPACEMAN!")
            : new Panel("gate_b_safe", "GATE B: a giant scaled beast tearing at a helicopter over the gate. The bomb sleeps. Troopers below, waiting for whoever comes up the stair.", "CHOOSE WELL, SPACEMAN!");
        return new Panels(new[] { new[] { a }, new[] { b } }, null, "THE CENTRE SPREAD - #11 + #12");
    }

    /// <summary>The lost issue as text (the document behind the item: what the scanner and the inventory read).</summary>
    string Issue(int i) => AnnexComics.Text($"THE ATOMIC ADVENTURES OF RONNIE RAY-GUN\n{LostTitles[i]}\n10 CENTS", LostPages(i));
}
