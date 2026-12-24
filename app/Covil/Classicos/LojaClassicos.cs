// Clássicos na biblioteca: lê a pasta da pessoa (Roms\<console>), acha as capas e abre cada jogo no emulador certo.
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Covil.Lojas;

namespace Covil.Classicos;

sealed class LojaClassicos : LojaPrograma
{
    public sealed record Rom(string Id, Console Console, string Arquivo, string Caminho, string Nome, long Bytes, bool Nuvem);
    public override string Chave => "classico"; public override string Nome => "Clássicos"; public override string Programa => ""; public override bool BuscaArte => false;
    Dictionary<string, Rom> roms = new(); DateTime lido; string assinatura = ""; readonly object trava = new();
    public Action<string, string> Andamento = (_, _) => { }; public Action Mudou = () => { };
    public Rom De(string id) => roms.GetValueOrDefault(id.StartsWith("classico:") ? id[9..] : id);
    public ICollection<Rom> Roms => roms.Values;

    // ---- pastas ----
    static string raizAchada; static DateTime procurou;
    // A escolhida; ou, sem escolha, a pasta "Covil\Classico" de uma nuvem, se já existir
    public static string Raiz
    {
        get
        {
            string p = Ajustes.PastaClassicos; if (p != "") return p == "-" ? "" : p; if (DateTime.Now - procurou < TimeSpan.FromMinutes(2)) return raizAchada ?? ""; procurou = DateTime.Now;
            return raizAchada = Covil.Saves.Nuvens().Select(n => Path.Combine(Path.GetDirectoryName(n.Caminho)!, "Covil", "Classico")).FirstOrDefault(x => Directory.Exists(Path.Combine(x, "Roms"))) ?? "";
        }
    }
    static string PastaRoms(string raiz) { string r = Path.Combine(raiz, "Roms"); return Directory.Exists(r) ? r : raiz; }
    static IEnumerable<(Console C, string Pasta)> Pastas()
    {
        var l = new List<(Console, string)>(); void Ver(string p, Func<Console, bool> serve = null) { if (p != "" && Directory.Exists(p)) foreach (var d in Directory.GetDirectories(p)) if (Console.Todos.FirstOrDefault(c => c.EstaPasta(Path.GetFileName(d))) is { } c && (serve == null || serve(c)) && l.All(x => !string.Equals(x.Item2, d, StringComparison.OrdinalIgnoreCase))) l.Add((c, d)); }
        try { if (Raiz != "") Ver(PastaRoms(Raiz)); Ver(Path.Combine(Ajustes.PastaDosJogos, "Classico"), c => c.Chave is "ps3" or "ps4"); } catch (Exception e) { Dados.Log("clássicos (pastas): " + e.Message); }
        return l;
    }
    // Pasta nova: cria as dos consoles, para a pessoa só pôr os jogos
    public static void Criar(string raiz)
    {
        if (!Directory.Exists(raiz) || Directory.GetDirectories(raiz).Any(d => Path.GetFileName(d).Equals("Roms", StringComparison.OrdinalIgnoreCase) || Console.Todos.Any(c => c.EstaPasta(Path.GetFileName(d))))) return;
        foreach (var c in Console.Todos) { Directory.CreateDirectory(Path.Combine(raiz, "Roms", c.Nome)); if (c.Bios != "") Directory.CreateDirectory(Path.Combine(raiz, "BIOS", c.Nome)); }
    }
    static string PastaBiosDe(Console c) { string b = Path.Combine(Raiz, "BIOS"); try { return Raiz != "" && Directory.Exists(b) ? Directory.GetDirectories(b).FirstOrDefault(d => c.EstaPasta(Path.GetFileName(d))) ?? "" : ""; } catch { return ""; } }
    public static string AbrirBios(Console c) { string p = PastaBiosDe(c); if (p == "") Directory.CreateDirectory(p = Path.Combine(Raiz, "BIOS", c.Nome)); return p; }
    public static bool FaltaBios(Console c)
    {
        if (c.Bios == "" || Emuladores.Meu(c.Emu)) return false; bool Tem(string p) => p != "" && Directory.Exists(p) && Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories).Any(f => c.Chave switch { "ps2" => f.EndsWith(".bin", StringComparison.OrdinalIgnoreCase) && new FileInfo(f).Length >= 1 << 20, "ps3" => f.EndsWith(".pup", StringComparison.OrdinalIgnoreCase), _ => Regex.IsMatch(Path.GetFileName(f), @"^(sega_101|mpr-17933|saturn_bios)\.bin$", RegexOptions.IgnoreCase) });
        try { return !Tem(PastaBiosDe(c)) && !Tem(Emuladores.PastaBios(c.Chave)); } catch { return false; }
    }

    // ---- lista ----
    public void Esquecer() { lock (trava) { lido = default; assinatura = ""; procurou = default; } }
    public override Dictionary<string, Posse> Instalados()
    {
        lock (trava)
        {
            var pastas = Pastas().ToList(); string a = string.Join("|", pastas.Select(p => p.Pasta + Directory.GetLastWriteTimeUtc(p.Pasta).Ticks));
            // a pasta da nuvem pode não estar pronta quando o PC liga: não esquece o que já conhecia
            if (pastas.Count == 0 && roms.Count > 0 && Raiz != "" && !Directory.Exists(Raiz)) { }
            else if (a != assinatura || DateTime.Now - lido > TimeSpan.FromMinutes(10))
            {
                var l = new Dictionary<string, Rom>(); foreach (var (c, p) in pastas) try { foreach (var r in Ler(c, p)) l.TryAdd(r.Id, r); } catch (Exception e) { Dados.Log("clássicos (" + c.Chave + "): " + e.Message); }
                if (l.Count != roms.Count || assinatura == "") Dados.Log("clássicos: " + l.Count + " jogos de " + l.Values.Select(r => r.Console).Distinct().Count() + " consoles"); roms = l; assinatura = a; lido = DateTime.Now; if (l.Count > 0) _ = Capas();
            }
            Itens = roms.Values.Select(r => new Item { Id = r.Id, Nome = r.Nome }).ToList(); return roms.Values.ToDictionary(r => r.Id, r => new Posse(r.Nome, Emuladores.Pasta(r.Console.Emu), "", "", "", Math.Max(1, r.Bytes)));
        }
    }
    static readonly Regex NaNuvem = new(@"\\(Meu Drive|My Drive|Google Drive|OneDrive[^\\]*|Dropbox|iCloudDrive)\\", RegexOptions.IgnoreCase);
    static Rom Nova(Console c, string arquivo, string caminho, string nome, long bytes) => new(c.Chave + "-" + Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(arquivo.ToLowerInvariant())))[..10].ToLowerInvariant(), c, arquivo, caminho, nome, bytes, NaNuvem.IsMatch(caminho));
    static IEnumerable<Rom> Ler(Console c, string pasta)
    {
        if (c.Chave is "ps3" or "ps4")
            foreach (var d in new DirectoryInfo(pasta).GetDirectories())
            {
                var o = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 }; var f = c.Chave == "ps3" ? d.EnumerateFiles("EBOOT.BIN", o).FirstOrDefault(x => x.DirectoryName.EndsWith("USRDIR", StringComparison.OrdinalIgnoreCase)) : new FileInfo(Path.Combine(d.FullName, "eboot.bin")) is { Exists: true } e ? e : null;
                if (f != null) yield return Nova(c, d.Name, f.FullName, Limpo(d.Name), d.EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).Sum(x => x.Length));
            }
        var ext = c.Extensoes; var l = new DirectoryInfo(pasta).GetFiles().Where(f => ext.Contains(f.Extension) && (f.Attributes & FileAttributes.Hidden) == 0).ToList(); if (l.Count == 0) yield break;
        // .cue, .gdi e .m3u apontam para os arquivos do disco: só eles são "o jogo"
        var usados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in l.Where(f => f.Extension.ToLowerInvariant() is ".m3u" or ".cue")) try { foreach (var x in File.ReadLines(f.FullName).Take(400)) { string t = f.Extension.Equals(".m3u", StringComparison.OrdinalIgnoreCase) ? x.Trim() : Regex.Match(x, "FILE\\s+\"([^\"]+)\"").Groups[1].Value; if (t != "") usados.Add(t); } } catch { }
        foreach (var f in l.Where(f => !usados.Contains(f.Name)))
        {
            string b = Path.GetFileNameWithoutExtension(f.Name); long n = f.Length; if (f.Extension.Equals(".cue", StringComparison.OrdinalIgnoreCase)) try { foreach (var x in File.ReadLines(f.FullName)) if (Regex.Match(x, "FILE\\s+\"([^\"]+)\"") is { Success: true } m && new FileInfo(Path.Combine(pasta, m.Groups[1].Value)) is { Exists: true } y) n += y.Length; } catch { }
            yield return Nova(c, f.Name, f.FullName, Limpo(b), n);
        }
    }
    // "Grand Theft Auto - San Andreas (USA) (v3.00)" vira "Grand Theft Auto: San Andreas"
    static string Limpo(string b)
    {
        var disco = Regex.Match(b, @"\((?:Disc|Disk|CD)\s*(\d)", RegexOptions.IgnoreCase); string n = Regex.Replace(Regex.Replace(b, @"\.nkit$", "", RegexOptions.IgnoreCase), @"\s*[\(\[][^\)\]]*[\)\]]", "").Trim().Replace(" - ", ": ");
        if (Regex.Match(n, @"^(.*?), (The|A|An)(:.*)?$") is { Success: true } m) n = m.Groups[2].Value + " " + m.Groups[1].Value + m.Groups[3].Value; if (n == "") n = b; return disco.Success && disco.Groups[1].Value != "1" ? n + " (Disco " + disco.Groups[1].Value + ")" : n;
    }

    // ---- capas: libretro-thumbnails, o acervo aberto do RetroArch ----
    sealed class Tentou { public Dictionary<string, DateTime> Quando { get; set; } = new(); }
    static string ArquivoTentou => Path.Combine(Emuladores.Base, "capas.json"); static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(30) }; bool buscando;
    public static string Imagem(string id, string qual) => Path.Combine(Dados.PastaImagens, "classico", id + "-" + qual + ".jpg");
    async Task Capas()
    {
        if (buscando) return; buscando = true;
        try
        {
            Tentou t = null; try { t = JsonSerializer.Deserialize<Tentou>(File.ReadAllText(ArquivoTentou)); } catch { } t ??= new(); int n = 0, vieram = 0;
            foreach (var r in roms.Values.Where(r => r.Console.Capas != "" && !File.Exists(Imagem(r.Id, "capa")) && !(t.Quando.TryGetValue(r.Id, out var q) && DateTime.Now - q < TimeSpan.FromDays(7))).ToList())
            {
                try
                {
                    var capa = await Buscar(r, "Named_Boxarts"); var titulo = await Buscar(r, "Named_Titles"); var cena = await Buscar(r, "Named_Snaps");
                    await Task.Run(() => { if ((capa ?? titulo) is { } c) { Montar(c, r.Id); vieram++; } if (titulo != null) Guardar(titulo, Imagem(r.Id, "titulo")); if (cena != null) Guardar(cena, Imagem(r.Id, "cena")); }); t.Quando[r.Id] = DateTime.Now;
                }
                catch (HttpRequestException) { break; } catch (TaskCanceledException) { break; } // sem internet: outra hora
                catch (Exception e) { Dados.Log("capa de clássico: " + e.Message); t.Quando[r.Id] = DateTime.Now; }
                if (++n % 6 == 0) Mudou(); await Task.Delay(120);
            }
            if (n > 0) { Directory.CreateDirectory(Emuladores.Base); File.WriteAllText(ArquivoTentou, JsonSerializer.Serialize(t)); Dados.Log("capas de clássicos: " + vieram + " de " + n); Mudou(); }
        }
        catch (Exception e) { Dados.Log("capas de clássicos: " + e.Message); }
        finally { buscando = false; }
    }
    static async Task<byte[]> Buscar(Rom r, string tipo)
    {
        string n = r.Console.Chave is "ps3" or "ps4" && Directory.Exists(Path.Combine(Path.GetDirectoryName(r.Caminho)!)) && !r.Arquivo.EndsWith(".iso", StringComparison.OrdinalIgnoreCase) ? r.Arquivo : Path.GetFileNameWithoutExtension(r.Arquivo); n = Regex.Replace(n, @"\.nkit$", "", RegexOptions.IgnoreCase);
        var nomes = new List<string> { n }; while (Regex.Matches(n, @"\s*\([^\)]*\)").Count > 1) nomes.Add(n = Regex.Replace(n, @"\s*\([^\)]*\)\s*$", "").Trim()); if (!n.Contains('(')) nomes.AddRange(new[] { n + " (USA)", n + " (Europe)", n + " (World)", n + " (Brazil)", n + " (Japan)" });
        foreach (var x in nomes)
        {
            string raiz = "https://raw.githubusercontent.com/libretro-thumbnails/" + r.Console.Capas + "/master/" + tipo + "/", nome = Regex.Replace(x, @"[&\*/:`<>\?\\\|""]", "_") + ".png";
            for (int salto = 0; salto < 2; salto++)
            {
                using var p = await http.GetAsync(raiz + Uri.EscapeDataString(nome)); if (!p.IsSuccessStatusCode) break; var b = await p.Content.ReadAsByteArrayAsync(); if (b.Length > 500 && b[0] == 0x89 && b[1] == 'P') return b;
                string outro = Encoding.UTF8.GetString(b).Trim(); if (b.Length > 300 || !outro.EndsWith(".png") || outro.Contains('/')) break; nome = outro; // no acervo, um nome pode apontar para outro
            }
        }
        return null;
    }
    static void Gravar(Bitmap b, string f) { Directory.CreateDirectory(Path.GetDirectoryName(f)!); using var q = new EncoderParameters(1); q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 86L); b.Save(f + ".tmp", ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); File.Move(f + ".tmp", f, true); }
    static void Guardar(byte[] b, string f) { using var i = Image.FromStream(new MemoryStream(b)); int l = i.Width < 640 ? i.Width * Math.Max(2, 640 / i.Width) : i.Width, a = l * i.Height / i.Width; using var p = new Bitmap(l, a, PixelFormat.Format24bppRgb); using (var g = Graphics.FromImage(p)) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half; g.DrawImage(i, 0, 0, l, a); } Gravar(p, f); }
    // Caixa de cada console tem um formato: em pé vira a capa direto; deitada ou quadrada vai inteira sobre um fundo desfocado dela mesma
    static void Montar(byte[] b, string id)
    {
        using var i = Image.FromStream(new MemoryStream(b)); void Fundo(Graphics g, int l, int a, float escuro)
        {
            using var m = new Bitmap(10, 14, PixelFormat.Format24bppRgb); using (var h = Graphics.FromImage(m)) { h.InterpolationMode = InterpolationMode.HighQualityBicubic; h.DrawImage(i, 0, 0, 10, 14); } g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; using var at = new ImageAttributes(); at.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(m, new Rectangle(0, 0, l, a), 0, 0, 10, 14, GraphicsUnit.Pixel, at); using var s = new SolidBrush(Color.FromArgb((int)(255 * escuro), 0, 0, 0)); g.FillRectangle(s, 0, 0, l, a);
        }
        void Dentro(Graphics g, RectangleF r) { float k = Math.Min(r.Width / i.Width, r.Height / i.Height), l = i.Width * k, a = i.Height * k; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(i, r.X + (r.Width - l) / 2, r.Y + (r.Height - a) / 2, l, a); }
        float prop = i.Width / (float)i.Height;
        using (var c = new Bitmap(400, 600, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(c)) if (prop is > .58f and < .78f) { float k = Math.Max(400f / i.Width, 600f / i.Height); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(i, (400 - i.Width * k) / 2, (600 - i.Height * k) / 2, i.Width * k, i.Height * k); } else { Fundo(g, 400, 600, .38f); Dentro(g, new RectangleF(18, 60, 364, 480)); } Gravar(c, Imagem(id, "capa")); }
        using (var w = new Bitmap(1600, 900, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(w)) { Fundo(g, 1600, 900, .3f); Dentro(g, new RectangleF(980, 110, 460, 560)); } Gravar(w, Imagem(id, "larga")); }
    }

    // ---- jogar ----
    CancellationTokenSource indo; public void Desistir() => indo?.Cancel();
    static string PastaSaves(Console c) { string s = Path.Combine(Raiz, "Saves"); try { if (Directory.Exists(s) && Directory.GetDirectories(s).FirstOrDefault(d => c.EstaPasta(Path.GetFileName(d))) is { } x) return x; } catch { } return Path.Combine(s, c.Chave); }
    static string JogoDoSave(Rom r) => r.Console.Emu == "retroarch" ? Path.GetFileNameWithoutExtension(r.Arquivo) : ""; // cartão de memória é de todos os jogos do console
    static bool GuardaSaves(Console c) => Raiz != "" && !Emuladores.Meu(c.Emu);
    static string Local(Console c) => Emuladores.Exe(c.Emu) is { Length: > 0 } e ? Emuladores.Saves(c, e) : c.Emu == "retroarch" ? Path.Combine(Emuladores.Base, "saves", c.Chave) : "";

    public override async Task Jogar(string id, Posse p)
    {
        var r = De(id) ?? throw new Exception("Não encontrei esse jogo na pasta"); var c = r.Console; indo?.Cancel(); var eu = indo = new CancellationTokenSource(); void Diz(string t) => Andamento("classico:" + id, t);
        try
        {
            if (!File.Exists(r.Caminho)) throw new Exception("O arquivo do jogo não está mais na pasta"); if (FaltaBios(c)) throw new Exception("Falta a BIOS do " + c.Nome);
            string exe = await Emuladores.Instalar(c.Emu, Diz, eu.Token); bool nosso = !Emuladores.Meu(c.Emu); string nucleo = c.Nucleo == "" ? "" : await Emuladores.Nucleo(exe, c.Nucleo, Diz, eu.Token);
            if (nosso)
            {
                Diz("Preparando…"); await Task.Run(() => { TrazerBios(c); Emuladores.Configurar(c, exe); }, eu.Token); if (c.Chave == "ps3") await Firmware(exe, eu.Token);
                if (GuardaSaves(c)) { Diz("Trazendo o save…"); try { await Task.Run(() => SavesClassicos.Sincronizar(Emuladores.Saves(c, exe), PastaSaves(c), JogoDoSave(r) != "")); } catch (Exception e) { Dados.Log("save de clássico: " + e.Message); throw new Exception("Não consegui trazer o save da nuvem. Tente de novo"); } }
            }
            Diz("Abrindo o jogo…"); await Task.Run(() => { try { using var f = File.OpenRead(r.Caminho); f.Read(new byte[1 << 20]); } catch (IOException) { } }, eu.Token); // na nuvem, o arquivo começa a descer já
            var i = new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! }; foreach (var a in Emuladores.Argumentos(c, r.Caminho, nucleo, nosso)) i.ArgumentList.Add(a); eu.Token.ThrowIfCancellationRequested(); Process.Start(i)?.Dispose();
        }
        finally { Diz(""); }
    }
    static void TrazerBios(Console c)
    {
        string b = Path.Combine(Raiz, "BIOS"); if (Raiz == "" || !Directory.Exists(b)) return;
        foreach (var d in Directory.GetDirectories(b).Append(b))
        {
            var dono = d == b ? null : Console.Todos.FirstOrDefault(x => x.EstaPasta(Path.GetFileName(d))); if (dono != null && dono.Emu != c.Emu) continue; string para = Emuladores.PastaBios(dono?.Chave ?? ""); int n = d.Length + 1;
            foreach (var f in new DirectoryInfo(d).EnumerateFiles("*", d == b ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories)) { string alvo = Path.Combine(para, f.FullName[n..]); if (File.Exists(alvo) && new FileInfo(alvo).Length == f.Length) continue; Directory.CreateDirectory(Path.GetDirectoryName(alvo)!); f.CopyTo(alvo, true); }
        }
    }
    // PS3: o arquivo oficial da Sony (PS3UPDAT.PUP) precisa ser instalado uma vez dentro do emulador
    static async Task Firmware(string exe, CancellationToken parar)
    {
        if (Directory.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "dev_flash", "sys"))) return; string pup = Directory.EnumerateFiles(Emuladores.PastaBios("ps3"), "*.pup", SearchOption.AllDirectories).FirstOrDefault(); if (pup == null) return;
        using var p = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, ArgumentList = { "--installfw", pup } }); if (p != null) await p.WaitForExitAsync(parar);
    }

    // ---- saves ----
    public bool Guardar(string id) { if (De(id) is not { } r || !GuardaSaves(r.Console)) return false; string l = Local(r.Console); return l != "" && Directory.Exists(l) && SavesClassicos.Sincronizar(l, PastaSaves(r.Console), JogoDoSave(r) != ""); }
    public void Voltar(string id, string versao) { var r = De(id) ?? throw new Exception("Não encontrei esse jogo na pasta"); SavesClassicos.Voltar(Local(r.Console), PastaSaves(r.Console), versao, JogoDoSave(r)); }
    public object EstadoDoSave(string id)
    {
        var r = De(id); if (r == null || !GuardaSaves(r.Console)) return new { tipo = "saves", id, conhece = false, tem = false, pasta = "", novo = "", versoes = Array.Empty<object>() }; string n = PastaSaves(r.Console), j = JogoDoSave(r);
        return new { tipo = "saves", id, conhece = true, tem = SavesClassicos.Tem(Local(r.Console), n, j), pasta = Raiz, novo = "", juntos = j == "", versoes = SavesClassicos.Versoes(n, j).Select(v => new { arquivo = v.Arquivo, quando = v.Quando, pc = "", seguranca = v.Seguranca, tamanho = v.Tamanho }).ToList() };
    }

    // ---- para a página ----
    public object ParaPagina() => new
    {
        tipo = "classicos", pasta = Raiz, escolhida = Ajustes.PastaClassicos is { Length: > 1 }, consoles = roms.Values.GroupBy(r => r.Console).OrderBy(g => g.Key.Nome).Select(g => new { chave = g.Key.Chave, nome = g.Key.Nome, quantos = g.Count(), emulador = Emuladores.Nome(g.Key.Emu), emu = g.Key.Emu, pronto = Emuladores.Exe(g.Key.Emu) != "", meu = Emuladores.Meu(g.Key.Emu), falhou = Emuladores.Falhou.Contains(g.Key.Emu), noPc = !Emuladores.Meu(g.Key.Emu) && Emuladores.NoPc(g.Key.Emu) != "", bios = FaltaBios(g.Key) }).ToList()
    };
    public override Task Desinstalar(string id, Posse p) => throw new Exception("O Covil não apaga clássicos");
}
