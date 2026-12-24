// Jogos de fora das lojas: os que a pessoa aponta pelo programa e os que estão na pasta de avulsos (uma pasta por jogo).
// Só abre programas desta lista, guardada em avulsos.json. Tirar da biblioteca nunca apaga arquivo.
using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Covil.Lojas;

sealed class Avulsos : LojaPrograma
{
    public sealed class Um { public string Id { get; set; } = ""; public string Nome { get; set; } = ""; public string Exe { get; set; } = ""; public bool DaPasta { get; set; } }
    sealed class Lista { public List<Um> Jogos { get; set; } = new(); public HashSet<string> Fora { get; set; } = new(StringComparer.OrdinalIgnoreCase); }

    public override string Chave => "avulso"; public override string Nome => "Avulsos"; public override string Programa => "";
    static string Arquivo => Path.Combine(Dados.Pasta, "avulsos.json");
    readonly object trava = new(); readonly Lista lista = new(); string escolhido = "";

    public Avulsos()
    {
        try { if (File.Exists(Arquivo) && JsonSerializer.Deserialize<Lista>(File.ReadAllText(Arquivo)) is { } l) { lista.Jogos = l.Jogos; lista.Fora.UnionWith(l.Fora); } } catch (Exception e) { Dados.Log("avulsos: " + e.Message); }
    }
    void Gravar() { try { File.WriteAllText(Arquivo + ".tmp", JsonSerializer.Serialize(lista)); File.Move(Arquivo + ".tmp", Arquivo, true); } catch (Exception e) { Dados.Log("avulsos (gravar): " + e.Message); } }

    // Se o disco do jogo não está ligado, ele some da lista e volta sozinho depois
    public override Dictionary<string, Posse> Instalados()
    {
        lock (trava)
        {
            Procurar();
            Itens = lista.Jogos.Where(j => File.Exists(j.Exe)).Select(j => new Item { Id = j.Id, Nome = j.Nome }).ToList();
            return Itens.Select(i => lista.Jogos.First(j => j.Id == i.Id)).ToDictionary(j => j.Id, j => new Posse(j.Nome, PastaDe(j.Exe), j.Exe, "", "", 0));
        }
    }

    // A pasta do jogo: na pasta de avulsos, a de primeiro nível; fora dela, a do programa
    static string PastaDe(string exe)
    {
        string raiz = Ajustes.PastaAvulsos; if (raiz == "" || !Processos.Dentro(exe, raiz)) return Path.GetDirectoryName(exe);
        raiz = Path.GetFullPath(raiz).TrimEnd('\\'); string resto = Path.GetFullPath(exe)[(raiz.Length + 1)..]; int i = resto.IndexOf('\\'); return i < 0 ? Path.GetDirectoryName(exe) : Path.Combine(raiz, resto[..i]);
    }

