// Epic Games: conta, biblioteca, download, instalação e atualização pelo legendary, sem o programa da Epic.
// Jogos que a pessoa já instalou pelo programa da Epic também aparecem e abrem por ele.
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Covil.Lojas;

sealed class Epic : LojaDireta
{
    public override string Chave => "epic";
    public override string Nome => "Epic";
    public static string Acesso => Path.Combine(Dados.Pasta, "epic"); // aqui o legendary guarda a conta e a lista de instalados
    static string ArquivoJogos => Path.Combine(Dados.Pasta, "epic.json");
    static string ArquivoConta => Path.Combine(Acesso, "user.json");

    public Epic()
    {
        Conectada = File.Exists(ArquivoConta);
        try
        {
            if (Conectada && File.Exists(ArquivoJogos) && JsonNode.Parse(File.ReadAllText(ArquivoJogos)) is JsonObject o)
            { Itens = o["jogos"].Deserialize<List<Item>>() ?? new(); Quando = (DateTime?)o["quando"]; PrecisaEntrar = (bool?)o["entrar"] ?? false; }
        }
        catch (Exception e) { Dados.Log("epic (ler): " + e.Message); }
    }

    void Gravar()
    {
        try { File.WriteAllText(ArquivoJogos + ".tmp", new JsonObject { ["quando"] = Quando, ["entrar"] = PrecisaEntrar, ["jogos"] = JsonSerializer.SerializeToNode(Itens) }.ToJsonString()); File.Move(ArquivoJogos + ".tmp", ArquivoJogos, true); }
        catch (Exception e) { Dados.Log("epic (gravar): " + e.Message); }
    }

    // ---- conta ----
    public override async Task<bool> Entrar(Form dona)
    {
        // Página oficial; depois do login a Epic mostra um código de uso único, que o legendary troca pelo acesso
        string codigo = End("www.epicgames.com", "/id/api/redirect?clientId=34a02cf8f4414e29b15921876da36f9a&responseType=code");
        string fim = await Login.Abrir(dona, "Epic", Path.Combine(Dados.Pasta, "lojas", "epic"), End("www.epicgames.com", "/id/login?redirectUrl=" + Uri.EscapeDataString(codigo)),
            u => false, u => u.Contains("/id/api/redirect"), t => Regex.Match(t, "\"authorizationCode\"\\s*:\\s*\"([0-9a-zA-Z]+)\"").Groups[1].Value);
        if (fim == "") return false;
        Directory.CreateDirectory(Acesso);
        await Task.Run(async () => { if (File.Exists(ArquivoConta)) await Ferramenta.Rodar("legendary", 60, "auth", "--delete"); await Ferramenta.Rodar("legendary", 90, "auth", "--code", fim); });
        if (!File.Exists(ArquivoConta)) throw new Exception("a Epic não aceitou o código");
        Conectada = true; PrecisaEntrar = false; Quando = DateTime.Now; Gravar();
        return true;
    }

    public override void Sair()
    {
        // só a conta: a lista do que está instalado fica, para os jogos continuarem abrindo
        Itens = new(); Conectada = PrecisaEntrar = false; Quando = null;
        foreach (var a in new[] { ArquivoConta, ArquivoJogos }) try { File.Delete(a); } catch { }
        try { string p = Path.Combine(Dados.Pasta, "lojas", "epic"); if (Directory.Exists(p)) Directory.Delete(p, true); } catch (Exception e) { Dados.Log("epic (sair): " + e.Message); }
    }

    // ---- biblioteca ----
    public override async Task<bool> Sincronizar(Action novidade)
    {
        if (!Conectada) return false;
        try
        {
            var r = await Ferramenta.Rodar("legendary", 400, "list-games", "--csv", "--third-party");
            if (r.Codigo != 0) { if (r.Erro.Contains("Login failed")) { PrecisaEntrar = true; Gravar(); } Dados.Log("epic: a lista não veio (" + r.Codigo + ")"); return false; }
            var novos = new List<Item>();
            foreach (var linha in r.Saida.Split('\n').Skip(1))
            {
                var c = linha.TrimEnd('\r').Split(','); if (c.Length < 4 || c[^1] == "True" || !Regex.IsMatch(c[0], "^[A-Za-z0-9._-]+$")) continue; // última coluna: é expansão
                if (Ficha(c[0]) is { } i) novos.Add(i);
            }
            if (novos.Count == 0 && Itens.Count > 0) return false; // resposta estranha: fica com a lista anterior
            Itens = novos; PrecisaEntrar = false; Quando = DateTime.Now; Gravar(); Dados.Log("epic: a conta tem " + Itens.Count + " jogos"); novidade();
            return true;
        }
        catch (Exception e) { Dados.Log("epic (biblioteca): " + e.Message); return false; }
    }

