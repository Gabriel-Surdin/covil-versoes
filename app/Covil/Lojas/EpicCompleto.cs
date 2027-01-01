// Jogo da Epic sempre completo. Alguns jogos vêm em partes separadas (idiomas, texturas, modos): aqui o Covil escolhe as partes,
// confere no disco, arquivo por arquivo, e baixa só o que faltou. Na dúvida sobre uma parte, ela entra.
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Covil.Lojas;

sealed partial class Epic
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };
    static readonly HashSet<string> naoVeio = new(); // expansão que falhou: só tenta de novo quando o Covil reabrir

    // ---- que partes baixar ----
    static readonly HashSet<string> Siglas = "de es fr it ja jp ko kr pl pt br en ru zh cn tw ar tr cs hu nl sv da nb fi th vi uk ro el bg he id sk hr".Split(' ').ToHashSet();
    const string Estrangeiros = "deutsch|german|fran[cç]ais|french|ital|espa[nñ]ol|spanish|polski|polish|русский|russian|日本語|japan|한국어|korean|中文|chinese|العربية|arabic|t[uü]rk|[cč]e[sš]tina|czech|magyar|hungarian|nederlands|dutch|svenska|swedish|ไทย|thai|ti[eế]ng vi|vietnam|україн|ukrain";

    // "pt-br", "pt", "en", "de"…; vazio = não é idioma
    static string Idioma(string chave, JsonNode parte)
    {
        string nome = ((string)parte?["name"] ?? "").ToLowerInvariant();
        foreach (string s in (parte?["tags"] as JsonArray ?? new()).Select(x => (string)x ?? "").Prepend(chave))
            if (Regex.Match(s.ToLowerInvariant(), @"^(?:(?:lang|language|voice|audio|vo)[_-]?)?([a-z]{2})(?:[_-]([a-z]{2,4}|\d{3}))?$") is { Success: true } m && Siglas.Contains(m.Groups[1].Value))
                return m.Groups[1].Value == "br" ? "pt-br" : m.Groups[1].Value == "pt" && m.Groups[2].Value != "" ? "pt-" + m.Groups[2].Value : m.Groups[1].Value;
        if (Regex.IsMatch(nome, "portugu")) return Regex.IsMatch(nome, "portugal|europe") ? "pt-pt" : "pt-br";
        return Regex.IsMatch(nome, "english|inglês") ? "en" : Regex.Match(nome, Estrangeiros).Value;
    }

    // Tudo o que não é idioma, mais português (do Brasil, se houver) e inglês
    internal static string[] Escolher(JsonObject partes)
    {
        var l = partes.Select(p => (Lingua: p.Key == "__required" ? "" : Idioma(p.Key, p.Value), Tags: (p.Value?["tags"] as JsonArray ?? new()).Select(x => (string)x ?? ""))).ToList();
        bool brasil = l.Any(p => p.Lingua is "pt" or "pt-br");
        return l.Where(p => p.Lingua is "" or "en" or "pt" or "pt-br" || !brasil && p.Lingua.StartsWith("pt")).SelectMany(p => p.Tags).Prepend("").Distinct().ToArray();
    }

    // As partes do jogo. Partes = nulo: vem inteiro. Sabe = falso: tem partes, mas a lista não chegou agora
    static async Task<(JsonObject Partes, bool Sabe)> Partes(string id)
    {
        JsonNode geral = null; try { geral = JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(Acesso, "version.json"))); } catch { }
        var nomes = ((geral?["data"] ?? geral)?["game_overrides"]?["sdl_config"] as JsonObject ?? new()).Select(x => x.Key).Concat(new[] { "Fortnite", "Ginger" });
        string nome = nomes.Where(n => !n.EndsWith("_Mac") && id.StartsWith(n)).OrderByDescending(n => n.Length).FirstOrDefault(); if (nome == null) return (null, true);
        try { if (JsonNode.Parse(await http.GetStringAsync(End("api.legendary.gl", "/v1/sdl/" + Uri.EscapeDataString(nome) + ".json"))) is JsonObject o && o.Count > 0) return (o["data"] as JsonObject ?? o, true); }
        catch (Exception e) { Dados.Log("epic (partes de " + id + "): " + e.Message); }
        try { if (JsonNode.Parse(await File.ReadAllTextAsync(Path.Combine(Acesso, "tmp", nome + ".json")))?["data"] is JsonObject g) return (g, true); } catch { }
        return (null, false);
    }
    static async Task<string[]> Etiquetas(string id) => (await Partes(id)).Partes is { } p ? Escolher(p) : null;
    // Sem a lista das partes, pede o jogo inteiro: pode vir idioma a mais, nunca a menos
    static IEnumerable<string> Pedido(string[] tags) => tags == null ? new[] { "--disable-sdl" } : tags.SelectMany(t => new[] { "--install-tag", t });

    // ---- uma rodada do legendary ----
    static async Task<string> Fase(Tarefa t, bool medir, CancellationToken parar, IEnumerable<string> args)
    {
        string motivo = ""; bool acabou = false; double maior = 0; if (medir) t.Baixado = 0;
        void Linha(string l)
        {
            if (Regex.Match(l, @"Progress: ([\d.]+)%") is { Success: true } p) { maior = Math.Max(maior, double.Parse(p.Groups[1].Value, CultureInfo.InvariantCulture)); t.Baixado = (long)(t.Total * maior / 100); }
            else if (Regex.Match(l, @"Download size: ([\d.]+) MiB") is { Success: true } s && medir) t.Total = (long)(double.Parse(s.Groups[1].Value, CultureInfo.InvariantCulture) * 1048576);
            else if (l.Contains("Finished installation") || l.Contains("already up to date", StringComparison.OrdinalIgnoreCase)) acabou = true;
            else if (Regex.Match(l, @"(?:! Failure:|ERROR:|CRITICAL:)\s*(.+)") is { Success: true } e) motivo = e.Groups[1].Value;
        }
        await Ferramenta.Longo("legendary", Linha, parar, args.ToArray());
        return acabou ? "" : motivo == "" ? "parou sem dizer por quê" : motivo;
    }

    // ---- conferir e completar ----
    sealed record Peca(string Nome, string Codigo, long Tamanho);

    // Os arquivos que o jogo deve ter, pela ficha da versão instalada
    static async Task<List<Peca>> Ficheiros(string id, string[] tags)
    {
        var r = await Ferramenta.Rodar("legendary", 120, "list-files", id, "--json"); int i = r.Saida.IndexOf('['); if (i < 0) return null;
        return (JsonNode.Parse(r.Saida[i..]) as JsonArray ?? new()).Where(f => tags == null || (f["install_tags"] as JsonArray ?? new()) is var x && (x.Count == 0 || x.Any(y => tags.Contains((string)y))))
            .Select(f => new Peca((string)f["filename"], (string)f["sha_hash"], (long?)f["file_size"] ?? 0)).ToList();
    }
    // Menor que o esperado = cortado no meio. Diferente para mais pode ser mod da pessoa: não mexe
    static List<Peca> Boas(List<Peca> l, string pasta) => l.Where(p => new FileInfo(Path.Combine(pasta, p.Nome)) is { Exists: true } f && f.Length >= p.Tamanho).ToList();

    static async Task Completar(Tarefa t, string id, string[] tags, CancellationToken parar)
    {
        string pasta = (string)Lista()[id]?["install_path"] ?? ""; if (pasta == "") return;
        for (int vez = 0; ; vez++)
        {
            var l = await Ficheiros(id, tags); if (l == null) { Dados.Log("epic: sem a ficha de " + id + " para conferir"); return; }
            var boas = Boas(l, pasta); if (boas.Count == l.Count) { Dados.Log("epic: conferido " + id + ", " + l.Count + " arquivos"); return; }
            Dados.Log("epic: faltam " + (l.Count - boas.Count) + " de " + l.Count + " arquivos em " + id);
            if (vez == 2) throw new Exception("Alguns arquivos do jogo não vieram. Tente de novo");
            parar.ThrowIfCancellationRequested();
            // O legendary pula o que está nesta lista: baixa só o que falta, e continua daqui se parar no meio
            string tmp = Path.Combine(Acesso, "tmp"); Directory.CreateDirectory(tmp); await File.WriteAllLinesAsync(Path.Combine(tmp, id + ".resume"), boas.Select(p => p.Codigo + ":" + p.Nome), parar);
            string erro = await Fase(t, true, parar, new[] { "-y", "install", id }.Concat(Pedido(tags)).Concat(new[] { "--disable-patching", "--skip-dlcs" })); if (erro != "") throw Falha(erro);
        }
    }
    static Exception Falha(string motivo)
    {
        Dados.Log("epic (baixar): " + motivo);
        return new Exception(motivo.Contains("space", StringComparison.OrdinalIgnoreCase) ? "Falta espaço no disco" : motivo.Contains("Login", StringComparison.OrdinalIgnoreCase) ? "A Epic pediu para entrar de novo" : motivo.Contains("third-party") ? "Este jogo instala pelo programa de outra loja" : "A internet ou a Epic falhou");
    }

    // ---- expansões que a conta tem ----
    static List<(string Id, string Versao, string Dono)> Expansoes()
    {
        var l = new List<(string, string, string)>(); var donos = new Dictionary<string, string>(); var filhas = new List<(string, string, string)>();
        try
        {
            foreach (var a in Directory.GetFiles(Path.Combine(Acesso, "metadata"), "*.json"))
                try
                {
                    var g = JsonNode.Parse(File.ReadAllText(a)); string app = (string)g?["app_name"] ?? "", item = (string)g?["metadata"]?["id"] ?? ""; if (app == "" || !Regex.IsMatch(app, "^[A-Za-z0-9._-]+$")) continue;
                    if ((string)g["metadata"]?["mainGameItem"]?["id"] is { Length: > 0 } pai) { if ((string)g["asset_infos"]?["Windows"]?["build_version"] is { Length: > 0 } v) filhas.Add((app, v, pai)); }
                    else if (item != "") donos[item] = app;
                }
                catch { }
        }
        catch { }
        foreach (var (app, v, pai) in filhas) if (donos.TryGetValue(pai, out var d)) l.Add((app, v, d));
        return l;
    }
    static bool Falta((string Id, string Versao, string Dono) x, JsonObject lista) => (string)lista[x.Id]?["version"] != x.Versao && !naoVeio.Contains(x.Id);

    static async Task BaixarExpansoes(Tarefa t, CancellationToken parar)
    {
        foreach (var x in Expansoes().Where(x => x.Dono == t.Numero).ToList())
            try
            {
                if (Falta(x, Lista())) { string erro = await Fase(t, true, parar, new[] { "-y", "install", x.Id, "--skip-dlcs" }); if (erro != "") throw Falha(erro); }
                if (Lista()[x.Id] != null) await Completar(t, x.Id, null, parar);
                if (Falta(x, Lista())) { naoVeio.Add(x.Id); Dados.Log("epic: a expansão " + x.Id + " não ficou na versão esperada"); }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { naoVeio.Add(x.Id); Dados.Log("epic (expansão " + x.Id + "): " + e.Message); } // o jogo em si está pronto: não segura por ela
    }

    // Instalados a que falta uma parte (como o português) ou uma expansão
    static async Task<HashSet<string>> Incompletos()
    {
        var lista = Lista(); var s = Expansoes().Where(x => lista[x.Dono] != null && Falta(x, lista)).Select(x => x.Dono).ToHashSet();
        foreach (var (id, j) in lista)
        {
            var tem = (j?["install_tags"] as JsonArray ?? new()).Select(x => (string)x).ToHashSet(); if ((bool?)j?["is_dlc"] == true || tem.Count == 0) continue; // sem etiquetas: veio inteiro
            if (await Etiquetas(id) is { } quer && !quer.All(tem.Contains)) s.Add(id);
        }
        return s;
    }
}
