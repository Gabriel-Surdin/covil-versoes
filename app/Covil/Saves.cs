// Saves na nuvem: guarda o progresso de cada jogo num .zip dentro da pasta que a pessoa escolheu (Google Drive, OneDrive…),
// que sobe sozinha. Só começa depois que ela escolhe a pasta. A lista de onde cada jogo salva vem do ludusavi-manifest
// (licença MIT, dados do PCGamingWiki), convertida por docs/saves/gerar.py em saves.json.gz.
// Os caminhos vão no .zip com apelidos (<winDocuments>/…), para valer em outro PC com outro nome de usuário.
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Covil.Lojas;

namespace Covil;

static class Saves
{
    sealed class Regra { public string n { get; set; } = ""; public List<string> p { get; set; } = new(); public List<long> s { get; set; } = new(); public List<long> g { get; set; } = new(); public List<string> d { get; set; } = new(); }
    public sealed record Versao(string Arquivo, DateTime Quando, string Pc, bool Seguranca, long Tamanho);
    sealed class Marca { public string Impressao { get; set; } = ""; public DateTime Quando { get; set; } }

    const int Guardar = 10, MaxArquivos = 20000; const long MaxBytes = 2L << 30;
    static List<Regra> regras; static Dictionary<long, Regra> porSteam, porGog; static Dictionary<string, Regra> porNome;
    static readonly object trava = new(); static readonly SemaphoreSlim um = new(1, 1);
    static string ArquivoMarcas => Path.Combine(Dados.Pasta, "saves.json");
    static string Chave(string n) => Regex.Replace((n ?? "").Normalize(NormalizationForm.FormD), @"[^\p{L}\p{Nd}]", "").ToLowerInvariant();

    static Regra Achar(string id, string nome)
    {
        lock (trava)
        {
            if (regras == null)
            {
                try { using var f = File.OpenRead(Path.Combine(Dados.Programa, "saves.json.gz")); using var z = new GZipStream(f, CompressionMode.Decompress); regras = JsonSerializer.Deserialize<List<Regra>>(z) ?? new(); }
                catch (Exception e) { Dados.Log("saves (lista): " + e.Message); regras = new(); }
                porSteam = new(); porGog = new(); porNome = new();
                foreach (var r in regras) { foreach (var x in r.s) porSteam.TryAdd(x, r); foreach (var x in r.g) porGog.TryAdd(x, r); porNome.TryAdd(Chave(r.n), r); }
            }
        }
        int i = id.IndexOf(':'); long n = i > 0 && long.TryParse(id[(i + 1)..], out var v) ? v : 0;
        return (id.StartsWith("steam:") ? porSteam.GetValueOrDefault(n) : id.StartsWith("gog:") ? porGog.GetValueOrDefault(n) : null) ?? porNome.GetValueOrDefault(Chave(nome));
    }