    // O legendary guarda um arquivo por jogo, com nome, imagens e estúdio
    static Item Ficha(string app)
    {
        try
        {
            string a = Path.Combine(Acesso, "metadata", app + ".json"); if (!File.Exists(a)) return null;
            var g = JsonNode.Parse(File.ReadAllText(a)); var m = g?["metadata"];
            var tipos = (m?["categories"] as JsonArray ?? new()).Select(x => (string)x?["path"]).ToHashSet();
            if (!tipos.Contains("games") || tipos.Contains("digitalextras") || tipos.Contains("addons") || m["mainGameItem"] != null) return null;
            string Img(params string[] quais) { foreach (var q in quais) if ((m["keyImages"] as JsonArray ?? new()).FirstOrDefault(k => (string)k?["type"] == q)?["url"] is JsonNode u) return (string)u; return ""; }
            string capa = Img("DieselGameBoxTall", "OfferImageTall"), larga = Img("DieselGameBox", "OfferImageWide", "DieselStoreFrontWide"), fora = (string)(m["customAttributes"]?["ThirdPartyManagedApp"]?["value"] ?? m["customAttributes"]?["ThirdPartyManagedProvider"]?["value"]) ?? "";
            return new Item
            {
                Id = app, Nome = ((string)g["app_title"] ?? (string)m["title"] ?? app).Trim(), Estudio = (string)m["developer"] ?? "", Visto = true, Fora = fora,
                Capa = capa == "" || capa.Contains('?') ? capa : capa + "?h=900&w=675&resize=1", Larga = larga == "" || larga.Contains('?') ? larga : larga + "?h=1080&w=1920&resize=1",
                Abrir = Link((string)m["namespace"], (string)m["id"], app)
            };
        }
        catch (Exception e) { Dados.Log("epic (ficha " + app + "): " + e.Message); return null; }
    }
    static string Link(string espaco, string item, string app) => "com.epicgames.launcher://apps/" + (string.IsNullOrEmpty(espaco) || string.IsNullOrEmpty(item) ? "" : Uri.EscapeDataString(espaco + ":" + item + ":")) + Uri.EscapeDataString(app);
    public override string Programa => "o app da Epic";
    public override bool Pedir(string acao, Item i) => Abrir(i.Abrir + (acao == "instalar" ? "?action=install" : "?action=launch&silent=true"));

    // ---- neste PC ----
    static JsonObject Lista() { try { string a = Path.Combine(Acesso, "installed.json"); return File.Exists(a) ? JsonNode.Parse(File.ReadAllText(a)) as JsonObject ?? new() : new(); } catch { return new(); } }
    public override Dictionary<string, Posse> Instalados()
    {
        var d = new Dictionary<string, Posse>();
        foreach (var (app, j) in Lista())
        {
            string pasta = (string)j?["install_path"] ?? ""; if ((bool?)j?["is_dlc"] == true || !Directory.Exists(pasta)) continue;
            d[app] = new Posse((string)j["title"] ?? app, pasta, "", "", "", (long?)j["install_size"] ?? 0);
        }
        try // o que o programa da Epic instalou
        {
            string m = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
            if (Directory.Exists(m)) foreach (var a in Directory.GetFiles(m, "*.item"))
                try
                {
                    var j = JsonNode.Parse(File.ReadAllText(a)); string app = (string)j?["AppName"] ?? "", pasta = (string)j?["InstallLocation"] ?? "";
                    if (app == "" || d.ContainsKey(app) || !Directory.Exists(pasta) || (string)j["MainGameAppName"] is { Length: > 0 } dono && dono != app || !(j["AppCategories"] as JsonArray ?? new()).Any(c => (string)c == "games")) continue;
                    d[app] = new Posse((string)j["DisplayName"] ?? app, pasta, "", "", "", (long?)j["InstallSize"] ?? 0, Link((string)j["CatalogNamespace"], (string)j["CatalogItemId"], app) + "?action=launch&silent=true");
                }
                catch (Exception e) { Dados.Log("epic (instalado): " + e.Message); }
        }
        catch { }
        return d;
    }

    public override async Task Jogar(string id, Posse p)
    {
        if (p.Abrir != "") { await base.Jogar(id, p); return; }
        if (await Ferramenta.Abrir("legendary", "launch", id, "--skip-version-check") == 0) return;
        if (await Ferramenta.Abrir("legendary", "launch", id, "--offline") != 0) throw new Exception("A Epic não deixou o jogo abrir. Confira a internet e tente de novo");
    }

