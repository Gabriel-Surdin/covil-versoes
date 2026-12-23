// Prime Gaming (Amazon Games): conta, biblioteca, download, instalação e atualização pelo nile, sem o programa da Amazon.
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Covil.Lojas;

sealed class Prime : LojaDireta
{
    public override string Chave => "prime";
    public override string Nome => "Prime";
    public override bool BuscaArte => true;
    public static string Acesso => Path.Combine(Dados.Pasta, "prime");
    static string Arq(string n) => Path.Combine(Acesso, "nile", n); // o nile grava numa subpasta com o nome dele
    static string ArquivoQuando => Path.Combine(Dados.Pasta, "prime.json");
    static JsonNode Ler(string n) { try { return File.Exists(Arq(n)) ? JsonNode.Parse(File.ReadAllText(Arq(n))) : null; } catch { return null; } }
    static bool TemUsuario => !string.IsNullOrEmpty((string)Ler("current_user.json")?["user_id"]);

    public Prime()
    {
        try { Conectada = TemUsuario; if (!Conectada) return; LerItens(); if (File.Exists(ArquivoQuando)) Quando = (DateTime?)JsonNode.Parse(File.ReadAllText(ArquivoQuando))?["quando"]; }
        catch (Exception e) { Dados.Log("prime (ler): " + e.Message); }
    }

