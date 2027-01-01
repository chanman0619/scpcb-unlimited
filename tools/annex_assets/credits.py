"""The game's credits (user 2026-12-18: "port over the credits and add to them the authors of the wikidot articles for
the new and old scps"): CB's Credits.txt as it is, with every annex SCP's article added to its "based on the works of
the SCP Foundation community" list in number order, in CB's own two-line form. Authors are as the articles' licensing
boxes credit them (wikidot, checked 2026-12-18 for the ones the module notes didn't name).
Output: game/assets/credits.txt (read by Game/CreditsScreen.cs)."""
import os, re
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "..", "reference", "scpcb-src", "Credits.txt")
OUT = os.path.join(HERE, "..", "..", "game", "assets", "credits.txt")

U = None   # author unknown
# number, article title, original author(s) (None = unknown), rewrites
A = [
("002", "The Living Room", U, []),
("003", "Biological Motherboard", "Xian", ["thedeadlymoose"]),
("004", "The 12 Rusted Keys and the Door", "deusprogrammer", []),
("005", "Skeleton Key", U, []),
("006", "Fountain of Youth", U, ["Epic Phail Spy", "Proxtown"]),
("007", "Abdominal Planet", U, []),
("009", "Red Ice", "Chameleon X", []),
("010", "Collars of Control", "Le Blue Dude", []),
("011", "Sentient Civil War Memorial Statue", "Proxtown", []),
("013", "Blue Lady Cigarettes", "Dexanote", []),
("014", "The Concrete Man", "Whitewings", []),
("015", "Pipe Nightmare", "Dr Gears", []),
("016", "Sentient Microorganism", "Dr Clef", []),
("017", "Shadow Person", "Sam Swicegood", []),
("018", "Super Ball", "Epic Phail Spy", []),
("019", "The Monster Pot", "Sophia Light", []),
("020", "Unseen Mold", "Aelanna", []),
("021", "Tattoo Dragon", "HK-016", []),
("022", "The Morgue", "DrSevere", []),
("023", "Black Shuck", "Pig_catapult", []),
("024", "Game Show of Death", "SpoonOfEvil", []),
("025", "Broken Wardrobe", "thattallfellow", []),
("026", "Afterschool Retention", "DrEverettMann", []),
("027", "The Vermin God", "Quikngruvn", []),
("028", "Knowledge", "Dr Gears", []),
("030", "The Homunculus", "Ariel", []),
("031", "What is Love?", "Anonymous", ["DrClef"]),
("032", "Brothers' Bride", "Dmatix", []),
("033", "The Missing Number", "Mulciber", []),
("034", "Obsidian Ritual Knife", "SpoonOfEvil", []),
("037", "Dwarf Star", "Dr. Klein", ["SimpleCadence"]),
("038", "The Everything Tree", U, []),
("039", "Proboscis Monkeys", "Anonymous and Wilt", ["Kothardarastrix"]),
("040", "Evolution's Child", "Kain Pathos Crow", ["Djoric"]),
("041", "Thought-Broadcasting Patient", "FritzWillie", []),
("042", "A Formerly Winged Horse", U, ["Skali Sharpnose"]),
("043", "The Beatle", U, []),
("044", "World War II Era Molecular-Fission Cannon", "FritzWillie", []),
("046", "\"Predatory\" Holly Bush", "Eskobar", []),
("047", "Microbial Mutagen", "Erku", []),
("048", "The Cursed SCP Number", "DrClef", []),
("051", "Japanese Obstetrical Model", "mari_who", []),
("052", "Time-Traveling Train", "eric_h", []),
("053", "Young Girl", "Dr Gears", []),
("054", "Water Nymph", U, ["SimpleCadence"]),
("055", "[unknown]", "qntm and CptBellman", []),
("056", "A Beautiful Person", U, []),
("057", "The Daily Grind", "HLewis and NWalston", []),
("058", "Heart of Darkness", U, []),
("059", "Radioactive Mineral", "HK-016", ["eric_h"]),
("060", "Infernal Occult Skeleton", "Dexanote", []),
("061", "Auditory Mind Control", "FritzWillie", []),
("062", "\"Quantum\" Computer", U, ["Aelanna"]),
("063", "\"The World's Best TothBrush\"", "Kain Pathos Crow", []),
("064", "Flawed von Neumann Structure", "HK-016", []),
("065", "Destroyed Organic Catalyst", "Aelanna", []),
("067", "The Artist's Pen", "FritzWillie", []),
("068", "The Wire Figure", "Dr Wacey", []),
("069", "Second Chance", "Aelanna", []),
("070", "Iron Wings", "Le Blue Dude", []),
("072", "The Foot of the Bed", "Kate McTiriss", []),
("073", "\"Cain\"", "Kain Pathos Crow", []),
("074", "Quantum Woodlouse", "Voct", []),
("075", "Corrosive Snail", U, ["Aelanna"]),
("076", "\"Able\"", "Kain Pathos Crow", ["DrClef"]),
("077", "Rot Skull", "Gabriel Jade", ["Voct"]),
("078", "Guilt", "Gnosis", []),
("080", "Dark Form", "Ryebox", []),
("081", "Spontaneous Combustion Virus", "Gilded Orchid", []),
("082", "\"Fernand\" the Cannibal", "FritzWillie", []),
("084", "Static Tower", "Dr Gears", []),
("085", "Hand-drawn: \"Cassy\"", "FritzWillie", []),
("086", "The Administrator", "Agent Angus Smith and Voct", []),
("087", "The Stairwell", "Zaeyde", []),
("088", "The Lizard King", "Sorts", []),
("090", "Apocorubik's Cube", "GXS", []),
("091", "Nostalgia", "TroyL", []),
("092", "\"The Best of The 5th Dimension\"", U, ["Quikngruvn", "Drewbear", "Voct"]),
("093", "Red Sea Object", U, ["NekoChris"]),
("094", "Miniature Event Horizon", U, ["Quikngruvn"]),
("095", "The Atomic Adventures of Ronnie Ray-Gun", "Wildt", []),
("097", "Old Fairgrounds", "Dexanote", []),
("098", "Bladed Crabs", "DrEverettMann", []),
("099", "The Portrait", "Zaeyde", ["Sorts"]),
("101", "Hungry Bag", "Jo Black", []),
("103", "The Never-Hungry Man", "Spade103", ["tunedtoadeadchannel", "fairydoctor", "BitOddInnit", "AstersQuill"]),
("104", "The Lonely Ball", "Dr Gears", []),
("105", "\"Iris\"", "thedeadlymoose, Dantensen and DrClef", []),
("107", "The Turtle Shell", "RichardJ28", []),
("109", "Infinite Canteen", "Proxtown", []),
("111", "Dragon-Snails(TM)", "Adam Henderson", []),
("113", "The Gender-Switcher", "kabu", ["Robin Sure", "thedeadlymoose"]),
("123", "Contained Miniature Black Hole", "sloppyjoes7", []),
("114", "Bringer of Conflict", None, ["bleggs"]),
("115", "Miniature Dump Truck", "SpoonOfEvil", []),
("116", "The Broken Boy", None, ["Deadcanons"]),
("117", "Complete Multitool", None, []),
("118", "Nuclear Protists", "Oksbad", []),
("119", "Timecrowave", "elrosth", []),
("120", "Teleporting Paddling Pool", None, []),
("121", "Concrete Cradle", "Wilt", []),
("122", "no more monst\u0258rs.", "Dr Kondraki", ["Anonymous", "Ecronak, Luxaiko and AnAnomalousWriter"]),
("124", "Fertile Soil", None, []),
("125", "Contagious Reflection", "Agent Circeus", []),
("126", "Invisible Friend", None, ["Aelanna"]),
("127", "The Living Gun", "Arcibi", []),
("128", "Kinetic Energy Entity", "HK-016", ["WrongJohnSilver"]),
("129", "Progressive Fungal Infection", "Quikngruvn", []),
("131", 'The "Eye Pods"', None, []),
("132", "Broken Desert", "Robert Sandler", []),
("133", "Instant Hole", None, ["Aelanna"]),
("134", "Star-Eyed Child", None, ["Skali Sharpnose", "Voct"]),
("135", "Universal Carcinogen", "Pig_catapult", []),
("136", "Naked Doll", "kabu", []),
("137", "The Real Toy", "DrEverettMann and Arlecchino", []),
("138", "The Ever-Living Man", None, []),
("139", "All Eyes on Lucian", "Nagiros", []),
("140", "An Incomplete Chronicle", "AssertiveRoland", []),
("141", "Codex Damnatio", "AssertiveRoland", []),
("142", "One-Armed Bandit", "Lumancer", []),
("143", "The Bladewood Grove", "Kain Pathos Crow", []),
("144", "Tibetan Rope to Heaven", "FritzWillie", []),
("145", "Man-Absorbing Phone", "Cinder", []),
("146", "Bronze Head of Shame", "Skali Sharpnose", []),
("147", "Anachronistic Television", "Eberstrom", []),
("148", "The \"Telekill\" Alloy", "Lt Masipag", ["Akumeoy"]),
("149", "The Blood Flies", "Arlecchino", []),
("150", "Ship of Theseus", "The Raven, A Random Day and Decibelles", []),
("151", "The Painting", "Agent Thornsmith", []),
("152", "Book of Endings", "MalcolmMacLean", []),
("153", "Drain Worms", "Quikngruvn", []),
("154", "Offensive Bracelets", "Kain Pathos Crow", []),
("155", "Infinite Speed Computer", "Aelanna", []),
("156", "Reanimating Pomegranate", "Oresthin", []),
("157", "Mimetic Predator", "eric_h", []),
("158", "Soul Extractor", "Kain Pathos Crow", []),
("159", "The Perfect Lock", "regedit", []),
("160", "Predator Drone", "Aelanna", []),
("162", "Ball of Sharp", "Dr Gears", []),
("163", "An Old Castaway", "Flah", []),
("164", "Squid Tumors", "Sophia Light", []),
("165", "The Creeping, Hungry Sands of Tule", "FritzWillie", []),
("167", 'Infinite Labyrinth', "gscshoyru", []),
("168", 'Sentient Calculator', "A Fat Ghost", []),
("169", 'The Leviathan', "Unknown Author", []),
("170", 'A Tube of Superglue', "far2", []),
("171", 'Collective Brain Foam', "FritzWillie", []),
("172", 'The Gearman', "Dr Gears", []),
("174", "Ventriloquist's Dummy", "RichardJ28", []),
("175", 'Treasure Map', "gscshoyru", []),
("176", 'Observable Time Loop', "Aelanna", []),
("177", 'Checkmate', "Unknown Author, rewritten by Anonymous", []),
("178", '"3-D" Specs', "91stCataclysm", []),
("179", 'Sauelsuesor', "Dr Reach", []),
("180", 'Identity Thieving Hat', "FritzWillie", []),
("181", '"Lucky"', "cyrus013m", ["tunedtoadeadchannel"]),
("182", '"Rider"', "Yours Truly", ["Pair Of Ducks, Josef Kald, and Doctor Whiteface"]),
("183", '"Weaver"', "HK-016", []),
("184", 'The Architect', "Dr Gears", []),
("185", 'The Radio', "Dilzo", []),
("186", 'To End All Wars', "djkaktus, based on SCP-186 by Kalinin", []),
("187", 'Double Vision', "far2", []),
("188", 'The Craftsman', "snorlison", []),
("189", 'Hair-Imitating Parasite', "Leicontis", []),
("190", 'A Prize Toybox', "Raaxis", ["Drewbear"]),
("191", 'Cyborg Child', "DrClef and Sylocat", []),
("192", 'Flawless X-Ray Machine', "AL3_Alice", []),
("193", 'The Tissue Snail', "Lumancer", []),
("194", 'Thank You For Your Cooperation', "Calibold and CityToast", []),
("195", 'A "Medicinal Whiskey"', "tunedtoadeadchannel", []),
("196", 'Time Paradox', "InfiniteOracle", []),
("197", 'The Greenhouse', "Sorts", []),
("198", 'Cup of Joe', "Soulbane", []),
("199", 'Spy Ferns', "Photosynthetic and MisterFlames", ["notgull"]),
("200", 'Chrysalis', "underthered", []),
]

