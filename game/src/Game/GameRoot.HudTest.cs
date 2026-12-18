using System.Linq;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.Game;

/// <summary>--hudtest[=sort]: afflicts the player with a spread of debuffs and opens the inventory at
/// frame 120 (sorting it at 130 with =sort) for a --screenshot of the debuff row and the SORT button.</summary>
public partial class GameRoot
{
    void HudTest()
    {
        var arg = CmdArgs.All.FirstOrDefault(a => a == "--hudtest" || a.StartsWith("--hudtest="));
        if (arg == null) return;
        if (arg == "--hudtest=bio")
        {
            // four biohazards building at different speeds: 008 slowest, 020 fastest (the colour layers)
            if (_frames == 100)
            {
                long f0 = _frames;
                float T() => (_frames - f0) / 70f;
                ScpcbD.Annex.AnnexEffects.Contagions.Add(new("016", ScpcbD.Annex.AnnexEffects.Colour016, () => 0.3f, () => 0.15f + T() * 0.02f));
                ScpcbD.Annex.AnnexEffects.Contagions.Add(new("020", ScpcbD.Annex.AnnexEffects.Colour020, () => 0.3f, () => 0.2f + T() * 0.06f));
                ScpcbD.Annex.AnnexEffects.Contagions.Add(new("047", ScpcbD.Annex.AnnexEffects.Colour047, () => 0.3f, () => 0.1f + T() * 0.01f));
            }
            if (_frames >= 100) _player.Infect = 30 + (_frames - 100) / 70f * 0.5f;
            return;
        }
        if (_frames >= 110)
        {
            _player.Injuries = 1.6f; _player.Bloodloss = 30; _player.Infect = 12; _player.EyeIrritation = 5; _player.Deaf = true;
            Drinks.BlurTimer = 500; _player.Scp1025State[0] = 1;
        }
        if (_frames == 120 && !_inventory.InvOpen) _inventory.ToggleInventory();
        if (_frames == 130 && arg.EndsWith("=sort")) _inventory.SortSlots();
    }
}
