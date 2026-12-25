using System.Collections.Generic;
using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.World.Npcs;

/// <summary>
/// SCP-038's copy of D-9341 (user 2026-12-24: "a copied d-9341 should be able to save and reload as well as have most player
/// abilities"). On top of a Class-D's brain (doors, keycards, guns, sprinting, blinking) it carries ten things, hands them
/// over and takes them, picks up what it's told to, dresses its own wounds and crouches with the player. It always agrees to
/// come along. Its own saving and reloading is SCP-038's (Scp038.Copy.cs).
/// </summary>
public partial class NpcHuman
{
    /// <summary>Grown from the player: D-9341 all over again (saved with the rest of it).</summary>
    public bool CopyOfPlayer;
    /// <summary>"Save here.", from its orders.</summary>
    public System.Action? CopySaves;

    /// <summary>Who speaks in its dialogs.</summary>
    string Speaker => CopyOfPlayer ? DisplayName : "Class-D";
    float _dressT;

    /// <summary>Each think, before it decides anything: its card, its wounds, its posture.</summary>
    void CopyThink()
    {
        KeyLevel = System.Math.Max(KeyLevel, BestCard(Pack));
        Crouching = InParty && !PartyWait && _goal == Goal.Party && Player.Crouch && P.DistanceTo(PlayerPos) < 10;
        // a first aid kit, once nothing is after it
        if (Health >= 60 || _hasThreat || _goal is Goal.Fight or Goal.Shoot or Goal.Flee) { _dressT = 0; return; }
        if (Pack.Find(i => IsInstanceValid(i) && Inventory.IsMedkit(i)) is not { } kit) { _dressT = 0; return; }
        if ((_dressT += 10) < 70 * 3) return;
        _dressT = 0;
        Pack.Remove(kit); Facility.RemoveItem(kit);
        Health = MaxHealth;
        Sfx.Play3D(this, "SFX\\Interact\\PickItem2.ogg", 6);
        if (P.DistanceTo(PlayerPos) < 5) Messages.Show($"{DisplayName} bandages the wounds and takes a painkiller.", 70 * 4);
    }

    /// <summary>In the party and sent to pick something up: until it has it.</summary>
    bool CopyFetching() => _goal == Goal.Fetch && _fetch != null && IsInstanceValid(_fetch) && !_fetch.Data.Picked && _route.Count > 0;

    void CopyOrders(ScpcbD.Annex.AnnexUi ui)
    {
        var opts = new List<(string text, System.Action act)>
        {
            (PartyWait ? "Come with me." : "Wait here.", () => { PartyWait = !PartyWait; Messages.Show(PartyWait ? $"{Speaker}: \"I'll hold here.\"" : $"{Speaker}: \"Right behind you.\"", 70 * 3); SetGoal(Goal.Party); }),
            ("Pick up what I'm looking at.", CopyFetch),
            ("Take this...", () => CopyGive(ui)),
        };
        if (Pack.Count > 0) opts.Add(("Give me something you carry...", () => CopyTake(ui)));
        if (CopySaves != null) opts.Add(("Remember this place. (Save)", CopySaves));
        opts.Add(("Go your own way.", () => LeaveParty($"{Speaker}: \"Suit yourself. Good luck.\"")));
        opts.Add(("Never mind.", () => { }));
        string carrying = Pack.Count == 0 ? "nothing" : string.Join(", ", Pack.Where(IsInstanceValid).Select(i => i.Data.Name));
        ui.ShowDialog("", $"{Speaker}: \"{(PartyWait ? "Ready when you are." : "What would I do? ...What would you do?")}\"\nCarrying: {carrying}.", opts.Select(o => o.text).ToArray(), i =>
        {
            if (i >= 0 && i < opts.Count && IsInstanceValid(this) && !IsDead) opts[i].act();
        });
    }

    /// <summary>The item nearest the crosshair, within 12 m and in sight.</summary>
    void CopyFetch()
    {
        if ((Players.Focus ?? Player) is not { } pc) return;
        if (Pack.Count >= Inventory.MaxItemAmount) { Messages.Show($"{Speaker}: \"My pockets are full.\"", 70 * 3); return; }
        var eye = pc.Camera.GlobalPosition; var fwd = -pc.Camera.GlobalBasis.Z;
        ItemNode? best = null; float bestDot = 0.94f;
        foreach (var it in Facility.Items)
        {
            if (!IsInstanceValid(it) || it.Data.Picked || !it.Visible) continue;
            var to = it.GlobalPosition - eye; float d = to.Length();
            if (d > 12 || d < 0.05f || to.Dot(fwd) / d < bestDot || !LineOfSight(eye, it.GlobalPosition + Vector3.Up * 0.12f)) continue;
            bestDot = to.Dot(fwd) / d; best = it;
        }
        if (best == null) { Messages.Show($"{Speaker}: \"Pick up what?\"", 70 * 3); return; }
        SetGoal(Goal.Fetch); _fetch = best; _routeGoal = best.GlobalPosition; PartyWait = false;
        if (!PlanTo(best.GlobalPosition)) { _route.Clear(); _route.Add(best.GlobalPosition); }
        Messages.Show($"{Speaker}: \"The {best.Data.Name}? Got it.\"", 70 * 3);
    }

