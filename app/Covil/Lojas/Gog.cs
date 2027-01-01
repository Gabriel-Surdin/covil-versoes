// GOG: conta, biblioteca, download e instalação, sem precisar do Galaxy.
// Usa os endereços da própria GOG com a identificação pública do Galaxy (a mesma que o Playnite e o Heroic usam).
// O jogo vem no instalador oficial, conferido pelo código que a GOG publica, e instala quieto na pasta escolhida.
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Covil.Lojas;

sealed class Gog : LojaDireta
{
    const string Cliente = "46899977096215655", Publico = "9d85c43b1482497dbbce61f6e4aa173a433796eeae2ca8c5f6129f2dc4de46d9"; // do Galaxy, iguais para todo mundo; não é segredo do Covil
    const string Volta = "https://embed.gog.com/on_login_success?origin=client";
    public override string Chave => "gog";
    public override string Nome => "GOG";

    static readonly HttpClient http = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = Timeout.InfiniteTimeSpan };
    static string ArquivoJogos => Path.Combine(Dados.Pasta, "gog.json");
    static string ArquivoAcesso => Path.Combine(Dados.Pasta, "gog.acesso");
    readonly SemaphoreSlim uma = new(1, 1);
    string acesso = ""; DateTime vence;

    public Gog()
    {
        Conectada = LerSegredo(ArquivoAcesso) != "";
        try
        {
            if (Conectada && File.Exists(ArquivoJogos) && JsonNode.Parse(File.ReadAllText(ArquivoJogos)) is JsonObject o)
            { Itens = o["jogos"].Deserialize<List<Item>>() ?? new(); Quando = (DateTime?)o["quando"]; PrecisaEntrar = (bool?)o["entrar"] ?? false; }
        }
        catch (Exception e) { Dados.Log("gog (ler): " + e.Message); }
    }

    void Gravar()
    {
        try { File.WriteAllText(ArquivoJogos + ".tmp", new JsonObject { ["quando"] = Quando, ["entrar"] = PrecisaEntrar, ["jogos"] = JsonSerializer.SerializeToNode(Itens) }.ToJsonString()); File.Move(ArquivoJogos + ".tmp", ArquivoJogos, true); }
        catch (Exception e) { Dados.Log("gog (gravar): " + e.Message); }
    }

    // ---- conta ----
    public override async Task<bool> Entrar(Form dona)
    {
        string fim = await Login.Abrir(dona, "GOG", Path.Combine(Dados.Pasta, "lojas", "gog"),
            End("auth.gog.com", "/auth?client_id=" + Cliente + "&redirect_uri=" + Uri.EscapeDataString(Volta) + "&response_type=code&layout=client2"), u => u.StartsWith("https://embed.gog.com/on_login_success") || Teste != "" && u.Contains("/on_login_success"));
        var m = Regex.Match(fim, "[?&]code=([^&]+)"); if (!m.Success) return false;
        if (!await Trocar("grant_type=authorization_code&code=" + m.Groups[1].Value + "&redirect_uri=" + Uri.EscapeDataString(Volta))) return false;
        Conectada = true; PrecisaEntrar = false; Quando = DateTime.Now; Gravar();
        return true;
    }

    public override void Sair()
    {
        acesso = ""; Itens = new(); Conectada = PrecisaEntrar = false; Quando = null;
        foreach (var a in new[] { ArquivoAcesso, ArquivoJogos }) try { File.Delete(a); } catch { }
        try { string p = Path.Combine(Dados.Pasta, "lojas", "gog"); if (Directory.Exists(p)) Directory.Delete(p, true); } catch (Exception e) { Dados.Log("gog (sair): " + e.Message); }
    }

    // Troca o código (ou a renovação) por um acesso novo. Falso = a GOG recusou; sem internet, dá erro.
    async Task<bool> Trocar(string pedido)
    {
        using var r = await http.GetAsync(End("auth.gog.com", "/token?client_id=" + Cliente + "&client_secret=" + Publico + "&" + pedido), Limite(40));
        if (r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) { Dados.Log("gog: a conta foi recusada (" + (int)r.StatusCode + ")"); return false; }
        r.EnsureSuccessStatusCode();
        var o = JsonNode.Parse(await r.Content.ReadAsStringAsync());
        string novo = (string)o?["access_token"], renova = (string)o?["refresh_token"]; if (string.IsNullOrEmpty(novo) || string.IsNullOrEmpty(renova)) return false;
        acesso = novo; vence = DateTime.UtcNow.AddSeconds(((double?)o["expires_in"] ?? 3600) - 120); GuardarSegredo(ArquivoAcesso, renova);
        return true;
    }

    async Task<string> Acesso()
    {
        await uma.WaitAsync();
        try
        {
            if (acesso != "" && DateTime.UtcNow < vence) return acesso;
            string renova = LerSegredo(ArquivoAcesso);
            if (renova != "" && await Trocar("grant_type=refresh_token&refresh_token=" + Uri.EscapeDataString(renova))) return acesso;
            PrecisaEntrar = Conectada; Gravar(); throw new Exception("A GOG pediu para entrar de novo");
        }
        finally { uma.Release(); }
    }

    static CancellationToken Limite(int seg) => new CancellationTokenSource(TimeSpan.FromSeconds(seg)).Token;

    async Task<JsonNode> Pedir(string url, bool comConta = true)
    {
        using var q = new HttpRequestMessage(HttpMethod.Get, url); q.Headers.UserAgent.ParseAdd("Covil/" + Regex.Match(Dados.Versao, @"^[\d.]+").Value);
        if (comConta) q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await Acesso());
        using var r = await http.SendAsync(q, Limite(40)); r.EnsureSuccessStatusCode();
        return JsonNode.Parse(await r.Content.ReadAsStringAsync());
    }

    // ---- biblioteca ----
    public override async Task<bool> Sincronizar(Action novidade)
    {
        if (!Conectada) return false;
        try
        {
            var velhos = Itens.ToDictionary(i => i.Id); var novos = new Dictionary<string, Item>();
            for (int pagina = 1, total = 1; pagina <= total && pagina <= 100; pagina++)
            {
                var o = await Pedir(End("embed.gog.com", "/account/getFilteredProducts?mediaType=1&sortBy=title&page=" + pagina));
                total = (int?)o?["totalPages"] ?? 1;
                foreach (var p in o?["products"] as JsonArray ?? new())
                {
                    string id = p?["id"]?.ToString() ?? "", nome = (string)p?["title"] ?? ""; if (!Regex.IsMatch(id, @"^\d+$") || nome == "") continue;
                    var i = velhos.GetValueOrDefault(id) ?? new Item { Id = id }; i.Nome = nome;
                    string arte = Imagem((string)p["image"]); if (i.Capa == "") i.Capa = arte == "" ? "" : arte + "_392.jpg"; if (i.Larga == "") i.Larga = arte == "" ? "" : arte + ".jpg";
                    novos[id] = i;
                }
            }
            Itens = novos.Values.ToList(); PrecisaEntrar = false; Quando = DateTime.Now; Gravar(); novidade();
            Dados.Log("gog: a conta tem " + Itens.Count + " jogos");
            int n = 0;
            foreach (var i in Itens.Where(i => !i.Visto).ToList())
            {
                await Detalhar(i); await Task.Delay(250); // sem pressa: é um serviço dos outros
                if (++n % 8 == 0) { Gravar(); novidade(); }
            }
            if (n > 0) { Gravar(); novidade(); }
            return true;
        }
        catch (Exception e) { Dados.Log("gog (biblioteca): " + e.Message); return false; }
    }

    static string Imagem(string u) => string.IsNullOrEmpty(u) ? "" : u.StartsWith("//") ? "https:" + u : u.StartsWith("https://") ? u : "";

    // Capa em pé, arte grande e estúdio, da página do jogo. Se faltar algo, fica a imagem da lista.
    async Task Detalhar(Item i)
    {
        try
        {
            var o = await Pedir(End("api.gog.com", "/v2/games/" + i.Id + "?locale=pt-BR"), false); var l = o?["_links"]; var e = o?["_embedded"];
            string Href(string k) => Imagem(((string)l?[k]?["href"] ?? "").Replace("_{formatter}", ""));
            if (Href("boxArtImage") is { Length: > 0 } c) i.Capa = c;
            if ((Href("galaxyBackgroundImage") is { Length: > 0 } g ? g : Href("backgroundImage")) is { Length: > 0 } b) i.Larga = b;
            i.Estudio = (string)(e?["developers"] as JsonArray)?.FirstOrDefault()?["name"] ?? "";
            if (DateTime.TryParse((string)e?["product"]?["globalReleaseDate"], out var d)) i.Ano = d.Year;
            i.Visto = true;
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { i.Visto = true; }
        catch (Exception e) { Dados.Log("gog (detalhe " + i.Id + "): " + e.Message); }
    }

    // ---- neste PC ----
    public override Dictionary<string, Posse> Instalados()
    {
        var d = new Dictionary<string, Posse>();
        foreach (var visao in new[] { RegistryView.Registry32, RegistryView.Registry64 })
            try
            {
                using var raiz = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, visao); using var k = raiz.OpenSubKey(@"SOFTWARE\GOG.com\Games"); if (k == null) continue;
                foreach (var nome in k.GetSubKeyNames())
                {
                    using var j = k.OpenSubKey(nome); string T(string v) => j?.GetValue(v) as string ?? "";
                    string id = T("gameID") is { Length: > 0 } g ? g : nome, pasta = T("path"), exe = T("exe");
                    if (!Regex.IsMatch(id, @"^\d+$") || !Directory.Exists(pasta) || T("dependsOn") != "") continue; // dependsOn: é uma expansão
                    if (exe != "" && !Path.IsPathRooted(exe)) exe = Path.Combine(pasta, exe);
                    string des = T("uninstallCommand").Trim('"'); if (des == "" || !File.Exists(des)) des = Path.Combine(pasta, "unins000.exe");
                    d[id] = new Posse(T("gameName"), pasta, exe, T("launchParam"), des, 0);
                }
            }
            catch (Exception e) { Dados.Log("gog (instalados): " + e.Message); }
        return d;
    }

    // ---- baixar e instalar ----
    async Task<JsonNode> Instalador(string id)
    {
        var o = await Pedir(End("api.gog.com", "/products/" + id + "?expand=downloads&locale=pt-BR"));
        var l = (o?["downloads"]?["installers"] as JsonArray ?? new()).Where(i => (string)i?["os"] == "windows").ToList();
        static JsonNode Melhor(List<JsonNode> l, params string[] linguas) => linguas.Select(x => l.FirstOrDefault(i => (string)i["language"] == x)).FirstOrDefault(i => i != null);
        var jogo = Melhor(l, "br", "pt", "en") ?? l.FirstOrDefault() ?? throw new Exception("Este jogo não tem instalador para Windows na GOG");
        // Em alguns jogos o português vem num pacote à parte: entra junto
        var pacote = Melhor((o["downloads"]["language_packs"] as JsonArray ?? new()).Where(i => (string)i?["os"] == "windows").ToList(), "br", "pt");
        var todos = new JsonArray(); foreach (var (de, extra) in new[] { (jogo, false), (pacote, true) }) foreach (var f in de?["files"] as JsonArray ?? new()) { var c = f.DeepClone(); c["pacote"] = extra; todos.Add(c); }
        return new JsonObject { ["files"] = todos };
    }
    static long Soma(JsonNode i) => (i["files"] as JsonArray ?? new()).Sum(f => (long?)f?["size"] ?? 0);
    public override async Task<(long, long)> Tamanho(string id) { long t = Soma(await Instalador(id)); return (t, t * 2); }

    static string Temp(Tarefa t) => Path.Combine(t.Pasta, ".covil-baixando", "gog_" + t.Numero);
    public override void LimparDownload(Tarefa t)
    {
        string p = Temp(t); if (Directory.Exists(p)) Directory.Delete(p, true);
        string pai = Path.GetDirectoryName(p); if (Directory.Exists(pai) && !Directory.EnumerateFileSystemEntries(pai).Any()) Directory.Delete(pai);
    }

    public override async Task Baixar(Tarefa t, CancellationToken parar)
    {
        var inst = await Instalador(t.Numero); var arquivos = inst["files"] as JsonArray ?? new(); string temp = Temp(t); Directory.CreateDirectory(temp);
        long feitos = 0; t.Total = Soma(inst); var prontos = new List<string>(); var pacotes = new List<string>();
        long jaTem = Directory.GetFiles(temp).Sum(f => new FileInfo(f).Length);
        if (new DriveInfo(Path.GetPathRoot(Path.GetFullPath(t.Pasta))!).AvailableFreeSpace < t.Total * 2 - jaTem) throw new Exception("Falta espaço no disco: libere " + Math.Ceiling((t.Total * 2 - jaTem) / 1073741824.0) + " GB ou escolha outra pasta");
        foreach (var f in arquivos)
        {
            parar.ThrowIfCancellationRequested();
            var link = await Pedir(Local((string)f["downlink"])); string url = Local((string)link?["downlink"]); var u = new Uri(url);
            if (u.Scheme != "https" && Teste == "") throw new Exception("A GOG mandou um endereço que não é seguro");
            string nome = Path.GetFileName(Uri.UnescapeDataString(u.AbsolutePath)); if (nome == "" || nome.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) throw new Exception("A GOG mandou um arquivo sem nome");
            string destino = Path.Combine(temp, nome);
            if (!File.Exists(destino))
            {
                await Arquivo(t, url, destino + ".parcial", feitos, parar);
                await Conferir(Local((string)link["checksum"]), destino + ".parcial", parar);
                File.Move(destino + ".parcial", destino);
            }
            feitos += new FileInfo(destino).Length; t.Baixado = feitos; ((bool)f["pacote"] ? pacotes : prontos).Add(destino);
        }
        string exe = prontos.FirstOrDefault(p => p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) ?? throw new Exception("O instalador da GOG não veio completo");
        parar.ThrowIfCancellationRequested();
        t.Estado = "instalando";
        string pasta = Path.Combine(t.Pasta, NomeDePasta(t.Nome, "GOG " + t.Numero));
        await Rodar(exe, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /DIR=\"" + pasta + "\"");
        if (!Instalados().ContainsKey(t.Numero)) throw new Exception("O instalador terminou, mas o jogo não apareceu");
        foreach (var p in pacotes.Where(p => p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))) { await Rodar(p, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /DIR=\"" + pasta + "\""); Dados.Log("gog: pacote em português instalado"); }
        try { LimparDownload(t); } catch (Exception e) { Dados.Log("gog (limpar): " + e.Message); }
    }
    static string Local(string u) => Teste != "" && u != null ? Regex.Replace(u, "^https://", Teste + "/") : u ?? "";

    // Continua de onde parou e tenta de novo quando a internet falha
    static async Task Arquivo(Tarefa t, string url, string destino, long antes, CancellationToken parar)
    {
        for (int tentativa = 0; ; tentativa++)
        {
            try
            {
                long tem = File.Exists(destino) ? new FileInfo(destino).Length : 0;
                using var q = new HttpRequestMessage(HttpMethod.Get, url); if (tem > 0) q.Headers.Range = new RangeHeaderValue(tem, null);
                using var r = await http.SendAsync(q, HttpCompletionOption.ResponseHeadersRead, parar).WaitAsync(TimeSpan.FromSeconds(60), parar);
                if (r.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && r.Content.Headers.ContentRange?.Length == tem) return; // já estava inteiro
                r.EnsureSuccessStatusCode(); if (r.StatusCode != HttpStatusCode.PartialContent) tem = 0;
                long esperado = tem + (r.Content.Headers.ContentLength ?? 0);
                using var de = await r.Content.ReadAsStreamAsync(parar); using var para = new FileStream(destino, tem > 0 ? FileMode.Append : FileMode.Create);
                var b = new byte[1 << 20]; int n;
                while ((n = await de.ReadAsync(b, parar).AsTask().WaitAsync(TimeSpan.FromSeconds(60), parar)) > 0) { await para.WriteAsync(b.AsMemory(0, n), parar); tem += n; t.Baixado = antes + tem; tentativa = 0; }
                if (r.Content.Headers.ContentLength != null && tem != esperado) throw new IOException("o download veio cortado");
                return;
            }
            catch (Exception e) when (!parar.IsCancellationRequested && e is IOException or HttpRequestException or TimeoutException && tentativa < 5) { Dados.Log("gog (tentando de novo): " + e.Message); await Task.Delay(3000 * (tentativa + 1), parar); }
        }
    }

    // A GOG publica o código (MD5) de cada arquivo; se não bater, joga fora e não instala
    static async Task Conferir(string url, string arquivo, CancellationToken parar)
    {
        if (string.IsNullOrEmpty(url)) return;
        string xml; try { xml = await http.GetStringAsync(url, parar); } catch (HttpRequestException) { return; } // nem todo arquivo tem
        var m = Regex.Match(xml, "md5=\"([0-9a-fA-F]{32})\""); if (!m.Success) return;
        using var f = File.OpenRead(arquivo);
        if (Convert.ToHexString(await MD5.HashDataAsync(f, parar)).Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)) return;
        f.Dispose(); File.Delete(arquivo); throw new Exception("O arquivo veio com defeito. Tente de novo");
    }
}