def entry(n, title, by, rw):
    head = f"\t\tSCP-{n} is based on \"SCP-{n} - {title}\""
    who = "author unknown" if by is None else f"by \"{by}\""
    for r in rw: who += f", rewritten by \"{r}\""
    return [head, who]

def num(line):
    m = re.match(r"\s*SCP-(\d+)", line)
    return int(m.group(1)) if m else None

lines = open(SRC, encoding="utf-8-sig").read().replace("\r", "").split("\n")
start = next(i for i, l in enumerate(lines) if l.startswith("*The game is based on"))
end = next(i for i, l in enumerate(lines) if l.startswith("/"))
# CB's list as (number or -1, [lines]) entries of two lines each, kept in its order; annex ones merged in by number
body = lines[start + 1:end]
cb = []
i = 0
while i < len(body):
    if not body[i].strip(): i += 1; continue
    blk = [body[i]] + ([body[i + 1]] if i + 1 < len(body) and not body[i + 1].startswith("\t") else [])
    cb.append((num(body[i]) if num(body[i]) is not None else -1, blk)); i += len(blk)
have = {n for n, _ in cb}
add = [(int(n), entry(n, t, b, r)) for n, t, b, r in A if int(n) not in have]
merged, ai = [], 0
add.sort()
for n, blk in cb:
    while n >= 0 and ai < len(add) and add[ai][0] < n: merged.append(add[ai]); ai += 1
    merged.append((n, blk))
merged += add[ai:]
out = lines[:start]
# this game: built on CB
out += ["*SCP - Containment Breach Unlimited", "\t\tBased on SCP - Containment Breach v1.3.11 by Undertow Games,", "\t\tand on the work of everyone credited below", ""]
out += [lines[start]]
for _, blk in merged: out += blk
out += ["\t\tSCP Foundation content is licensed under", "\t\tCreative Commons Attribution-ShareAlike 3.0", ""]
out += lines[end:]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
open(OUT, "w", encoding="utf-8").write("\n".join(out))
print(len(add), "annex SCPs added ->", os.path.abspath(OUT))
