// Steam: o que está neste PC sai dos arquivos da própria Steam, sem login. Jogar, instalar e desinstalar são
// pedidos ao programa da Steam (endereços steam://), que faz o trabalho e mostra as confirmações dele.
using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Covil.Lojas;

static class Steam
{
    const string Chave = @"Software\Valve\Steam";
    // Peças da Steam que não são jogos
    static readonly HashSet<int> NaoSaoJogos = new() { 228980, 1070560, 1391110, 1628350, 1493710, 2180100 };

    public record Instalacao(int Id, string Nome, bool Pronto, long Tamanho, string Pasta, long Baixado, long Total, bool Ativo, bool Estimado = false);

    public static string Pasta
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Chave);
                string p = (k?.GetValue("SteamPath") as string ?? "").Replace('/', '\\');
                return p != "" && Directory.Exists(p) ? p : "";
            }
            catch { return ""; }
        }
    }

    // Conta usada por último neste PC
    public static (string Nome, string Pasta) Conta()
    {
        string p = Pasta; if (p == "") return ("", "");
        var contas = Vdf.Arquivo(Path.Combine(p, "config", "loginusers.vdf")).No("users").Nos.ToList();
        if (contas.Count == 0) return ("", "");
        var c = contas.OrderByDescending(x => x.No.Numero("MostRecent")).ThenByDescending(x => x.No.Numero("Timestamp")).First();
        return ulong.TryParse(c.Chave, out ulong id) ? (c.No.Texto("PersonaName"), Path.Combine(p, "userdata", (id & 0xffffffff).ToString())) : ("", "");
    }

    static IEnumerable<string> Bibliotecas()
    {
        string p = Pasta; if (p == "") yield break;
        var vistas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string principal = Path.Combine(p, "steamapps");
        if (Directory.Exists(principal) && vistas.Add(principal)) yield return principal;
        foreach (var (_, n) in Vdf.Arquivo(Path.Combine(principal, "libraryfolders.vdf")).No("libraryfolders").Nos)
        {
            string l = n.Texto("path"); if (l == "") continue;
            l = Path.Combine(l, "steamapps");
            if (Directory.Exists(l) && vistas.Add(Path.GetFullPath(l))) yield return l;
        }
    }

    // Muda quando a Steam mexe em algum jogo: evita ler tudo de novo à toa
    public static string Assinatura()
    {
        long soma = 0; int n = 0;
        foreach (var b in Bibliotecas())
            try { foreach (var f in new DirectoryInfo(b).GetFiles("appmanifest_*.acf")) { n++; soma = unchecked(soma * 31 + f.LastWriteTimeUtc.Ticks + f.Name.GetHashCode()); } } catch { }
        return n + ":" + soma;
    }

    public static List<Instalacao> Instalados()
    {
        var l = new List<Instalacao>();
        foreach (var b in Bibliotecas())
        {
            string[] arquivos; try { arquivos = Directory.GetFiles(b, "appmanifest_*.acf"); } catch { continue; }
            foreach (var a in arquivos)
            {
                var n = Vdf.Arquivo(a).No("AppState");
                int id = (int)n.Numero("appid"); if (id <= 0 || NaoSaoJogos.Contains(id)) continue;
                long e = n.Numero("StateFlags"), total = n.Numero("BytesToDownload"), baixado = n.Numero("BytesDownloaded");
                string pasta = n.Texto("installdir");
                bool ativo = (e & 0x100400) != 0 && (e & 0x200) == 0; long conta = ativo && total > baixado ? BaixadoNoRegistro(id, total) : 0, certo = baixado; if (conta > baixado) baixado = conta;
                l.Add(new Instalacao(id, n.Texto("name"), (e & 4) != 0, n.Numero("SizeOnDisk"), pasta == "" ? "" : Path.Combine(b, "common", pasta),
                    baixado, total > certo ? total : 0, ativo, baixado > certo));
            }
        }
        return l;
    }

    // Minutos jogados e última vez, da conta deste PC
    public static Dictionary<int, (int Minutos, long Ultima)> Jogados()
    {
        var d = new Dictionary<int, (int, long)>();
        var (_, conta) = Conta(); if (conta == "") return d;
        foreach (var (k, n) in Vdf.Arquivo(Path.Combine(conta, "config", "localconfig.vdf")).No("UserLocalConfigStore", "Software", "Valve", "Steam", "apps").Nos)
            if (int.TryParse(k, out int id) && !NaoSaoJogos.Contains(id) && (n.Numero("Playtime") > 0 || n.Numero("LastPlayed") > 86400))
                d[id] = ((int)n.Numero("Playtime"), n.Numero("LastPlayed"));
        return d;
    }

    // O jogo da Steam que está aberto agora (0 = nenhum)
    public static int Rodando()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(Chave); return k?.GetValue("RunningAppID") is int i && i != 0 && !Caiu() ? i : 0; } catch { return 0; }
    }

    // A Steam só escreve no arquivo do jogo quanto já baixou quando pausa ou termina. Enquanto baixa, o registro dela diz
    // quanto havia no começo ("update started : download X/Y") e a velocidade de tempos em tempos: somando, dá o avanço.
    static long BaixadoNoRegistro(int id, long total)
    {
        try
        {
            string a = Path.Combine(Pasta, "logs", "content_log.txt"); if (!File.Exists(a)) return 0;
            using var f = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); f.Seek(-Math.Min(f.Length, 2 << 20), SeekOrigin.End); string t = new StreamReader(f).ReadToEnd();
            var c = Regex.Matches(t, @"\[([\d-]+ [\d:]+)\] AppID " + id + @" update started : download (\d+)/\d+"); if (c.Count == 0) return 0; var cult = System.Globalization.CultureInfo.InvariantCulture;
            var antes = DateTime.Parse(c[^1].Groups[1].Value, cult); double soma = long.Parse(c[^1].Groups[2].Value), vel = 0;
            foreach (Match m in Regex.Matches(t[c[^1].Index..], @"\[([\d-]+ [\d:]+)\] Current download rate: ([\d.]+) Mbps")) { var h = DateTime.Parse(m.Groups[1].Value, cult); vel = double.Parse(m.Groups[2].Value, cult) * 125000; soma += Math.Max(0, (h - antes).TotalSeconds) * vel; antes = h; }
            soma += Math.Clamp((DateTime.Now - antes).TotalSeconds, 0, 120) * vel; return (long)Math.Min(soma, total * .99); // o fim quem diz é a Steam
        }
        catch { return 0; }
    }

    // Velocidade que a Steam anota no registro dela, em bytes por segundo
    public static long Velocidade()
    {
        try
        {
            string a = Path.Combine(Pasta, "logs", "content_log.txt");
            if (!File.Exists(a) || DateTime.UtcNow - File.GetLastWriteTimeUtc(a) > TimeSpan.FromSeconds(90)) return 0;
            using var f = new FileStream(a, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            f.Seek(-Math.Min(f.Length, 16384), SeekOrigin.End);
            var m = Regex.Matches(new StreamReader(f).ReadToEnd(), @"Current download rate: ([\d.]+) Mbps");
            return m.Count == 0 ? 0 : (long)(double.Parse(m[^1].Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) * 125000);
        }
        catch { return 0; }
    }

    // Quem abre o jogo por outro programa precisa da Steam já aberta e com a conta dentro
    public static void Acordar()
    {
        string exe = Path.Combine(Pasta, "steam.exe"); if (Pasta == "" || !File.Exists(exe) || Pronta()) return;
        var l = Process.GetProcessesByName("steam"); if (l.Length == 0) Process.Start(new ProcessStartInfo(exe, "-silent") { UseShellExecute = true })?.Dispose(); foreach (var p in l) p.Dispose();
        for (int i = 0; i < 90; i++) { Thread.Sleep(1000); if (Pronta()) { Thread.Sleep(2000); return; } }
        throw new Exception("A Steam ainda não terminou de abrir. Entre nela e tente de novo");
    }
    // A Steam anota o próprio processo e apaga ao sair. Anotação de um processo que não existe mais = ela caiu, e o que disse por último não vale
    static bool Caiu()
    {
        using var k = Registry.CurrentUser.OpenSubKey(Chave + "\\ActiveProcess"); if (k?.GetValue("pid") is not int pid || pid == 0) return false;
        try { using var p = Process.GetProcessById(pid); return !p.ProcessName.Equals("steam", StringComparison.OrdinalIgnoreCase); } catch (ArgumentException) { return true; }
    }
    static bool Pronta()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(Chave + "\\ActiveProcess"); if (k?.GetValue("pid") is not int pid || pid == 0 || k.GetValue("ActiveUser") is not int u || u == 0) return false; using var p = Process.GetProcessById(pid); return p.ProcessName.Equals("steam", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    public static bool Pedir(string acao, int id = 0)
    {
        string url = acao switch
        {
            "jogar" => "steam://rungameid/" + id, "instalar" => "steam://install/" + id, "desinstalar" => "steam://uninstall/" + id, "verificar" => "steam://validate/" + id,
            "downloads" => "steam://open/downloads", _ => null
        };
        if (url == null || Pasta == "") return false;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); return true; }
        catch (Exception e) { Dados.Log("steam " + acao + ": " + e.Message); return false; }
    }

    // Arte que a Steam já guardou neste PC
    public static string ArteLocal(int id, string arquivo)
    {
        try
        {
            string c = Path.Combine(Pasta, "appcache", "librarycache");
            if (File.Exists(Path.Combine(c, id + "_" + arquivo))) return Path.Combine(c, id + "_" + arquivo);
            string d = Path.Combine(c, id.ToString());
            return Directory.Exists(d) ? Directory.GetFiles(d, arquivo, SearchOption.AllDirectories).FirstOrDefault() ?? "" : "";
        }
        catch { return ""; }
    }
}