    // ---- baixar, atualizar, tirar ----
    public override async Task<(long, long)> Tamanho(string id)
    {
        var r = await Ferramenta.Rodar("legendary", 120, "info", id, "--json"); int i = r.Saida.IndexOf('{'); if (i < 0) throw new Exception("A Epic não informou o tamanho agora");
        var m = JsonNode.Parse(r.Saida[i..])?["manifest"]; long baixa = (long?)m?["download_size"] ?? 0, disco = (long?)m?["disk_size"] ?? 0;
        if (baixa == 0) throw new Exception("Este jogo não pode ser baixado pelo Covil");
        return (baixa, Math.Max(baixa, disco) + (1L << 30));
    }

    static string Destino(Tarefa t) => Path.Combine(t.Pasta, NomeDePasta(t.Nome, t.Numero));
    public override async Task Baixar(Tarefa t, CancellationToken parar)
    {
        if (!t.Atualizar && t.Total == 0) { t.Total = (await Tamanho(t.Numero)).Item1; t.Nova = !Directory.Exists(Destino(t)); }
        string motivo = ""; bool acabou = false; double maior = 0;
        void Linha(string l)
        {
            if (Regex.Match(l, @"Progress: ([\d.]+)%") is { Success: true } p) { maior = Math.Max(maior, double.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture)); t.Baixado = (long)(t.Total * maior / 100); }
            else if (Regex.Match(l, @"Download size: ([\d.]+) MiB") is { Success: true } s && t.Atualizar) t.Total = (long)(double.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture) * 1048576);
            else if (l.Contains("Finished installation") || l.Contains("already up to date", StringComparison.OrdinalIgnoreCase)) acabou = true;
            else if (Regex.Match(l, @"(?:! Failure:|ERROR:|CRITICAL:)\s*(.+)") is { Success: true } e) motivo = e.Groups[1].Value;
        }
        Directory.CreateDirectory(t.Pasta);
        await Ferramenta.Longo("legendary", Linha, parar, t.Atualizar ? new[] { "-y", "update", t.Numero, "--skip-sdl", "--skip-dlcs" } : new[] { "-y", "install", t.Numero, "--base-path", t.Pasta, "--game-folder", NomeDePasta(t.Nome, t.Numero), "--skip-sdl", "--with-dlcs" });
        if (Lista()[t.Numero] is not JsonObject j || !acabou)
        {
            Dados.Log("epic (baixar): " + motivo);
            throw new Exception(motivo.Contains("space", StringComparison.OrdinalIgnoreCase) ? "Falta espaço no disco" : motivo.Contains("Login", StringComparison.OrdinalIgnoreCase) ? "A Epic pediu para entrar de novo" : motivo.Contains("third-party") ? "Este jogo instala pelo programa de outra loja" : "A internet ou a Epic falhou");
        }
        Atualizar.Remove(t.Numero); t.Estado = "instalando";
        // Peça que o jogo pede na primeira vez (ex.: Visual C++). Se não der, o jogo pode abrir mesmo assim.
        if (!t.Atualizar && j["prereq_info"] is JsonObject q && (string)q["path"] is { Length: > 0 } peca)
        {
            string pasta = (string)j["install_path"] ?? "", exe = Path.Combine(pasta, peca);
            if (Processos.Dentro(exe, pasta) && File.Exists(exe)) try { await Rodar(exe, (string)q["args"] ?? ""); } catch (Exception e) { Dados.Log("epic (peça extra): " + e.Message); }
        }
    }

    // Só apaga a pasta que este download criou, e só se o jogo não chegou a ficar instalado
    public override void LimparDownload(Tarefa t)
    {
        if (t.Atualizar || !t.Nova || Lista()[t.Numero] != null) return;
        string p = Destino(t); if (Processos.Dentro(p, t.Pasta) && Directory.Exists(p)) Directory.Delete(p, true);
        try { File.Delete(Path.Combine(Acesso, "tmp", t.Numero + ".resume")); } catch { }
    }

    public override async Task Desinstalar(string id, Posse p)
    {
        if (p.Abrir != "") { Abrir("com.epicgames.launcher://apps"); throw new Exception("Este jogo foi instalado pelo app da Epic. Desinstale por ele"); }
        await Ferramenta.Rodar("legendary", 900, "-y", "uninstall", id);
        if (Lista()[id] != null) throw new Exception("Não consegui desinstalar. Feche o jogo e tente de novo");
    }

    public override async Task ConferirAtualizacoes()
    {
        if (!Conectada || Lista().Count == 0) return;
        var r = await Ferramenta.Rodar("legendary", 200, "list-installed", "--check-updates", "--tsv"); if (r.Codigo != 0) return;
        Atualizar = r.Saida.Split('\n').Skip(1).Select(l => l.TrimEnd('\r').Split('\t')).Where(c => c.Length >= 5 && c[4] == "True").Select(c => c[0]).ToHashSet();
    }
}