    // ---- pasta de avulsos ----
    void Procurar()
    {
        string raiz = Ajustes.PastaAvulsos; bool mudou = lista.Jogos.RemoveAll(j => j.DaPasta && !File.Exists(j.Exe) && Directory.Exists(raiz)) > 0;
        if (raiz != "" && raiz == Ajustes.PadraoAvulsos && !Directory.Exists(raiz)) try { Directory.CreateDirectory(raiz); } catch (Exception e) { Dados.Log("avulsos (criar pasta): " + e.Message); }
        if (raiz != "" && Directory.Exists(raiz)) try
        {
            var ja = lista.Jogos.Select(j => PastaDe(j.Exe)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var d in new DirectoryInfo(raiz).GetDirectories().Where(d => !ja.Contains(d.FullName) && !lista.Fora.Contains(d.FullName) && (d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0).Take(40))
            {
                if (DateTime.Now - d.LastWriteTime < TimeSpan.FromSeconds(20) || Achar(d) is not { } exe) continue; // ainda copiando, ou não é jogo
                lista.Jogos.Add(new Um { Id = Novo(), Nome = Limpo(d.Name), Exe = exe, DaPasta = true }); mudou = true; Dados.Log("avulso achado: " + Limpo(d.Name));
            }
        }
        catch (Exception e) { Dados.Log("avulsos (pasta): " + e.Message); }
        if (mudou) Gravar();
    }
    static readonly Regex NaoJogo = new(@"^(unins|setup|install|vc_?redist|dxsetup|dxwebsetup|dotnet|ndp|physx|oalinst|ue\dprereq|crash|report|bugsplat|helper|cefprocess|qtwebengine|notification|easyanticheat|eac_|be_service|battleeye|unitycrashhandler|updater|update|patcher|config|settings|benchmark|redist|touchup|cleanup|activation|python|7z|ffmpeg)", RegexOptions.IgnoreCase),
        PastaFora = new(@"\\(_?commonredist|redist|redistributables?|directx|dotnet|vcredist|support|_+installer|installers?|tools|eac|easyanticheat|battleye)\\", RegexOptions.IgnoreCase);
    static string Simples(string s) => Regex.Replace(s, @"[^\p{L}\p{Nd}]", "").ToLowerInvariant();
    static string Achar(DirectoryInfo d)
    {
        string nd = Simples(d.Name), melhor = null; double nota = double.MinValue;
        foreach (var f in d.EnumerateFiles("*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true }))
        {
            string n = Path.GetFileNameWithoutExtension(f.Name); if (NaoJogo.IsMatch(n) || PastaFora.IsMatch(f.FullName)) continue; string s = Simples(n);
            double p = Math.Log(Math.Max(1, f.Length)) * 4 - (f.FullName[d.FullName.Length..].Split('\\').Length - 2) * 6;
            if (s != "" && nd != "" && (nd.StartsWith(s) || s.StartsWith(nd))) p += 60; if (Regex.IsMatch(n, "win64|shipping|x64", RegexOptions.IgnoreCase)) p += 8; if (n.Contains("launcher", StringComparison.OrdinalIgnoreCase)) p -= 10;
            if (p > nota) { nota = p; melhor = f.FullName; }
        }
        return melhor;
    }
    static string Limpo(string n)
    {
        string s = Regex.Replace(n, @"[\s._-]*\b(v|build|ver)\s*\d[\w.\-]*", "", RegexOptions.IgnoreCase); s = Regex.Replace(s, @"[._]+", " "); s = Regex.Replace(s, @"\b(portable|x64|win64)\b", "", RegexOptions.IgnoreCase); s = Regex.Replace(s, @"\s+", " ").Trim(' ', '-');
        return s.Length > 0 ? s[..Math.Min(80, s.Length)] : n;
    }
    static string Novo() => Guid.NewGuid().ToString("n")[..12];

    // ---- à mão ----
    // Devolve o nome sugerido. O programa escolhido fica guardado aqui: a página nunca manda um caminho.
    public string Escolher(string exe, IEnumerable<string> pastasDeJogos)
    {
        exe = Path.GetFullPath(exe); if (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) throw new Exception("Escolha o programa do jogo (um arquivo .exe)");
        string pasta = Path.GetDirectoryName(exe).TrimEnd('\\');
        // o Covil fecha e mede tudo o que está na pasta do jogo: ela precisa ser só dele
        var largas = new[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData }.Select(Environment.GetFolderPath).Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        if (largas.Any(l => string.Equals(l.TrimEnd('\\'), pasta, StringComparison.OrdinalIgnoreCase)) || Path.GetPathRoot(exe).TrimEnd('\\').Equals(pasta, StringComparison.OrdinalIgnoreCase) || string.Equals(pasta, Ajustes.PastaAvulsos.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) throw new Exception("Ponha o jogo numa pasta só dele e escolha de novo");
        if (Processos.Dentro(exe, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) || Processos.Dentro(exe, Dados.Programa)) throw new Exception("Esse programa não é um jogo");
        lock (trava) if (lista.Jogos.Any(j => string.Equals(j.Exe, exe, StringComparison.OrdinalIgnoreCase))) throw new Exception("Esse jogo já está na biblioteca");
        if (pastasDeJogos.Any(p => Processos.Dentro(exe, p))) throw new Exception("Esse jogo já está na biblioteca");
        escolhido = exe; string nome = ""; try { nome = (FileVersionInfo.GetVersionInfo(exe).ProductName ?? "").Trim(); } catch { }
        if (nome.Length < 2 || Regex.IsMatch(nome, "unreal|unity|bootstrap|microsoft|electron|^game$|launcher", RegexOptions.IgnoreCase)) { string d = pasta; while (Regex.IsMatch(Path.GetFileName(d), @"^(bin(aries)?|win(dows)?(64|32|noeditor)?|x64|x86|release|retail|game)$", RegexOptions.IgnoreCase) && Path.GetDirectoryName(d) is { } c) d = c; nome = Path.GetFileName(d); }
        return Limpo(nome);
    }
    public string Por(string nome)
    {
        nome = (nome ?? "").Trim(); if (escolhido == "" || nome == "") return ""; var u = new Um { Id = Novo(), Nome = nome[..Math.Min(80, nome.Length)], Exe = escolhido }; escolhido = "";
        lock (trava) { lista.Jogos.Add(u); Gravar(); } Dados.Log("avulso adicionado: " + u.Nome); return u.Id;
    }
    public void Renomear(string id, string nome) { nome = (nome ?? "").Trim(); lock (trava) if (nome != "" && lista.Jogos.FirstOrDefault(j => j.Id == id) is { } u) { u.Nome = nome[..Math.Min(80, nome.Length)]; Gravar(); } }
    public Um Tirar(string id) { lock (trava) { var u = lista.Jogos.FirstOrDefault(j => j.Id == id); if (u == null) return null; lista.Jogos.Remove(u); if (u.DaPasta) lista.Fora.Add(PastaDe(u.Exe)); Gravar(); return u; } }
    public void Devolver(Um u) { if (u == null) return; lock (trava) { if (lista.Jogos.All(j => j.Id != u.Id)) lista.Jogos.Add(u); lista.Fora.Remove(PastaDe(u.Exe)); Gravar(); } }
    public override Task Desinstalar(string id, Posse p) => throw new Exception("O Covil não apaga jogos avulsos");
}
