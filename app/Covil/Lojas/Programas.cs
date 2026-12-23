// Lojas que só funcionam pelo programa delas: Ubisoft Connect, EA app e Xbox. O Covil lê o que está neste PC, sem login,
// e pede ao programa para abrir, instalar ou tirar. A Ubisoft guarda no PC a biblioteca inteira; EA e Xbox, só os instalados.
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Win32;

namespace Covil.Lojas;

abstract class LojaPrograma : LojaDireta
{
    public override bool TemConta => false;
    public override bool BuscaArte => true;
    public override bool Presente => Itens.Count > 0 || Instalados().Count > 0;
    public override Task<bool> Entrar(Form dona) => Task.FromResult(false);
    public override void Sair() { }
    public override Task<bool> Sincronizar(Action novidade) { Quando = DateTime.Now; return Task.FromResult(true); }
    public override Task<(long, long)> Tamanho(string id) => throw new NotSupportedException();
    public override Task Baixar(Tarefa t, CancellationToken parar) => throw new NotSupportedException();
    public override void LimparDownload(Tarefa t) { }
    protected static IEnumerable<(string Nome, Func<string, string> Valor)> Chaves(string caminho)
    {
        var l = new List<(string, Func<string, string>)>();
        foreach (var visao in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            try
            {
                using var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, visao); using var k = raiz.OpenSubKey(caminho); if (k == null) continue;
                foreach (var n in k.GetSubKeyNames()) { using var j = k.OpenSubKey(n); var v = j?.GetValueNames().ToDictionary(x => x.ToLowerInvariant(), x => j.GetValue(x)?.ToString() ?? "") ?? new(); l.Add((n, x => v.GetValueOrDefault(x.ToLowerInvariant(), ""))); }
            }
            catch (Exception e) { Dados.Log("registro: " + e.Message); }
        return l;
    }
}

sealed class Ubisoft : LojaPrograma
{
    public override string Chave => "ubisoft";
    public override string Nome => "Ubisoft";
    public override string Programa => "o Ubisoft Connect";
    static string Cache => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ubisoft Game Launcher", "cache", "configuration", "configurations");
    const string Imagens = "https://ubistatic3-a.akamaihd.net/orbit/uplay_launcher_3_0/assets/";
    DateTime lido;

