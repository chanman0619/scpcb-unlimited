using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Player;
using ScpcbD.Core;
using ScpcbD.Sim.Items;
using ScpcbD.World;

namespace ScpcbD.Annex;

/// <summary>What using an item says when it has no use of its own, or not here (user 2026-12-25: "a lot of these item
/// descriptions say they have not been ported over yet"). --annex-useaudit lists the items that end up here.</summary>
public static class AnnexItemLooks
{
    static readonly Dictionary<string, string> Looks = new()
    {
        ["cup198mug"] = "A white mug with blue stripes, half full. There's no maker's name on it.",
        ["cup198can"] = "A soda can, already open, half full. Where the brand should be there's only colour.",
        ["cup198bottle"] = "A plastic water bottle, half full. The label has no words on it.",
        ["cup198foam"] = "A foam cup, half full. It's warmer than it should be.",
        ["cup198shot"] = "A shot glass, half full of something thick.",
        ["toybear137"] = "A stuffed bear with one button eye. Used on SCP-137, or put down near it, it would be a bear.",
        ["toysoldier137"] = "A green plastic soldier. He's aiming at you. He'd be aiming at anybody.",
        ["toytrain137"] = "A tin train, wound up. It wants a long straight corridor.",
        ["toyduck137"] = "You squeeze it. It squeaks.",
        ["toyprincess137"] = "A princess doll. She's lovely. She says nothing at all.",
        ["bag138"] = "A sedative, for a drip. It goes on the stand beside SCP-138's bed.",
        ["copy140"] = "The safe copy. It says what the other one says, up to a point. There's a steel tray with a gas ring for things like this.",
        ["blank140"] = "A sheet of paper, quite blank. It used to say something.",
        ["sword143"] = "Grey wood, and it weighs nothing. Click to swing it.",
        ["knife"] = "A combat knife. There's something dried along the edge.",
        ["mod172engineer"] = "A brass drum with a toothed wheel on its band. It goes in SCP-172's chest: talk to him.",
        ["mod172medic"] = "A brass drum with a cross on its band. It goes in SCP-172's chest: talk to him.",
        ["mod172soldier"] = "A brass drum with crossed sabres on its band. It goes in SCP-172's chest: talk to him.",
        ["mod172caretaker"] = "A brass drum with a kettle on its band. It goes in SCP-172's chest: talk to him.",
        ["mod172king"] = "A brass drum with a crown on its band. It goes in SCP-172's chest: talk to him.",
        ["twine167"] = "Click with it in your hand: tie it inside SCP-167 and it pays out behind you. Out here, tie it wall to wall, at shin height.",
        ["paint167"] = "Take it in your hand, hold the button and move: it paints any wall or floor. It stays.",
        ["idol167"] = "Clay, two and a half thousand years old. It's looking at you.",
        ["dummy174"] = "It's only wood. Click with it in your hand to talk to it.",
        ["pills174"] = "Class-B amnestics. Use one if you've grown too fond of something.",
        ["map175"] = "Near something hidden, it's a map to it. Click to look at it.",
        ["glue170"] = "A yellow tube of glue. Click with it in your hand: on a shut door, or at somebody's feet.",
        ["calc168"] = "It's looking at you. Click to talk to it.",
        ["photo168"] = "Twenty-four children in a field. Somebody has drawn a ring round one of them.",
        ["bat"] = "A nine-volt battery. Drag it onto a radio, a navigator or a pair of goggles.",
        ["18vbat"] = "An eighteen-volt battery. Drag it onto something that takes one.",
        ["coarsebat"] = "A tired battery.",
        ["killbat"] = "It's warm, and it ticks. You wouldn't put this in anything you were holding.",
        ["flat119"] = "A flat battery. The oven had everything there was in it.",
        ["calcium127"] = "Calcium powder. Not for you: it's for the gun. Drag it onto SCP-127 to feed it.",
        ["protein127"] = "Protein powder. Not for you: it's for the gun. Drag it onto SCP-127 to feed it.",
        ["card048"] = "A catalogue card for SCP-048. There is no SCP-048. Things go missing around it.",
        ["costume082"] = "Theatre stuff, and the good kind. A king would like it. There's one who thinks he is.",
        ["drive062"] = "An empty external drive. It goes in a machine with something on it worth having.",
        ["drive062data"] = "A drive with something from SCP-062 on it. It's heavier than it was. It can't be.",
        ["egg111"] = "A dragon-snail's egg. It's cold. It needs warmth, or good soil.",
        ["emptycup"] = "An empty paper cup. It still smells of coffee.",
        ["lavender049"] = "A sprig of lavender. Hold it out in front of you, and the doctor might think twice.",
        ["pet040c"] = "It's asleep in your hands, humming. While it hums, nobody seems to hear your footsteps.",
        ["revolver093"] = "An old revolver. Click to fire it, and again on an empty chamber to reload.",
        ["scp033"] = "One sheet of paper, and the number on it. You've counted past it all your life. Keep it away from anything electronic.",
        ["painting151"] = "A picture, in its cloth, tied with string. The string is damp. Hold it up to a wall and use it to hang it.",
        ["oxygen151"] = "A small bottle with a mask. Two minutes of very clean air.",
        ["spray149"] = "Insect spray. Click to use it. Ten bursts, if it isn't windy.",
        ["uvlamp030"] = "A lamp with a violet light. Hold it out and point it; click to switch it off or on.",
        ["seeds156"] = "Five dark red seeds in a specimen bag. Swallow one and you'll be dead for a while. Or give one to somebody.",
        ["gloves162"] = "Gloves made of steel plates on leather. With them you can take hold of SCP-162, or of somebody who's caught on it.",
        ["filter163"] = "A clean air filter in its wrapper. SCP-163's enclosure needs one every week.",
        ["dose164"] = "A course of treatment, all in one syringe. It's for SCP-164.",
        ["sign159"] = "A neon sign that says OPEN, with its cord. Hold it up to a window and use it. Pull the plug while it's lit, and nothing comes in.",
        ["jar158"] = "An empty glass jar with a steel collar. It fits the slot of the console it came from.",
        ["soul158"] = "Something is moving in it, slowly, and it's warm. It lights your way, and it'll fill any flat battery you hold it against.",
        ["scp154"] = "Two bronze bracelets, on one arm. Hold the button to draw, let go to loose.",
        ["scp148"] = "A panel of dull metal. Your head goes quiet when you hold it close. Two of these, and somebody clever with a hammer, would make something.",
        ["scp148ingot"] = "A small, very heavy ingot. The inside of your head is perfectly quiet.",
        ["Playing Card"] = "A playing card. It's a good one. It opens nothing.",
        ["Mastercard"] = "Somebody's credit card. The readers here aren't that kind.",
        ["Origami"] = "A folded paper bird. Somebody had a long night shift.",
        ["Electronical components"] = "A handful of electronic parts. SCP-914 might make something of them.",
        ["Combination Padlock"] = "A combination padlock, open. The number is long gone.",
        ["Corroded Key Card"] = "A key card, eaten through. No reader would know it now.",
        ["Novelty Foam Finger"] = "A large foam finger. Number one.",
        ["Pulped Paper"] = "Wet grey pulp. It was a document, once.",
        ["Magnesium Ribbon"] = "A curl of bright grey metal. It would burn very white.",
    };
    // used from the hand, and with no model of their own there: the picture is shown instead (Inventory.HeldIcons)
    static readonly HashSet<string> InHand = new() { "scp033", "bat", "18vbat", "killbat", "coarsebat" };

