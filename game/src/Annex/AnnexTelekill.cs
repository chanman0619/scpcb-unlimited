using System;
using System.Linq;
using System.Text;
using Godot;
using ScpcbD.Core;
using ScpcbD.Player;

namespace ScpcbD.Annex;

/// <summary>
/// SCP-148 "Telekill" (Lt Masipag, rewritten by Akumeoy): the Metal Panel and the ingot of Containment Breach. User-approved changes
/// 2026-12-22. Carrying a piece weakens what works on the mind (SCP-035, 053, 061, 078, 146), two pieces more. Carried for minutes on end
/// it takes words away: what people say turns to noise, and nobody can be talked to until it has been put down.
/// </summary>
public static class Telekill
{
    const float DullAt = 240, Full = 420;   // seconds carried: speech starts to go, and has gone

    /// <summary>Waits with SCP-146 to 155 until the user has tested the batch: before that only the test wing has it.</summary>
    public static readonly bool On = !Annex.NotInMap.Contains("146") || CmdArgs.All.Any(a => a.StartsWith("--annex"));
    public static int Pieces(PlayerController? p) => !On ? 0 : p?.Inv?.Slots.Count(s => s?.Data.TempName is "scp148" or "scp148ingot") ?? 0;
    /// <summary>What's left of a mind effect on this player: all of it, a third with a piece carried, a tenth with two.</summary>
    public static float Left(PlayerController? p) => Pieces(p) switch { 0 => 1f, 1 => 0.35f, _ => 0.1f };
    public static float Dull(PlayerController? p) => p == null ? 0 : Mathf.Clamp((p.TelekillT - DullAt) / (Full - DullAt), 0, 1);
    public static bool Mute(PlayerController? p) => p != null && p.TelekillT >= DullAt;

    public static void Tick(PlayerController p, float ft)
    {
        float dt = ft / 70f, was = p.TelekillT; int n = Pieces(p);
        p.TelekillT = n > 0 ? Mathf.Min(Full + 60, was + dt * (n > 1 ? 1.5f : 1)) : Mathf.Max(0, was - dt * 9);
        if (was < DullAt && p.TelekillT >= DullAt) Messages.Show("Your head has been very quiet for some time. You try to think of the word for the thing in your pocket.", 70 * 6);
        else if (was >= DullAt && p.TelekillT < DullAt) Messages.Show("Words come back, a few at a time. Metal. It was metal.", 70 * 5);
    }

    /// <summary>Somebody's words as they arrive: names and quotation marks, and between them more and more that isn't language.</summary>
    public static string Hear(PlayerController? p, string text)
    {
        float d = Dull(p); if (p == null || p.TelekillT < DullAt || text.Count(c => c == '"') < 2) return text;
        var o = new StringBuilder(); bool said = false; int i = 0; const string v = "aeiou", c0 = "bdgklmnrstvw";
        while (i < text.Length)
        {
            char ch = text[i]; if (ch == '"') { said = !said; o.Append(ch); i++; continue; } if (!said || !char.IsLetter(ch)) { o.Append(ch); i++; continue; }
            int j = i; uint h = 2166136261; while (j < text.Length && (char.IsLetter(text[j]) || text[j] == '\'')) { h = (h ^ text[j]) * 16777619; j++; }
            if (h % 100 >= 45 + d * 55) o.Append(text, i, j - i); else for (int k = i; k < j; k++) { h = h * 1103515245 + 12345; char g = (k - i) % 2 == (int)(h >> 28) % 2 ? v[(int)(h >> 16) % 5] : c0[(int)(h >> 16) % 12]; o.Append(char.IsUpper(text[k]) ? char.ToUpper(g) : g); }
            i = j;
        }
        return o.ToString();
    }
}