    void LerBiblioteca()
    {
        try
        {
            if (!File.Exists(Cache) || File.GetLastWriteTimeUtc(Cache) == lido) return; lido = File.GetLastWriteTimeUtc(Cache);
            byte[] b; using (var f = new FileStream(Cache, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { b = new byte[f.Length]; f.ReadExactly(b); }
            var jogos = new Dictionary<uint, Item>(); var fora = new HashSet<uint>();
            foreach (var (id, texto) in Registros(b))
            {
                var y = Yaml(texto); fora.UnionWith(y.Extras);
                if (y.Raiz.GetValueOrDefault("is_ulc") == "yes" || y.Raiz.GetValueOrDefault("is_ulc") == "true") { fora.Add(id); continue; }
                if (y.Raiz.ContainsKey("third_party_platform") || !y.Raiz.ContainsKey("start_game")) continue;
                string T(string k) => y.Raiz.GetValueOrDefault(k, "") is { Length: > 0 } v ? y.Textos.GetValueOrDefault(v, v) : "";
                string nome = Regex.Replace(T("name"), "[®™©]", "").Trim(); if (nome == "") continue;
                string I(string k) => T(k) is { Length: > 0 } v && Regex.IsMatch(v, @"^[\w.-]+\.(jpg|png)$") ? Imagens + v : "";
                jogos[id] = new Item { Id = id.ToString(), Nome = nome, Visto = true, Capa = I("thumb_image"), Larga = I("background_image"), Abrir = "uplay://launch/" + id + "/0" };
            }
            Itens = jogos.Where(j => !fora.Contains(j.Key)).Select(j => j.Value).ToList(); Dados.Log("ubisoft: " + Itens.Count + " jogos na biblioteca");
        }
        catch (Exception e) { Dados.Log("ubisoft (biblioteca): " + e.Message); }
    }

    // O arquivo é uma lista de (1: número do jogo, 2: número da instalação, 3: texto com a ficha)
    static IEnumerable<(uint Id, string Texto)> Registros(byte[] b)
    {
        int i = 0; ulong Num(ref int p, int fim) { ulong v = 0; for (int s = 0; p < fim && s < 64; s += 7) { byte x = b[p++]; v |= (ulong)(x & 127) << s; if (x < 128) break; } return v; }
        while (i < b.Length)
        {
            ulong c = Num(ref i, b.Length); if ((c & 7) == 0) { Num(ref i, b.Length); continue; }
            if ((c & 7) != 2) yield break;
            int tam = (int)Math.Min(Num(ref i, b.Length), (ulong)(b.Length - i)), fim = i + tam; uint id = 0; string texto = "";
            while (c >> 3 == 1 && i < fim)
            {
                ulong d = Num(ref i, fim);
                if ((d & 7) == 0) { ulong v = Num(ref i, fim); if (d >> 3 == 1) id = (uint)v; }
                else if ((d & 7) == 2) { int n = (int)Math.Min(Num(ref i, fim), (ulong)(fim - i)); if (d >> 3 == 3) texto = Encoding.UTF8.GetString(b, i, n); i += n; }
                else break;
            }
            i = fim; if (id > 0 && texto != "") yield return (id, texto);
        }
    }

    // A ficha é um YAML simples: interessam as chaves de "root", os extras dele e os textos padrão
    static (Dictionary<string, string> Raiz, Dictionary<string, string> Textos, HashSet<uint> Extras) Yaml(string t)
    {
        var raiz = new Dictionary<string, string>(); var textos = new Dictionary<string, string>(); var extras = new HashSet<uint>(); string bloco = "", sub = "";
        foreach (var bruta in t.Split('\n'))
        {
            string l = bruta.TrimEnd('\r', ' '); int recuo = l.Length - l.TrimStart().Length; l = l.Trim(); if (l == "" || l[0] == '#') continue;
            var m = Regex.Match(l, @"^(- )?([\w ]+?):(?:\s+(.*))?$"); string k = m.Groups[2].Value, v = m.Groups[3].Value.Trim().Trim('"', '\'');
            if (recuo == 0 && m.Success && !m.Groups[1].Success) { bloco = k; sub = ""; continue; }
            if (bloco == "root") { if (recuo == 2 && m.Success && !m.Groups[1].Success) { sub = k; raiz.TryAdd(k, v); } else if (sub == "addons" && k == "id" && uint.TryParse(v, out var x)) extras.Add(x); }
            else if (bloco == "localizations" && m.Success) { if (recuo == 2) sub = k; else if (sub == "default") textos.TryAdd(k, v); }
        }
        return (raiz, textos, extras);
    }

    public override Dictionary<string, Posse> Instalados()
    {
        LerBiblioteca(); var d = new Dictionary<string, Posse>();
        foreach (var (id, v) in Chaves(@"SOFTWARE\Ubisoft\Launcher\Installs"))
        {
            string pasta = v("InstallDir").Replace('/', '\\').TrimEnd('\\'); if (!Regex.IsMatch(id, @"^\d+$") || !Directory.Exists(pasta)) continue;
            d[id] = new Posse(Path.GetFileName(pasta), pasta, "", "", "", 0, "uplay://launch/" + id + "/0");
        }
        return d;
    }
    public override bool Pedir(string acao, Item i) => Abrir("uplay://" + (acao == "desinstalar" ? "uninstall/" : "install/") + i.Id);
    public override Task Desinstalar(string id, Posse p) { Abrir("uplay://uninstall/" + id); throw new Exception("Confirme no Ubisoft Connect"); }
}

sealed class Ea : LojaPrograma
{
    public override string Chave => "ea";
    public override string Nome => "EA";
    public override string Programa => "o EA app";
    public override Dictionary<string, Posse> Instalados()
    {
        var d = new Dictionary<string, Posse>(); var pastas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (nome, v) in Chaves(@"SOFTWARE\EA Games").Concat(Chaves(@"SOFTWARE\Electronic Arts")))
            try
            {
                string pasta = (v("Install Dir") is { Length: > 0 } a ? a : v("InstallDir")).TrimEnd('\\'), xml = Path.Combine(pasta, "__Installer", "installerdata.xml");
                if (pasta == "" || !File.Exists(xml) || !pastas.Add(pasta)) continue; // sem esse arquivo não é jogo
                var x = XDocument.Load(xml); var ids = x.Descendants().Where(e => e.Name.LocalName == "contentID").Select(e => e.Value.Trim()).Where(e => Regex.IsMatch(e, @"^[\w.:@-]+$")).ToList(); if (ids.Count == 0) continue;
                string titulo = v("DisplayName") is { Length: > 0 } t ? t : x.Descendants().FirstOrDefault(e => e.Name.LocalName == "gameTitle")?.Value ?? nome;
                d[Regex.Replace(ids[0], @"[^\w.-]", "_")] = new Posse(Regex.Replace(titulo, "[®™©]", "").Trim(), pasta, "", "", "", 0, "origin2://game/launch?offerIds=" + string.Join(",", ids));
            }
            catch (Exception e) { Dados.Log("ea (" + nome + "): " + e.Message); }
        return d;
    }
    public override Task Desinstalar(string id, Posse p) { Abrir("origin2://library/open"); throw new Exception("Desinstale pelo EA app"); }
}

sealed class Xbox : LojaPrograma
{
    public override string Chave => "xbox";
    public override string Nome => "Xbox";
    public override string Programa => "o app Xbox";
    Dictionary<string, Posse> guardado = new(); DateTime quando; readonly object trava = new();
    public override Dictionary<string, Posse> Instalados()
    {
        lock (trava)
        {
            if (DateTime.Now - quando < TimeSpan.FromMinutes(2)) return guardado; // perguntar ao Windows é demorado
            var d = new Dictionary<string, Posse>();
            try
            {
                foreach (var p in new Windows.Management.Deployment.PackageManager().FindPackagesForUser(""))
                    try
                    {
                        if (p.IsFramework || p.IsResourcePackage) continue;
                        string pasta = p.EffectivePath, cfg = Path.Combine(pasta, "MicrosoftGame.config"); if (!File.Exists(cfg)) continue; // só jogo tem esse arquivo
                        var x = XDocument.Load(cfg); string A(string el, string at) => x.Descendants().FirstOrDefault(e => e.Name.LocalName == el)?.Attribute(at)?.Value ?? "";
                        string app = A("Executable", "Id") is { Length: > 0 } i ? i : "Game", nome = A("ShellVisuals", "DefaultDisplayName"); if (nome == "" || nome.StartsWith("ms-resource")) nome = p.DisplayName; if (string.IsNullOrWhiteSpace(nome)) continue;
                        d[p.Id.FamilyName] = new Posse(Regex.Replace(nome, "[®™©]", "").Trim(), pasta, "", "", "", 0, "shell:AppsFolder\\" + p.Id.FamilyName + "!" + app);
                    }
                    catch (Exception e) { Dados.Log("xbox: " + e.Message); }
            }
            catch (Exception e) { Dados.Log("xbox (lista): " + e.Message); }
            quando = DateTime.Now; return guardado = d;
        }
    }
    public override Task Desinstalar(string id, Posse p) { Abrir("ms-settings:appsfeatures"); throw new Exception("Procure o jogo na lista do Windows para desinstalar"); }
}