    // ---- pasta na nuvem ----
    public static string Pasta => Ajustes.PastaDosSaves;
    public static List<(string Nome, string Caminho)> Nuvens()
    {
        var l = new List<(string, string)>(); void Add(string n, string p) { try { if (!string.IsNullOrEmpty(p) && Directory.Exists(p) && l.All(x => x.Item1 != n)) l.Add((n, Path.Combine(p, "Covil Saves"))); } catch { } }
        try { foreach (var d in DriveInfo.GetDrives()) if (d.IsReady) foreach (var n in new[] { "Meu Drive", "My Drive" }) Add("Google Drive", Path.Combine(d.Name, n)); } catch { }
        string casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var n in new[] { "Meu Drive", "My Drive", "Google Drive" }) Add("Google Drive", Path.Combine(casa, n));
        Add("OneDrive", Environment.GetEnvironmentVariable("OneDrive")); Add("Dropbox", Path.Combine(casa, "Dropbox")); Add("iCloud", Path.Combine(casa, "iCloudDrive"));
        return l;
    }
    static string PastaDe(string nome) { string n = Regex.Replace(nome, "[\\\\/:*?\"<>|\\x00-\\x1f]", "").Trim(' ', '.'); return Path.Combine(Pasta, n == "" ? "Jogo" : n.Length > 90 ? n[..90].Trim() : n); }

    // ---- onde estão os saves neste PC ----
    static Dictionary<string, string> Apelidos(string baseJogo)
    {
        string E(Environment.SpecialFolder f) => Environment.GetFolderPath(f); string casa = E(Environment.SpecialFolder.UserProfile);
        var d = new Dictionary<string, string> { ["<winLocalAppData>"] = E(Environment.SpecialFolder.LocalApplicationData), ["<winLocalAppDataLow>"] = Path.Combine(casa, "AppData", "LocalLow"), ["<winAppData>"] = E(Environment.SpecialFolder.ApplicationData), ["<winDocuments>"] = E(Environment.SpecialFolder.MyDocuments), ["<winPublic>"] = Environment.GetEnvironmentVariable("PUBLIC") ?? "", ["<winProgramData>"] = E(Environment.SpecialFolder.CommonApplicationData), ["<home>"] = casa, ["<root>"] = Steam.Pasta, ["<base>"] = baseJogo ?? "" };
        return d.Where(x => x.Value != "").ToDictionary(x => x.Key, x => x.Value.Replace('/', '\\').TrimEnd('\\'));
    }

    // Cada arquivo de save: (caminho com apelido, caminho de verdade)
    static List<(string Apelido, string Real)> Arquivos(Regra r, string id, string pastaDoJogo)
    {
        var nomes = Apelidos(pastaDoJogo); var l = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase); long total = 0; string numero = id[(id.IndexOf(':') + 1)..];
        foreach (var p in r.p)
        {
            string a = nomes.Keys.FirstOrDefault(k => p.StartsWith(k + "/")); if (a == null) continue;
            string resto = p[(a.Length + 1)..].Replace("<storeUserId>", "*").Replace("<storeGameId>", numero).Replace("<osUserName>", Environment.UserName).Replace("<game>", r.d.FirstOrDefault() ?? r.n);
            if (resto.Contains('<') || resto.Trim('*', '/') == "" || resto.Split('/').Contains("..")) continue;
            foreach (var achado in Abrir(nomes[a], resto.Split('/', StringSplitOptions.RemoveEmptyEntries)))
                foreach (var f in Directory.Exists(achado) ? Listar(achado) : new[] { achado })
                {
                    string rel = f[(nomes[a].Length + 1)..].Replace('\\', '/'); if (l.ContainsKey(f)) continue;
                    total += new FileInfo(f).Length; if (l.Count >= MaxArquivos || total > MaxBytes) throw new Exception("O save deste jogo é grande demais para guardar");
                    l[f] = (a + "/" + rel, f);
                }
        }
        return l.Values.ToList();
    }
    static readonly EnumerationOptions Tudo = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
    static readonly EnumerationOptions Um = new() { IgnoreInaccessible = true, AttributesToSkip = 0 };
    static IEnumerable<string> Listar(string pasta) => Directory.EnumerateFiles(pasta, "*", Tudo);
    static IEnumerable<string> Abrir(string raiz, string[] partes, int i = 0)
    {
        if (i == partes.Length) { if (File.Exists(raiz) || Directory.Exists(raiz)) yield return raiz; yield break; }
        string p = partes[i];
        if (p.IndexOfAny(new[] { '*', '?', '[' }) < 0) { foreach (var x in Abrir(Path.Combine(raiz, p), partes, i + 1)) yield return x; yield break; }
        if (!Directory.Exists(raiz)) yield break;
        if (p == "**") { foreach (var x in Abrir(raiz, partes, i + 1)) yield return x; foreach (var d in Directory.EnumerateDirectories(raiz, "*", Tudo)) foreach (var x in Abrir(d, partes, i + 1)) yield return x; yield break; }
        var m = new Regex("^" + Regex.Escape(p).Replace("\\*", ".*").Replace("\\?", ".").Replace("\\[", "[").Replace("]", "]") + "$", RegexOptions.IgnoreCase);
        foreach (var e in Directory.EnumerateFileSystemEntries(raiz, "*", Um)) if (m.IsMatch(Path.GetFileName(e))) foreach (var x in Abrir(e, partes, i + 1)) yield return x;
    }

    static string Impressao(List<(string Apelido, string Real)> l)
    {
        var s = new StringBuilder(); foreach (var (a, r) in l.OrderBy(x => x.Apelido, StringComparer.OrdinalIgnoreCase)) { var f = new FileInfo(r); s.Append(a).Append('|').Append(f.Length).Append('|').Append(f.LastWriteTimeUtc.Ticks / TimeSpan.TicksPerSecond / 2).Append('\n'); }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.ToString())));
    }
    static Dictionary<string, Marca> Marcas() { try { return File.Exists(ArquivoMarcas) ? JsonSerializer.Deserialize<Dictionary<string, Marca>>(File.ReadAllText(ArquivoMarcas)) ?? new() : new(); } catch { return new(); } }
    static void Marcar(string id, string impressao) { var m = Marcas(); m[id] = new Marca { Impressao = impressao, Quando = DateTime.Now }; File.WriteAllText(ArquivoMarcas + ".tmp", JsonSerializer.Serialize(m)); File.Move(ArquivoMarcas + ".tmp", ArquivoMarcas, true); }

    // ---- versões guardadas ----
    static readonly Regex NomeDoZip = new(@"^(\d{4}-\d\d-\d\d \d\d\.\d\d\.\d\d) \((.+?)\)( antes de voltar)?\.zip$");
    public static List<Versao> Versoes(string nome)
    {
        var l = new List<Versao>(); if (Pasta == "") return l;
        try
        {
            string p = PastaDe(nome); if (!Directory.Exists(p)) return l;
            foreach (var f in new DirectoryInfo(p).GetFiles("*.zip")) { var m = NomeDoZip.Match(f.Name); if (m.Success && DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd HH.mm.ss", null, System.Globalization.DateTimeStyles.None, out var d)) l.Add(new Versao(f.Name, d, m.Groups[2].Value, m.Groups[3].Success, f.Length)); }
        }
        catch (Exception e) { Dados.Log("saves (versões): " + e.Message); }
        return l.OrderByDescending(v => v.Quando).ToList();
    }

    // O que a página do jogo mostra. novo: há um save mais novo, feito em outro PC
    public static object Estado(string id, string nome, string pastaDoJogo)
    {
        var r = Achar(id, nome); int n = 0; if (r != null) try { n = Arquivos(r, id, pastaDoJogo).Count; } catch { n = 1; }
        var v = Versoes(nome); var minha = Marcas().GetValueOrDefault(id)?.Quando ?? default; string pc = Pc; var fora = v.FirstOrDefault(x => !x.Seguranca);
        return new { tipo = "saves", id, conhece = r != null, tem = n > 0, pasta = Pasta, novo = fora != null && fora.Pc != pc && fora.Quando > minha ? fora.Arquivo : "", versoes = v.Take(12).Select(x => new { arquivo = x.Arquivo, quando = x.Quando, pc = x.Pc == pc ? "" : x.Pc, seguranca = x.Seguranca, tamanho = x.Tamanho }).ToList() };
    }
    static string Pc => Regex.Replace(Environment.MachineName, "[^\\w-]", "");

    // Guarda uma versão nova. Falso = nada mudou desde a última.
    public static async Task<bool> Fazer(string id, string nome, string pastaDoJogo, bool mesmoIgual = false, bool seguranca = false)
    {
        if (Pasta == "") return false; var r = Achar(id, nome); if (r == null) return false;
        await um.WaitAsync(); try { return FazerJa(r, id, nome, pastaDoJogo, mesmoIgual, seguranca); } finally { um.Release(); }
    }
    static bool FazerJa(Regra r, string id, string nome, string pastaDoJogo, bool mesmoIgual, bool seguranca)
    {
        var l = Arquivos(r, id, pastaDoJogo); if (l.Count == 0) return false;
        string marca = Impressao(l); if (!mesmoIgual && Marcas().GetValueOrDefault(id)?.Impressao == marca) return false;
        string p = PastaDe(nome), destino = Path.Combine(p, DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + " (" + Pc + ")" + (seguranca ? " antes de voltar" : "") + ".zip"), tmp = Path.Combine(Dados.Pasta, "save.tmp"); Directory.CreateDirectory(p);
        using (var z = new ZipArchive(File.Create(tmp), ZipArchiveMode.Create))
        {
            int n = 0; var mapa = new JsonObject();
            foreach (var (apelido, real) in l)
            {
                string dentro = "s/" + n++; mapa[dentro] = apelido; var e = z.CreateEntry(dentro, CompressionLevel.Optimal); e.LastWriteTime = File.GetLastWriteTime(real);
                using var de = new FileStream(real, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); using var para = e.Open(); de.CopyTo(para);
            }
            using var m = new StreamWriter(z.CreateEntry("covil.json").Open()); m.Write(new JsonObject { ["v"] = 1, ["id"] = id, ["nome"] = nome, ["arquivos"] = mapa }.ToJsonString());
        }
        File.Move(tmp, destino, true); Marcar(id, marca); Dados.Log("save guardado: " + nome + " (" + l.Count + " arquivos)");
        foreach (var velha in Versoes(nome).Where(v => v.Seguranca == seguranca).Skip(seguranca ? 3 : Guardar)) try { File.Delete(Path.Combine(p, velha.Arquivo)); } catch { }
        return true;
    }

    // Volta para uma versão. Antes, guarda o save atual, para dar para desfazer.
    public static async Task Voltar(string id, string nome, string pastaDoJogo, string arquivo)
    {
        if (!NomeDoZip.IsMatch(arquivo ?? "")) throw new Exception("Versão inválida"); var r = Achar(id, nome) ?? throw new Exception("Não sei onde este jogo guarda o save");
        await um.WaitAsync();
        try
        {
            string zip = Path.Combine(PastaDe(nome), arquivo); if (!File.Exists(zip)) throw new Exception("Esta versão ainda não chegou da nuvem");
            var nomes = Apelidos(pastaDoJogo); using var z = ZipFile.OpenRead(zip); JsonNode info; using (var s = z.GetEntry("covil.json")?.Open() ?? throw new Exception("Este arquivo não é um save do Covil")) info = JsonNode.Parse(s);
            var trocas = new List<(ZipArchiveEntry De, string Para)>();
            foreach (var (dentro, alvo) in info?["arquivos"] as JsonObject ?? new())
            {
                // Só escreve dentro das pastas conhecidas; caminho estranho no .zip é recusado
                string t = (string)alvo ?? "", a = nomes.Keys.FirstOrDefault(k => t.StartsWith(k + "/")); if (t.StartsWith("<base>/") && a == null) throw new Exception("Instale o jogo antes de voltar o save");
                string real = a == null ? "" : Path.GetFullPath(Path.Combine(nomes[a], t[(a.Length + 1)..].Replace('/', '\\')));
                if (a == null || !Processos.Dentro(real, nomes[a]) || !Combina(r, id, t) || z.GetEntry(dentro) is not { } e) throw new Exception("Este save tem um arquivo fora do lugar esperado");
                trocas.Add((e, real));
            }
            if (trocas.Count == 0) throw new Exception("Esta versão está vazia");
            FazerJa(r, id, nome, pastaDoJogo, true, true);
            foreach (var (_, real) in Arquivos(r, id, pastaDoJogo)) File.Delete(real); // já está na cópia de segurança
            foreach (var (e, para) in trocas) { Directory.CreateDirectory(Path.GetDirectoryName(para)!); e.ExtractToFile(para, true); }
            Marcar(id, Impressao(Arquivos(r, id, pastaDoJogo))); Dados.Log("save voltou: " + nome + ", " + arquivo);
        }
        finally { um.Release(); }
    }

    // O caminho do .zip é um dos lugares que a lista diz ser deste jogo?
    static bool Combina(Regra r, string id, string caminho)
    {
        string numero = id[(id.IndexOf(':') + 1)..];
        foreach (var p in r.p)
        {
            string x = p.Replace("<storeUserId>", "*").Replace("<storeGameId>", numero).Replace("<game>", r.d.FirstOrDefault() ?? r.n).Replace("<osUserName>", "*");
            if (Regex.IsMatch(caminho, "^" + Regex.Escape(x).Replace("\\*\\*", ".*").Replace("\\*", "[^/]*").Replace("\\?", "[^/]").Replace("\\[", "[") + "(/.*)?$", RegexOptions.IgnoreCase)) return true;
        }
        return false;
    }
}
