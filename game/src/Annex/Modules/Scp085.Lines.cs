using System.Collections.Generic;
using Godot;

namespace ScpcbD.Annex;

/// <summary>
/// Cassy writes something of her own on every paper (user 2026-12-17: "scp-085 should have a unique message/drawing of
/// the scp written on every document in the game"): on an SCP's document her own line about it and a pencil sketch of
/// it in the margin (sketch085_NNN.png, tools/annex_assets/sketch085.py); on any other paper a remark of her own, never
/// the same one twice, and one of her doodles.
/// </summary>
public sealed partial class Scp085
{
    /// <summary>Her line on each SCP's document, in her own words (the CB SCPs she knows are in CbWarnings).</summary>
    static readonly Dictionary<string, string> Lines = new()
    {
        ["002"] = "the room is ALIVE. it wants to keep you as furniture!!",
        ["003"] = "a computer made of meat?? gross. don't touch the warm bit",
        ["004"] = "only the right key in the right order. the wrong ones are BAD",
        ["005"] = "this key opens EVERY door. can i have it for my car?",
        ["006"] = "magic spring water that makes you better! just a little sip",
        ["007"] = "there's a whole tiny world in his tummy. it has clouds!",
        ["009"] = "red ice melts when it's cold and freezes when it's hot. DON'T drink it",
        ["010"] = "the collars make people do what the remote says. that's mean",
        ["011"] = "the statue soldier gets down at night to shoot pigeons lol",
        ["013"] = "the blue lady cigarettes make you dream about a lady. no smoking!!",
        ["014"] = "a man made of concrete. he's slow but don't get squished",
        ["015"] = "the pipes grow and grow. don't get lost in them",
        ["016"] = "tiny germs that can THINK. wear the yellow suit!!",
        ["017"] = "keep the lights ON. it eats you in the dark",
        ["018"] = "the bouncy ball gets FASTER every bounce. don't throw it!!",
        ["019"] = "monsters climb out of the big pot. don't look in",
        ["020"] = "mold you can't see. if you start coughing, get out",
        ["021"] = "a dragon tattoo that moves around... and eats other tattoos",
        ["022"] = "the morgue... don't fall asleep in there. EVER",
        ["023"] = "the black dog. don't let its shadow touch you",
        ["024"] = "a game show where losing is really really bad. don't play",
        ["025"] = "clothes in the wardrobe fall to bits. don't hang yours up",
        ["026"] = "detention that never ends. don't go in the classroom",
        ["027"] = "rats and flies come out of NOWHERE around him. ew ew ew",
        ["028"] = "you learn something you didn't know! i want a turn",
        ["030"] = "a tiny man in a jar. he knows stuff but he tells fibs",
        ["031"] = "you'll think it's the person you love most. it's NOT",
        ["032"] = "the bride. stay away from her, really really",
        ["033"] = "a number between the numbers. it scares me. it makes me go away",
        ["034"] = "the black knife wants blood. don't pick it up!!",
        ["037"] = "a tiny star!! super hot and super heavy. sunglasses!",
        ["038"] = "the tree makes copies of anything you touch to it. can it grow a mustang??",
        ["039"] = "monkeys with long noses... the noses go INSIDE your head",
        ["040"] = "a girl who can make new animals. i think she's lonely too",
        ["041"] = "everyone can hear what he's thinking! i'd hate that",
        ["042"] = "a horse that used to have wings :( be nice to her",
        ["043"] = "a beetle that sings beatles songs!! play it some music",
        ["044"] = "a big old cannon. NOT a toy",
        ["046"] = "a holly bush that eats people... at christmas!!",
        ["047"] = "germs that make kids sick and grown-ups weird. yellow suit!",
        ["048"] = "this number is cursed. don't even say it out loud",
        ["051"] = "a doll that has babies, and they crawl around. creepy",
        ["052"] = "the train goes back in time. you might not come back",
        ["053"] = "she's a little girl like me. if you get angry near her you go crazy. be calm",
        ["054"] = "a water lady. she's nice. don't make her sad",
        ["055"] = "i wrote something here but i can't remember what. ???",
        ["056"] = "it's always the most beautiful one... and it gets JEALOUS",
        ["057"] = "something in a stone room. nobody wrote down what it looks like...",
        ["058"] = "a heart with tentacles that says horrible things. RUN",
        ["059"] = "glowing rocks that make the room sick. wear the yellow suit",
        ["060"] = "a skeleton with fire writing on it. don't read the writing!!",
        ["061"] = "a noise you can't hear that makes you do things. cover your ears",
        ["062"] = "a computer that asks other worlds the answers. it's a bit broken",
        ["063"] = "the world's best toothbrush. it cleans ANYTHING away. even people",
        ["064"] = "bricks that build more bricks. it keeps growing!!",
        ["065"] = "it makes goo and plants grow everywhere. so gooey!!",
        ["067"] = "a pen that draws by itself!! like me!! it draws dead people though",
        ["068"] = "a man made of wire that takes kids away. don't leave kids alone",
        ["069"] = "he comes back to life every single time... poor guy",
        ["070"] = "a man with iron wings. he wants to fly but he can't :(",
        ["072"] = "something at the foot of the bed pulls your feet. keep them IN",
        ["073"] = "his name is cain. plants die near him but he's really polite",
        ["074"] = "a little bug that's in lots of times at once. it's so slow",
        ["075"] = "a snail with ACID slime. don't touch the trail!!",
        ["076"] = "able wakes up and fights EVERYONE. stay far far away",
        ["077"] = "the skull makes everything rot. even you. don't get close",
        ["078"] = "you feel really sorry about things you never did. it's not your fault!!",
        ["080"] = "a shadow that comes when you're sleepy. stay AWAKE",
        ["081"] = "a sickness that makes people burn up. wash your hands!!",
        ["082"] = "fernand is a big king. he's friendly but he EATS PEOPLE",
        ["084"] = "a radio tower in a town that isn't there. don't listen too long",
        ["085"] = "that's ME!!!! hi :D",
        ["086"] = "the administrator gives everyone orders. who's the boss of the boss?",
        ["087"] = "the stairs go down forever. something's down there with the light",
        ["088"] = "the lizard king wants to be king of everything. don't bow!",
        ["090"] = "don't solve the cube. every time someone does, something bad happens",
        ["105"] = "iris takes pictures and reaches through them! i like her",
        ["914"] = "the clock machine makes things better or worse. 'very fine' is scary",
    };

