// Emuladores: baixados do site oficial de cada um na primeira vez, numa cópia só do Covil, já com tela cheia, controle e
// pastas de save prontos. O Covil não traz jogo nem BIOS. Quem já tem um emulador pode mandar usar o dele (aí nada é mudado).
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpCompress.Archives.SevenZip;
using SharpCompress.Common;
using SharpCompress.Readers;

namespace Covil.Classicos;

static class Emuladores
{
    public static string Base => Path.Combine(Dados.Pasta, "classicos");
    static readonly Dictionary<string, (string Nome, string Exe)> lista = new() { ["pcsx2"] = ("PCSX2", "pcsx2-qt.exe"), ["retroarch"] = ("RetroArch", "retroarch.exe"), ["dolphin"] = ("Dolphin", "Dolphin.exe"), ["ppsspp"] = ("PPSSPP", "PPSSPPWindows64.exe"), ["rpcs3"] = ("RPCS3", "rpcs3.exe"), ["shadps4"] = ("shadPS4", "shadPS4.exe") };
    public static IEnumerable<string> Todos => lista.Keys;
    public static string Nome(string emu) => lista[emu].Nome;
    static readonly HttpClient http = Cliente();
    static HttpClient Cliente() { var h = new HttpClient { Timeout = Timeout.InfiniteTimeSpan }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Covil/" + Dados.Versao.Split('-')[0] + " (+https://github.com/Gabriel-Surdin/covil-versoes)"); return h; }

    public static readonly HashSet<string> Falhou = new(); // o site dele não deixou baixar: a pessoa pode apontar o programa
    public static string Site(string emu) => emu switch { "dolphin" => "https://dolphin-emu.org/download/", "ppsspp" => "https://www.ppsspp.org/download/", "retroarch" => "https://www.retroarch.com/?page=platforms", "pcsx2" => "https://pcsx2.net/downloads/", "rpcs3" => "https://rpcs3.net/download", _ => "https://shadps4.net/downloads/" };
    public static string Programa(string emu) => lista[emu].Exe;
    static string PastaNossa(string emu) => Path.Combine(Base, "emuladores", emu);
    static readonly Dictionary<string, string> achados = new();
    // O do Covil, já baixado ("" = ainda não)
    static string Nosso(string emu)
    {
        lock (achados) if (achados.TryGetValue(emu, out var g) && File.Exists(g)) return g; string d = PastaNossa(emu); if (!Directory.Exists(d) || File.Exists(Path.Combine(d, "incompleto"))) return "";
        string f = Directory.EnumerateFiles(d, lista[emu].Exe, SearchOption.AllDirectories).FirstOrDefault() ?? ""; if (f != "") lock (achados) achados[emu] = f; return f;
    }
    public static bool Meu(string emu) => Ajustes.Emulador(emu) is { Length: > 0 } m && File.Exists(m);
    public static string Exe(string emu) => Meu(emu) ? Ajustes.Emulador(emu) : Nosso(emu);
    public static string Pasta(string emu) => Exe(emu) is { Length: > 0 } e ? Path.GetDirectoryName(e) : PastaNossa(emu);

    // Um que a pessoa já tenha instalado, nos lugares de costume
    public static string NoPc(string emu)
    {
        string p(Environment.SpecialFolder f) => Environment.GetFolderPath(f); var raizes = new[] { p(Environment.SpecialFolder.ProgramFiles), p(Environment.SpecialFolder.ProgramFilesX86), Path.Combine(p(Environment.SpecialFolder.LocalApplicationData), "Programs"), p(Environment.SpecialFolder.ApplicationData), @"C:\", @"C:\Emuladores", @"D:\", @"D:\Emuladores" };
        var nomes = emu switch { "retroarch" => new[] { "RetroArch-Win64", "RetroArch" }, "dolphin" => new[] { "Dolphin", "Dolphin-x64", "Dolphin Emulator" }, _ => new[] { lista[emu].Nome } };
        foreach (var r in raizes) foreach (var n in nomes) try { string f = Path.Combine(r, n, lista[emu].Exe); if (File.Exists(f)) return f; } catch { }
        return "";
    }

    // ---- baixar ----
    public static async Task<string> Instalar(string emu, Action<string> diz, CancellationToken parar)
    {
        if (Exe(emu) is { Length: > 0 } ja) return ja; string nome = lista[emu].Nome; diz("Procurando o " + nome + "…"); string url, sha;
        try { (url, sha) = await Endereco(emu, parar); } catch (HttpRequestException e) { Dados.Log("emulador " + emu + ": " + e.Message); Falhou.Add(emu); throw new Exception("O site do " + nome + " não deixou baixar agora. Dá para baixar por lá: Ajustes, Clássicos"); } Dados.Log("emulador: baixando " + nome + " de " + new Uri(url).Host);
        string d = PastaNossa(emu), arq = Path.Combine(Base, emu + (url.EndsWith(".zip") ? ".zip" : ".7z")); Directory.CreateDirectory(d); string marca = Path.Combine(d, "incompleto"); File.WriteAllText(marca, "");
        try
        {
            await Baixar(url, arq, p => diz("Baixando o " + nome + ", " + p + "%"), parar);
            if (sha != "") { using var f = File.OpenRead(arq); if (Convert.ToHexString(await SHA256.HashDataAsync(f, parar)).ToLowerInvariant() != sha) throw new Exception("O " + nome + " chegou com defeito. Tente de novo"); }
            diz("Preparando o " + nome + "…"); await Task.Run(() => Extrair(arq, d, parar, p => diz("Preparando o " + nome + ", " + p + "%")), parar);
        }
        catch (HttpRequestException e) { Dados.Log("emulador " + emu + ": " + e.Message); throw new Exception("Não consegui baixar o " + nome + " agora"); }
        finally { try { File.Delete(arq); } catch { } }
        File.Delete(marca); Falhou.Remove(emu); string exe = Nosso(emu); if (exe == "") throw new Exception("O " + nome + " mudou e o Covil não achou o programa dele"); Dados.Log("emulador pronto: " + nome); return exe;
    }
    static async Task<string> Texto(string u, CancellationToken parar) { using var t = CancellationTokenSource.CreateLinkedTokenSource(parar); t.CancelAfter(TimeSpan.FromSeconds(40)); return await http.GetStringAsync(u, t.Token); }
    static async Task<(string, string)> Github(string repo, string nome, CancellationToken parar)
    {
        foreach (var n in JsonNode.Parse(await Texto("https://api.github.com/repos/" + repo + "/releases/latest", parar))?["assets"] as JsonArray ?? new())
            if (Regex.IsMatch((string)n["name"] ?? "", nome, RegexOptions.IgnoreCase) && ((string)n["browser_download_url"] ?? "").StartsWith("https://github.com/" + repo + "/", StringComparison.OrdinalIgnoreCase)) { string s = (string)n["digest"] ?? ""; return ((string)n["browser_download_url"], s.StartsWith("sha256:") ? s[7..].ToLowerInvariant() : ""); }
        throw new Exception("Não achei o download oficial do emulador");
    }
    static async Task<(string Url, string Sha)> Endereco(string emu, CancellationToken parar)
    {
        switch (emu)
        {
            case "pcsx2": return await Github("PCSX2/pcsx2", @"windows-x64-Qt\.7z$", parar);
            case "rpcs3": return await Github("RPCS3/rpcs3-binaries-win", @"win64.*\.7z$", parar);
            case "shadps4": return await Github("shadps4-emu/shadPS4", @"win64-(sdl|qt).*\.zip$", parar);
            case "ppsspp": { var m = Regex.Match(await Texto("https://www.ppsspp.org/download/", parar), @"files/([0-9_]+)/ppsspp_win\.zip"); if (!m.Success) break; return ("https://www.ppsspp.org/files/" + m.Groups[1].Value + "/ppsspp_win.zip", ""); }
            case "dolphin": { foreach (var n in JsonNode.Parse(await Texto("https://dolphin-emu.org/update/latest/beta/", parar))?["artifacts"] as JsonArray ?? new()) if (((string)n["system"] ?? "").Contains("Windows x64") && ((string)n["url"] ?? "").StartsWith("https://dl.dolphin-emu.org/") && ((string)n["url"]).EndsWith(".7z")) return ((string)n["url"], ""); break; } // o mesmo endereço que o Dolphin usa para se atualizar
            case "retroarch": { var v = Regex.Matches(await Texto("https://buildbot.libretro.com/stable/", parar), @"stable/(\d+\.\d+\.\d+)/").Select(x => Version.Parse(x.Groups[1].Value)).OrderByDescending(x => x).FirstOrDefault(); if (v == null) break; return ("https://buildbot.libretro.com/stable/" + v + "/windows/x86_64/RetroArch.7z", ""); }
        }
        throw new Exception("Não achei o download oficial do " + lista[emu].Nome);
    }
    static async Task Baixar(string url, string destino, Action<int> porcento, CancellationToken parar)
    {
        using var r = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, parar); r.EnsureSuccessStatusCode(); long total = r.Content.Headers.ContentLength ?? 0, veio = 0; int dito = -1;
        using var de = await r.Content.ReadAsStreamAsync(parar); using var para = File.Create(destino); var b = new byte[1 << 17];
        for (int n; (n = await de.ReadAsync(b, parar).AsTask().WaitAsync(TimeSpan.FromSeconds(60), parar)) > 0;) { await para.WriteAsync(b.AsMemory(0, n), parar); veio += n; int p = total > 0 ? (int)(veio * 100 / total) : 0; if (p != dito) porcento(dito = p); }
        if (total > 0 && veio != total) throw new HttpRequestException("download cortado");
    }
    static void Extrair(string arq, string destino, CancellationToken parar, Action<int> porcento = null)
    {
        using var f = File.OpenRead(arq); var sete = arq.EndsWith(".zip") ? null : SevenZipArchive.Open(f); long total = sete?.TotalUncompressSize ?? 0, feito = 0; int dito = -1; using IReader r = sete == null ? ReaderFactory.Open(f) : sete.ExtractAllEntries();
        while (r.MoveToNextEntry())
        {
            parar.ThrowIfCancellationRequested(); if (r.Entry.IsDirectory || string.IsNullOrEmpty(r.Entry.Key)) continue; string alvo = Path.GetFullPath(Path.Combine(destino, r.Entry.Key));
            if (!alvo.StartsWith(Path.GetFullPath(destino) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("O arquivo do emulador tem um caminho estranho"); Directory.CreateDirectory(Path.GetDirectoryName(alvo)); using var s = File.Create(alvo); r.WriteEntryTo(s);
            feito += s.Length; int p = total > 0 ? (int)Math.Min(99, feito * 100 / total) : 0; if (p > dito && total > 0) porcento?.Invoke(dito = p);
        }
    }
    public static async Task<string> Nucleo(string exe, string nucleo, Action<string> diz, CancellationToken parar)
    {
        string d = Path.Combine(Path.GetDirectoryName(exe), "cores"), dll = Path.Combine(d, nucleo + "_libretro.dll"); if (File.Exists(dll)) return dll; Directory.CreateDirectory(d); string z = Path.Combine(Base, nucleo + ".zip"); diz("Baixando o console…");
        try { await Baixar("https://buildbot.libretro.com/nightly/windows/x86_64/latest/" + nucleo + "_libretro.dll.zip", z, p => diz("Baixando o console, " + p + "%"), parar); await Task.Run(() => Extrair(z, d, parar), parar); }
        catch (HttpRequestException e) { Dados.Log("núcleo " + nucleo + ": " + e.Message); throw new Exception("Não consegui baixar o emulador deste console agora"); }
        finally { try { File.Delete(z); } catch { } }
        return File.Exists(dll) ? dll : throw new Exception("O emulador deste console não veio completo");
    }

    // ---- pastas e configuração ----
    public static string PastaBios(string chave) => Path.Combine(Base, chave == "ps2" ? "bios-ps2" : chave == "dreamcast" ? Path.Combine("bios", "dc") : chave == "ps3" ? "bios-ps3" : "bios");
    public static string Saves(Console c, string exe)
    {
        string d = Path.GetDirectoryName(exe);
        return c.Emu switch { "pcsx2" => Path.Combine(d, "memcards"), "dolphin" => Path.Combine(d, "User", c.Chave == "gc" ? "GC" : Path.Combine("Wii", "title")), "ppsspp" => Path.Combine(d, "memstick", "PSP", "SAVEDATA"), "rpcs3" => Path.Combine(d, "dev_hdd0", "home", "00000001", "savedata"), "shadps4" => Path.Combine(d, "user", "savedata"), _ => Path.Combine(Base, "saves", c.Chave) };
    }
    static Dictionary<string, string> D(string t) => t.Split(';').Select(x => x.Split('=', 2)).ToDictionary(x => x[0].Trim(), x => x[1].Trim());
    static void Ini(string arq, params (string Secao, Dictionary<string, string> V)[] secoes)
    {
        var l = File.Exists(arq) ? File.ReadAllLines(arq).ToList() : new List<string>();
        foreach (var (s, v) in secoes)
        {
            int i = l.FindIndex(x => x.Trim() == "[" + s + "]"); if (i < 0) { if (l.Count > 0) l.Add(""); l.Add("[" + s + "]"); i = l.Count - 1; }
            foreach (var (k, valor) in v)
            {
                int fim = l.FindIndex(i + 1, x => x.TrimStart().StartsWith('[')); if (fim < 0) fim = l.Count;
                int j = l.FindIndex(i + 1, fim - i - 1, x => x.Contains('=') && x[..x.IndexOf('=')].Trim() == k); if (j >= 0) l[j] = k + " = " + valor; else l.Insert(fim, k + " = " + valor);
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(arq)); File.WriteAllLines(arq, l);
    }
    // Só mexe na cópia do Covil
    public static void Configurar(Console c, string exe)
    {
        string d = Path.GetDirectoryName(exe), save = Saves(c, exe); Directory.CreateDirectory(save); void Vazio(string f) { if (!File.Exists(f)) File.WriteAllText(f, ""); }
        switch (c.Emu)
        {
            case "pcsx2":
                Vazio(Path.Combine(d, "portable.ini")); string bios = PastaBios("ps2"); Directory.CreateDirectory(bios);
                Ini(Path.Combine(d, "inis", "PCSX2.ini"), ("UI", D("SetupWizardIncomplete=false;StartFullscreen=true;ConfirmShutdown=false;HideMouseCursor=true;PauseOnFocusLoss=true")), ("AutoUpdater", D("CheckAtStartup=false")), ("EmuCore", D("SaveStateOnShutdown=false")),
                    ("Folders", new() { ["Bios"] = bios, ["MemoryCards"] = save }), ("Filenames", new() { ["BIOS"] = Path.GetFileName(Directory.EnumerateFiles(bios, "*.bin").FirstOrDefault() ?? "") }), ("MemoryCards", D("Slot1_Enable=true;Slot1_Filename=Mcd001.ps2")), ("InputSources", D("SDL=true;XInput=false")),
                    ("Pad1", D("Type=DualShock2;Up=SDL-0/DPadUp;Right=SDL-0/DPadRight;Down=SDL-0/DPadDown;Left=SDL-0/DPadLeft;Triangle=SDL-0/Y;Circle=SDL-0/B;Cross=SDL-0/A;Square=SDL-0/X;Select=SDL-0/Back;Start=SDL-0/Start;L1=SDL-0/LeftShoulder;L2=SDL-0/+LeftTrigger;R1=SDL-0/RightShoulder;R2=SDL-0/+RightTrigger;L3=SDL-0/LeftStick;R3=SDL-0/RightStick;LUp=SDL-0/-LeftY;LRight=SDL-0/+LeftX;LDown=SDL-0/+LeftY;LLeft=SDL-0/-LeftX;RUp=SDL-0/-RightY;RRight=SDL-0/+RightX;RDown=SDL-0/+RightY;RLeft=SDL-0/-RightX;SmallMotor=SDL-0/SmallMotor;LargeMotor=SDL-0/LargeMotor")),
                    ("Hotkeys", D("SaveStateToSlot=Keyboard/F1;LoadStateFromSlot=Keyboard/F3;ToggleFullscreen=Keyboard/Alt & Keyboard/Return")));
                break;
            case "retroarch":
                string est = Path.Combine(Base, "estados", c.Chave), sis = Path.Combine(Base, "bios"); Directory.CreateDirectory(est); Directory.CreateDirectory(sis);
                File.WriteAllLines(Path.Combine(Base, "covil-retroarch.cfg"), new[] { $"savefile_directory = \"{save}\"", $"savestate_directory = \"{est}\"", $"system_directory = \"{sis}\"", "video_fullscreen = \"true\"", "input_save_state = \"f2\"", "input_load_state = \"f4\"", "sort_savestates_enable = \"false\"", "sort_savestates_by_content_enable = \"false\"", "pause_nonactive = \"true\"", "config_save_on_exit = \"false\"", "sort_savefiles_enable = \"false\"", "sort_savefiles_by_content_enable = \"false\"", "savestate_thumbnail_enable = \"true\"", "state_slot = \"0\"", "input_autodetect_enable = \"true\"", "input_menu_toggle_gamepad_combo = \"2\"" });
                break;
            case "dolphin":
                Vazio(Path.Combine(d, "portable.txt")); string cf = Path.Combine(d, "User", "Config");
                Ini(Path.Combine(cf, "Dolphin.ini"), ("Interface", D("ConfirmStop=False;ShowActiveTitle=False")), ("Display", D("Fullscreen=True")), ("Core", D("SIDevice0=6;SlotA=8;WiimoteContinuousScanning=False")), ("Analytics", D("PermissionAsked=True;Enabled=False")), ("AutoUpdate", D("UpdateTrack=")));
                Ini(Path.Combine(cf, "GCPadNew.ini"), ("GCPad1", D("Device=XInput/0/Gamepad;Buttons/A=`Button A`;Buttons/B=`Button X`;Buttons/X=`Button B`;Buttons/Y=`Button Y`;Buttons/Z=`Shoulder R`;Buttons/Start=Start;Main Stick/Up=`Left Y+`;Main Stick/Down=`Left Y-`;Main Stick/Left=`Left X-`;Main Stick/Right=`Left X+`;C-Stick/Up=`Right Y+`;C-Stick/Down=`Right Y-`;C-Stick/Left=`Right X-`;C-Stick/Right=`Right X+`;Triggers/L=`Trigger L`;Triggers/R=`Trigger R`;Triggers/L-Analog=`Trigger L`;Triggers/R-Analog=`Trigger R`;D-Pad/Up=`Pad N`;D-Pad/Down=`Pad S`;D-Pad/Left=`Pad W`;D-Pad/Right=`Pad E`;Rumble/Motor=`Motor L`|`Motor R`")));
                Ini(Path.Combine(cf, "WiimoteNew.ini"), ("Wiimote1", D("Source=1;Device=XInput/0/Gamepad;Options/Sideways Wiimote=True;Buttons/1=`Button X`;Buttons/2=`Button A`;Buttons/A=`Button B`;Buttons/B=`Shoulder R`;Buttons/-=Back;Buttons/+=Start;D-Pad/Up=`Pad N`|`Left Y+`;D-Pad/Down=`Pad S`|`Left Y-`;D-Pad/Left=`Pad W`|`Left X-`;D-Pad/Right=`Pad E`|`Left X+`;Shake/X=`Button Y`;Shake/Y=`Button Y`;Shake/Z=`Button Y`;IR/Up=`Right Y+`;IR/Down=`Right Y-`;IR/Left=`Right X-`;IR/Right=`Right X+`;Rumble/Motor=`Motor L`|`Motor R`")));
                break;
            case "ppsspp": Ini(Path.Combine(d, "memstick", "PSP", "SYSTEM", "ppsspp.ini"), ("Graphics", D("FullScreen=True")), ("General", D("CheckForNewVersion=False;FirstRun=False"))); break;
        }
    }
    public static IEnumerable<string> Argumentos(Console c, string jogo, string nucleo, bool nosso) => c.Emu switch
    {
        "pcsx2" => new[] { "-fullscreen", "-nogui", "-batch", "--", jogo }, "dolphin" => new[] { "-b", "-e", jogo }, "ppsspp" => new[] { "--fullscreen", jogo }, "rpcs3" => new[] { "--no-gui", jogo }, "shadps4" => new[] { "-g", jogo },
        _ => nosso ? new[] { "-f", "-L", nucleo, "--appendconfig", Path.Combine(Base, "covil-retroarch.cfg"), jogo } : new[] { "-f", "-L", nucleo, jogo }
    };
}
