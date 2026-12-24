// Os consoles que o Covil conhece: qual emulador abre, onde estão as capas e que arquivos são jogos.
namespace Covil.Classicos;

sealed record Console(string Chave, string Nome, string Curto, string Emu, string Nucleo, string Capas, string Ext, string Bios = "", params string[] Outros)
{
    // Bios: "" = não precisa; "falta" = sem ela não abre
    public static readonly Console[] Todos =
    {
        new("ps2", "PlayStation 2", "PS2", "pcsx2", "", "Sony_-_PlayStation_2", "iso chd cso gz bin cue", "falta", "playstation2", "sonyplaystation2"),
        new("psx", "PlayStation", "PS1", "retroarch", "pcsx_rearmed", "Sony_-_PlayStation", "chd cue pbp m3u iso", "", "ps1", "playstation1", "sonyplaystation"),
        new("psp", "PSP", "PSP", "ppsspp", "", "Sony_-_PlayStation_Portable", "iso cso chd pbp", "", "playstationportable", "sonypsp"),
        new("ps3", "PlayStation 3", "PS3", "rpcs3", "", "Sony_-_PlayStation_3", "iso", "falta", "playstation3", "sonyplaystation3"),
        new("ps4", "PlayStation 4", "PS4", "shadps4", "", "", "", "", "playstation4", "sonyplaystation4"),
        new("gc", "GameCube", "GameCube", "dolphin", "", "Nintendo_-_GameCube", "iso gcm rvz ciso gcz", "", "gamecube", "ngc", "nintendogamecube"),
        new("wii", "Wii", "Wii", "dolphin", "", "Nintendo_-_Wii", "iso rvz wbfs ciso gcz wad", "", "nintendowii"),
        new("n64", "Nintendo 64", "N64", "retroarch", "mupen64plus_next", "Nintendo_-_Nintendo_64", "z64 n64 v64 zip", "", "nintendo64"),
        new("nds", "Nintendo DS", "DS", "retroarch", "melonds", "Nintendo_-_Nintendo_DS", "nds zip", "", "ds", "nintendods"),
        new("gba", "Game Boy Advance", "GBA", "retroarch", "mgba", "Nintendo_-_Game_Boy_Advance", "gba zip", "", "gameboyadvance"),
        new("gbc", "Game Boy Color", "GBC", "retroarch", "gambatte", "Nintendo_-_Game_Boy_Color", "gbc zip", "", "gameboycolor"),
        new("gb", "Game Boy", "Game Boy", "retroarch", "gambatte", "Nintendo_-_Game_Boy", "gb zip", "", "gameboy"),
        new("snes", "Super Nintendo", "SNES", "retroarch", "snes9x", "Nintendo_-_Super_Nintendo_Entertainment_System", "sfc smc zip", "", "supernintendo", "superfamicom", "sfc"),
        new("nes", "Nintendinho", "NES", "retroarch", "fceumm", "Nintendo_-_Nintendo_Entertainment_System", "nes zip", "", "nintendo", "famicom", "nintendinho"),
        new("genesis", "Mega Drive", "Mega Drive", "retroarch", "genesis_plus_gx", "Sega_-_Mega_Drive_-_Genesis", "md gen bin smd zip", "", "megadrive", "segamegadrive", "segagenesis", "md"),
        new("mastersystem", "Master System", "Master System", "retroarch", "genesis_plus_gx", "Sega_-_Master_System_-_Mark_III", "sms zip", "", "sms", "segamastersystem"),
        new("gamegear", "Game Gear", "Game Gear", "retroarch", "genesis_plus_gx", "Sega_-_Game_Gear", "gg zip", "", "gg", "segagamegear"),
        new("dreamcast", "Dreamcast", "Dreamcast", "retroarch", "flycast", "Sega_-_Dreamcast", "chd gdi cdi", "", "dc", "segadreamcast"),
        new("saturn", "Saturn", "Saturn", "retroarch", "mednafen_saturn", "Sega_-_Saturn", "chd cue", "falta", "segasaturn"),
        new("pce", "PC Engine", "PC Engine", "retroarch", "mednafen_pce_fast", "NEC_-_PC_Engine_-_TurboGrafx_16", "pce chd cue zip", "", "pcengine", "turbografx16", "tg16"),
        new("ngp", "Neo Geo Pocket", "Neo Geo Pocket", "retroarch", "mednafen_ngp", "SNK_-_Neo_Geo_Pocket", "ngp ngc zip", "", "neogeopocket"),
        new("atari2600", "Atari 2600", "Atari", "retroarch", "stella", "Atari_-_2600", "a26 bin zip", "", "atari"),
        new("arcade", "Arcade", "Arcade", "retroarch", "fbneo", "FBNeo_-_Arcade_Games", "zip 7z", "", "fbneo", "mame", "neogeo"),
    };
    static string Simples(string s) => string.Concat(s.Where(char.IsLetterOrDigit)).ToLowerInvariant();
    public bool EstaPasta(string nome) { string n = Simples(nome); return n == Chave || n == Simples(Nome) || Outros.Contains(n); }
    public static Console De(string chave) => Todos.FirstOrDefault(c => c.Chave == chave);
    public HashSet<string> Extensoes => Ext.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(e => "." + e).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