    /// <summary>Test: sent to pick this up.</summary>
    public void TestFetch(ItemNode it) { SetGoal(Goal.Fetch); _fetch = it; _routeGoal = it.GlobalPosition; if (!PlanTo(it.GlobalPosition)) { _route.Clear(); _route.Add(it.GlobalPosition); } }

    void CopyGive(ScpcbD.Annex.AnnexUi ui)
    {
        if ((Players.Focus ?? Player)?.Inv is not { } inv) return;
        var have = inv.Slots.Where(s => s != null && s.Data.TempName != "scp010remote").Select(s => s!).ToList();
        if (have.Count == 0) { Messages.Show("You have nothing to give.", 70 * 3); return; }
        CopyPick(ui, "Hand over:", have, 0, it =>
        {
            if (!inv.Slots.Contains(it)) return;
            if (Pack.Count >= Inventory.MaxItemAmount) { Messages.Show($"{Speaker}: \"My pockets are full.\"", 70 * 3); return; }
            if (inv.SelectedItem == it) inv.SelectedItem = null;
            inv.DropItem(it);   // out of your slots, and off you if worn
            Stash(it);
            KeyLevel = System.Math.Max(KeyLevel, CardLevel(it.Data.TempName));
            _knownShut.Clear();
            Messages.Show($"You hand over the {it.Data.Name}. They pocket it exactly the way you would.", 70 * 4);
        });
    }

    void CopyTake(ScpcbD.Annex.AnnexUi ui)
    {
        if ((Players.Focus ?? Player)?.Inv is not { } inv) return;
        CopyPick(ui, "Take:", Pack.Where(IsInstanceValid).ToList(), 0, it =>
        {
            if (!Pack.Contains(it)) return;
            if (inv.FreeSlot() < 0) { Messages.Show("You cannot carry any more items.", 70 * 3); return; }
            Pack.Remove(it);
            if (Carried == it.Data.TempName) Carried = null;
            it.Data.Picked = false;
            inv.PickItem(it);
            KeyLevel = BestCard(Pack);
        });
    }

    /// <summary>Eight at a time, with the rest behind "More...".</summary>
    void CopyPick(ScpcbD.Annex.AnnexUi ui, string title, List<ItemNode> items, int from, System.Action<ItemNode> then)
    {
        var page = items.Skip(from).Take(8).ToList();
        var text = page.Select(i => i.Data.Name).ToList();
        if (from + 8 < items.Count) text.Add("More...");
        ui.ShowDialog("", title, text.ToArray(), i =>
        {
            if (!IsInstanceValid(this) || IsDead || i < 0) return;
            if (i < page.Count) then(page[i]);
            else if (from + 8 < items.Count) CopyPick(ui, title, items, from + 8, then);
        });
    }

    /// <summary>Nothing after it, on its feet and in the facility proper: a place it could be put back in.</summary>
    public bool CopyCalm => State != 99 && !Down && !Vanished && PdState <= 0 && !_hasThreat && Health > 40 && IsOnFloor() && base.Visible && _goal is not (Goal.Fight or Goal.Shoot or Goal.Flee or Goal.Counter or Goal.Surrender);

    /// <summary>Back on its feet after dying (its fields already put back by NpcSaves.PersonIn).</summary>
    public void BackOnFeet()
    {
        IsDead = false; KnockedOut = 0; Vanished = false; Surrendered = false; base.Visible = true; Fear = 0;
        _hasThreat = false; _targetNpc = null; _targetPlayer = false; _fetch = null; _lootBody = null; _leader = null;
        _route.Clear(); _stuckTimer = 0; _goal = Goal.Idle; _goalTimer = 0; _thinkTimer = 0; _pooled = false; _deadFor = 0; _sink = -1; Velocity = Vector3.Zero; DropSpeed = 0;
        ShowLid();
    }
}