    void LerItens()
    {
        var l = new List<Item>();
        foreach (var e in Ler("library.json") as JsonArray ?? new())
        {
            var p = e?["product"]; string id = (string)p?["id"] ?? "", nome = (string)p?["title"] ?? ""; if (id == "" || nome == "" || !Regex.IsMatch(id, @"^[\w.-]+$")) continue;
            var d = p["productDetail"]?["details"]; string Img(JsonNode n) => (string)n is { } u && u.StartsWith("https://") ? u : "";
            l.Add(new Item { Id = id, Nome = nome, Visto = true, Estudio = (string)d?["developer"] ?? "", Capa = Img(p["productDetail"]?["iconUrl"]), Larga = Img(d?["backgroundUrl1"]) is { Length: > 0 } b ? b : Img(d?["backgroundUrl2"]), Ano = DateTime.TryParse((string)d?["releaseDate"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var a) ? a.Year : 0 });
        }
        Itens = l.GroupBy(i => i.Id).Select(g => g.First()).ToList();
    }

    public override async Task<bool> Entrar(Form dona)
    {
        Directory.CreateDirectory(Acesso);
        var r = await Task.Run(() => Ferramenta.Rodar("nile", 60, "auth", "--login", "--non-interactive")); int i = r.Saida.IndexOf('{'); if (i < 0) throw new Exception("o login não começou");
        var o = JsonNode.Parse(r.Saida[i..]); string url = (string)o?["url"]; if (string.IsNullOrEmpty(url)) return false;
        string fim = await Login.Abrir(dona, "Amazon", Path.Combine(Dados.Pasta, "lojas", "prime"), url, u => u.Contains("openid.oa2.authorization_code="));
        var m = Regex.Match(fim, "openid\\.oa2\\.authorization_code=([^&]+)"); if (!m.Success) return false;
        await Task.Run(() => Ferramenta.Rodar("nile", 240, "register", "--code", Uri.UnescapeDataString(m.Groups[1].Value), "--client-id", (string)o["client_id"], "--code-verifier", (string)o["code_verifier"], "--serial", (string)o["serial"]));
        if (!TemUsuario) throw new Exception("a Amazon não aceitou o código");
        Conectada = true; PrecisaEntrar = false; LerItens();
        return true;
    }

    public override void Sair()
    {
        Itens = new(); Conectada = PrecisaEntrar = false; Quando = null;
        _ = Task.Run(async () =>
        {
            try { await Ferramenta.Rodar("nile", 60, "auth", "--logout"); } catch { }
            try { foreach (var a in Directory.GetFiles(Path.Combine(Acesso, "nile"))) if (Path.GetFileName(a) != "installed.json") File.Delete(a); } catch (Exception e) { Dados.Log("prime (sair): " + e.Message); } // os jogos instalados continuam na lista
        });
        try { File.Delete(ArquivoQuando); string p = Path.Combine(Dados.Pasta, "lojas", "prime"); if (Directory.Exists(p)) Directory.Delete(p, true); } catch (Exception e) { Dados.Log("prime (sair): " + e.Message); }
    }

    public override async Task<bool> Sincronizar(Action novidade)
    {
        if (!Conectada) return false;
        try
        {
            var r = await Ferramenta.Rodar("nile", 400, "library", "sync", "--force");
            if (Regex.IsMatch(r.Erro, "Failed to refresh the token <Response")) { PrecisaEntrar = true; return false; }
            if (r.Codigo != 0) { Dados.Log("prime: a lista não veio (" + r.Codigo + ")"); return false; }
            LerItens(); PrecisaEntrar = false; Quando = DateTime.Now; File.WriteAllText(ArquivoQuando, new JsonObject { ["quando"] = Quando }.ToJsonString());
            Dados.Log("prime: a conta tem " + Itens.Count + " jogos"); novidade();
            return true;
        }
        catch (Exception e) { Dados.Log("prime (biblioteca): " + e.Message); return false; }
    }

    static JsonNode Instalado(string id) => (Ler("installed.json") as JsonArray ?? new()).FirstOrDefault(j => (string)j?["id"] == id);
    public override Dictionary<string, Posse> Instalados()
    {
        var d = new Dictionary<string, Posse>();
        foreach (var j in Ler("installed.json") as JsonArray ?? new())
        {
            string id = (string)j?["id"] ?? "", pasta = (string)j?["path"] ?? ""; if (id == "" || !Directory.Exists(pasta)) continue;
            d[id] = new Posse(Itens.FirstOrDefault(i => i.Id == id)?.Nome ?? Path.GetFileName(pasta.TrimEnd('\\', '/')), pasta, "", "", "", (long?)j["size"] ?? 0);
        }
        return d;
    }

    public override async Task Jogar(string id, Posse p) { if (await Ferramenta.Abrir("nile", "launch", id) != 0) throw new Exception("Não consegui abrir este jogo"); }

    public override async Task<(long, long)> Tamanho(string id)
    {
        var r = await Ferramenta.Rodar("nile", 120, "install", "--info", "--json", id); int i = r.Saida.IndexOf('{'); long t = i < 0 ? 0 : (long?)JsonNode.Parse(r.Saida[i..])?["download_size"] ?? 0;
        if (t == 0) throw new Exception("A Amazon não informou o tamanho agora");
        return (t, t + (1L << 30));
    }

    static string Destino(Tarefa t) => Path.Combine(t.Pasta, NomeDePasta(t.Nome, t.Numero));
    public override async Task Baixar(Tarefa t, CancellationToken parar)
    {
        if (!t.Atualizar && t.Total == 0) { t.Total = (await Tamanho(t.Numero)).Item1; t.Nova = !Directory.Exists(Destino(t)); }
        string motivo = ""; bool acabou = false; var antes = (string)Instalado(t.Numero)?["version"];
        void Linha(string l)
        {
            if (Regex.Match(l, @"Progress: [\d.]+ (\d+)/(\d+)") is { Success: true } p) { t.Total = Math.Max(1, long.Parse(p.Groups[2].Value)); t.Baixado = Math.Min(t.Total, long.Parse(p.Groups[1].Value)); }
            else if (l.Contains("Download complete") || l.Contains("up to date")) acabou = true;
            else if (Regex.Match(l, @"(?:ERROR|CRITICAL)[^:]*:\s*(.+)") is { Success: true } e) motivo = e.Groups[1].Value;
            else if (l.Contains("Checksum error")) motivo = "Checksum";
        }
        Directory.CreateDirectory(t.Pasta);
        await Ferramenta.Longo("nile", Linha, parar, t.Atualizar ? new[] { "update", t.Numero } : new[] { "install", "--path", Destino(t), t.Numero });
        if (Instalado(t.Numero) == null || !acabou || motivo != "")
        {
            Dados.Log("prime (baixar): " + motivo);
            throw new Exception(motivo.Contains("space") ? "Falta espaço no disco" : motivo == "Checksum" ? "Um arquivo veio com defeito. Tente de novo" : "A internet ou a Amazon falhou");
        }
        Atualizar.Remove(t.Numero);
    }

    public override void LimparDownload(Tarefa t)
    {
        if (t.Atualizar || !t.Nova || Instalado(t.Numero) != null) return;
        string p = Destino(t); if (Processos.Dentro(p, t.Pasta) && Directory.Exists(p)) Directory.Delete(p, true);
    }

    public override async Task Desinstalar(string id, Posse p)
    {
        await Ferramenta.Rodar("nile", 900, "uninstall", id);
        if (Instalado(id) != null) throw new Exception("Não consegui desinstalar. Feche o jogo e tente de novo");
    }

    public override async Task ConferirAtualizacoes()
    {
        if (!Conectada || Instalados().Count == 0) return;
        var r = await Ferramenta.Rodar("nile", 120, "list-updates", "--json"); int i = r.Saida.IndexOf('['); if (i < 0) return;
        Atualizar = (JsonNode.Parse(r.Saida[i..]) as JsonArray ?? new()).Select(x => (string)x).ToHashSet();
    }
}