    /// <summary>Remarks for papers about no SCP: by what the paper is, then one of these, never repeated.</summary>
    static readonly (string key, string line)[] ByKind =
    {
        ("Burnt", "it smells like burning. i HATE fire"), ("Scorched", "the edges are all crispy... i stay away from the black bits"),
        ("Leaflet", "the orange people get the worst jobs :("), ("Orientation", "orientation = being told what to do on your first day"),
        ("Scheme", "a map!! i drew a star where i think you are"), ("Map", "a map!! i drew a star where i think you are"),
        ("Daniel", "daniel sounds sad. i hope he's ok"), ("Mobile Task Forces", "the soldiers have such funny names"),
        ("Security Clearance", "i'm level 2!! what level are you?"), ("Object Classes", "safe, euclid, keter. it's like a game"),
        ("Drawing", "someone else drew this! it's good. mine are better :P"), ("Journal", "a diary! we shouldn't read it... ok just one bit"),
        ("Sticky", "the tiniest paper!! it's cozy in here"), ("Log", "logs are boring. i drew you something instead"),
        ("Incident", "an incident is when something goes WRONG"), ("Recall", "they want everybody to come back. i hope they do"),
        ("Hearing", "somebody got in trouble. i'm never in trouble"), ("Nuclear", "BOOM?? no no no. put this one down"),
        ("Modular", "so many rooms!! how big IS this place"), ("Notification", "a very serious paper. i made it less serious"),
        ("Allok", "dr. allok has really neat handwriting"), ("Dr. L", "dr. L seems scared. i'd be scared too"), ("Dr L", "dr. L writes so fast i can't read it"),
        ("Strange", "this one gives me the creeps"), ("Mysterious", "a mystery!! i love mysteries"), ("Blood", "that's not paint... is it?"),
    };
    static readonly string[] Pool =
    {
        "i drew you a sun because it's so dark down here", "this paper is boring but it's warm in here", "can you take me somewhere with windows?",
        "i counted all the words. there are a LOT", "i'm practising my letters on the back", "do you have any coloured pencils?",
        "i like this paper, it's thick and soft", "somebody spilled coffee on this one. it smells nice", "i hid a drawing in the corner. find it!",
        "you're my favourite person in the whole building", "this one has big words. i looked them all up", "i wish i had a dog. i drew one",
        "someone wrote a phone number here once. it's rubbed out", "i'm saving this paper for later", "this is the best paper so far!!",
        "the lines on this one are perfect for hopscotch", "i read this one twice. nope, still boring", "i'm going to draw a car. a red one",
        "it's quiet on this page. i like it", "you read so fast!! slow down", "i'm drawing a house for us. with a garden",
        "the ink tastes like pennies. don't ask how i know", "someone signed this one. their name's all loopy", "i made the full stops into little faces",
        "it's so dusty in this one. achoo!", "this paper was folded so many times. ouch", "i drew a moon on the back for night time",
        "nobody's read this in ages. hi paper!", "i bet whoever wrote this was hungry", "you're doing great. really!",
    };
    static readonly string[] Doodles = { "doodle085_0.png", "doodle085_1.png", "doodle085_2.png", "doodle085_3.png", "doodle085_4.png", "doodle085_5.png", "doodle085_6.png", "doodle085_7.png" };

    /// <summary>A hash that is the same every run (string.GetHashCode isn't).</summary>
    static uint Hash(string s) { uint h = 2166136261; foreach (char ch in s) h = (h ^ ch) * 16777619; return h; }

    readonly Dictionary<string, string> _remark = new();
    readonly HashSet<string> _usedRemarks = new();
    static readonly Dictionary<string, Texture2D?> _sketch = new();

    /// <summary>Her own remark on a paper about no SCP: what kind of paper it is, else one from her pool not yet used
    /// (until she's used them all).</summary>
    string RemarkFor(string name)
    {
        if (_remark.TryGetValue(name, out var have)) return have;
        foreach (var (key, line) in ByKind)
            if (name.Contains(key, System.StringComparison.OrdinalIgnoreCase) && _usedRemarks.Add(line)) return _remark[name] = line;
        int start = (int)(Hash(name) % (uint)Pool.Length);
        for (int k = 0; k < Pool.Length; k++)
        {
            var l = Pool[(start + k) % Pool.Length];
            if (_usedRemarks.Add(l)) return _remark[name] = l;
        }
        return _remark[name] = Pool[start];
    }

    /// <summary>Her sketch of the SCP a paper is about, else one of her doodles (the same one each time for that paper).</summary>
    static Texture2D? SketchFor(string name)
    {
        if (_sketch.TryGetValue(name, out var t)) return t;
        string file = NumRe.Match(name) is { Success: true } m && System.IO.File.Exists(AnnexMesh.AssetPath($"sketch085_{m.Groups[1].Value}.png"))
            ? $"sketch085_{m.Groups[1].Value}.png"
            : Doodles[(int)(Hash(name) % (uint)Doodles.Length)];
        return _sketch[name] = ScpcbD.World.TextureCache.Load(AnnexMesh.AssetPath(file));
    }
}