    /// <summary>Stays in the hand once used: something is done with it there (swung, fired, held out, offered).</summary>
    public static bool Held(string temp) => InHand.Contains(temp) || AnnexHeldView.Shows(temp);

    public static bool Has(string temp) => Looks.ContainsKey(temp);
    public static string Of(ItemInstance d) => Looks.TryGetValue(d.TempName, out var t) || Looks.TryGetValue(d.Name, out t) ? t : $"{d.Name}. There's nothing to use it on here.";
}

public partial class Annex
{
    int _useIx = -1;
    /// <summary>--annex-useaudit: every kind of item, used from the inventory in the corridor; lists those with no use and no text.</summary>
    void UseAudit()
    {
        var all = ItemTemplates.All.GroupBy(t => t.TempName == "misc" ? t.Name : t.TempName).Select(g => g.First()).ToList();
        if (_useIx < 0) { Inventory.NoUse = new(); _useIx = 0; PlayerController.GodMode = true; }
        for (int k = 0; k < 30 && _useIx < all.Count; k++, _useIx++)
        {
            var t = all[_useIx]; if (t.TempName is "veryfinevest" or "1123") continue;
            var at = Player.GlobalPosition; ItemNode? it = null;
            try
            {
                it = Facility.SpawnItem(t.Name, t.TempName, at.X / Units.BlitzToMeters, at.Y / Units.BlitzToMeters, -at.Z / Units.BlitzToMeters);
                if (Inventory.IsBox(it.Data)) { AnnexVoid.RemoveItem(this, it); continue; } Inventory.SelectedItem = it; Inventory.OnUsed();
            }
            catch (Exception e) { GD.Print($"useaudit {t.TempName}: {e.GetType().Name}"); }
            Inventory.SelectedItem = null; Ui.CloseDialog(); if (it != null && GodotObject.IsInstanceValid(it)) AnnexVoid.RemoveItem(this, it);
        }
        if (_useIx % 60 == 0) GD.Print($"useaudit at {_useIx} of {all.Count}");
        if (_useIx != all.Count) return;
        _useIx++;
        foreach (var n in Inventory.NoUse!.OrderBy(n => n)) GD.Print($"useaudit \"{(all.FirstOrDefault(t => t.TempName == n)?.Name ?? n)}\" ({n}): {(AnnexItemLooks.Has(n) ? "described" : "NO TEXT")}");
        GD.Print($"useaudit: {all.Count} kinds of item, {Inventory.NoUse!.Count} with no use, {Inventory.NoUse.Count(n => !AnnexItemLooks.Has(n))} of them with no text");
    }
}
