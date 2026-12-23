// Loja: preços do IsThereAnyDeal, já prontos em arquivos que o coletor (coletor/coletor.mjs, no GitHub) atualiza algumas
// vezes por dia. O Covil baixa uma lista leve de todos os jogos e, ao abrir um, o arquivo com as ofertas dele.
// Assim a chave do IsThereAnyDeal nunca vai dentro do app. Aqui também ficam os desejos, com aviso de preço.
using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Covil.Lojas;

namespace Covil;

sealed class Precos
{
    sealed class Jogo { public string Id; public int App; public string Nome; public string Chave; public bool Extra; public int Preco, Normal, Corte, Minimo, Ano, Tres, Pop; public string Loja; public DateTime? Ate; }
    sealed class Desejo { public string Id { get; set; } = ""; public int App { get; set; } public string Nome { get; set; } = ""; public int Alvo { get; set; } public DateTime Desde { get; set; } public int Avisado { get; set; } public bool DaSteam { get; set; } }
    sealed class Lista { public List<Desejo> Itens { get; set; } = new(); public HashSet<int> Fora { get; set; } = new(); }

    static string Arquivo => Path.Combine(Dados.Pasta, "loja.json"); static string ArquivoDesejos => Path.Combine(Dados.Pasta, "desejos.json");
    static string End(string f) => LojaDireta.End("raw.githubusercontent.com", "/Gabriel-Surdin/covil-versoes/dados/" + f);
    static readonly HttpClient http = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(60) };

    readonly Action<object> enviar; readonly Func<(HashSet<int> Apps, HashSet<string> Nomes)> tenho; readonly Action<string, string> avisar;
    Dictionary<string, Jogo> jogos = new(); Dictionary<int, Jogo> porApp = new(); Dictionary<string, Jogo> porNome = new(); Dictionary<string, string> lojas = new();
    readonly Dictionary<string, (DateTime Quando, JsonObject Dados)> fatias = new(); Dictionary<string, List<(string Loja, string Url)>> links = new();
    Lista desejos = new(); DateTime quando, conferido; string etiqueta = ""; bool conferindo;

    public Precos(Action<object> enviar, Func<(HashSet<int>, HashSet<string>)> tenho, Action<string, string> avisar)
    {
        this.enviar = enviar; this.tenho = tenho; this.avisar = avisar;
        try { if (File.Exists(ArquivoDesejos)) desejos = JsonSerializer.Deserialize<Lista>(File.ReadAllText(ArquivoDesejos)) ?? new(); } catch (Exception e) { Dados.Log("desejos: " + e.Message); }
        try { if (File.Exists(Arquivo)) Ler(File.ReadAllText(Arquivo)); } catch (Exception e) { Dados.Log("loja (ler): " + e.Message); }
    }
    static string Chave(string n) => Regex.Replace((n ?? "").Normalize(NormalizationForm.FormD), @"[^\p{L}\p{Nd}]", "").ToLowerInvariant();
    void GravarDesejos() { try { File.WriteAllText(ArquivoDesejos + ".tmp", JsonSerializer.Serialize(desejos)); File.Move(ArquivoDesejos + ".tmp", ArquivoDesejos, true); } catch (Exception e) { Dados.Log("desejos (gravar): " + e.Message); } }

    // ---- lista de todos os jogos ----
    void Ler(string texto)
    {
        var o = JsonNode.Parse(texto); if ((int?)o?["v"] != 1) return; var l = new Dictionary<string, Jogo>(); lojas = (o["lojas"] as JsonObject ?? new()).ToDictionary(x => x.Key, x => (string)x.Value ?? "");
        foreach (var n in o["jogos"] as JsonArray ?? new())
        {
            if (n is not JsonArray a || a.Count < 13) continue; int I(int i) => (int?)a[i] ?? 0; string id = (string)a[0], nome = (string)a[2]; if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(nome) || !Regex.IsMatch(id, "^[0-9a-f-]{8,40}$")) continue;
            l[id] = new Jogo { Id = id, App = I(1), Nome = nome, Chave = Chave(nome), Extra = I(3) == 1, Preco = I(4), Normal = I(5), Corte = I(6), Loja = lojas.GetValueOrDefault(I(7).ToString(), ""), Minimo = I(8), Ano = I(9), Tres = I(10), Pop = I(11), Ate = I(12) > 0 ? DateTimeOffset.FromUnixTimeSeconds(I(12)).UtcDateTime : null };
        }
        jogos = l; porApp = new(); porNome = new(); quando = (DateTime?)o["quando"] ?? default;
        foreach (var j in l.Values.OrderBy(j => j.Extra).ThenBy(j => j.Pop)) { if (j.App > 0) porApp.TryAdd(j.App, j); porNome.TryAdd(j.Chave, j); }
    }
    static async Task<string> Baixar(string f)
    {
        byte[] b = await http.GetByteArrayAsync(End(f)); if (b.Length < 2 || b[0] != 0x1f) return Encoding.UTF8.GetString(b);
        using var z = new GZipStream(new MemoryStream(b), CompressionMode.Decompress); using var r = new StreamReader(z, Encoding.UTF8); return await r.ReadToEndAsync();
    }

    public async Task Conferir(bool agora = false)
    {
        if (conferindo || !agora && DateTime.Now - conferido < TimeSpan.FromHours(2)) return; conferindo = true; conferido = DateTime.Now;
        try
        {
            using var q = new HttpRequestMessage(HttpMethod.Head, End("indice.json.gz")); using var r = await http.SendAsync(q); string tag = r.Headers.ETag?.Tag ?? "";
            if (r.StatusCode == HttpStatusCode.NotFound) { Dados.Log("loja: ainda não há preços publicados"); return; }
            if (jogos.Count == 0 || tag == "" || tag != etiqueta)
            {
                string t = await Baixar("indice.json.gz"); await Task.Run(() => Ler(t)); etiqueta = tag; lock (fatias) fatias.Clear();
                File.WriteAllText(Arquivo + ".tmp", t); File.Move(Arquivo + ".tmp", Arquivo, true); Dados.Log("loja: " + jogos.Count + " jogos com preço");
            }
            DesejosDaSteam(); AvisarPrecos(); await Vitrine();
        }
        catch (Exception e) { Dados.Log("loja: " + e.Message); Mandar(); }
        finally { conferindo = false; }
    }

    // ---- vitrine ----
    static string Selo(int preco, int normal, int minimo) => preco <= 0 ? "" : minimo > 0 && preco <= minimo ? "minimo" : minimo > 0 && preco <= minimo * 1.1 ? "otimo" : normal > 0 && preco <= normal * .6 ? "bom" : "esperar";
    object Item(Jogo j, (HashSet<int> Apps, HashSet<string> Nomes) t)
    {
        var d = j.App > 0 ? SteamDetalhes.De(j.App) : null; var q = desejos.Itens.FirstOrDefault(x => x.Id == j.Id);
        return new { id = j.Id, nome = j.Nome, preco = j.Preco, normal = j.Normal, corte = j.Corte, loja = j.Loja, selo = Selo(j.Preco, j.Normal, j.Minimo), ate = j.Ate, tenho = Tem(j, t), desejo = q != null, alvo = q?.Alvo ?? 0, imagem = d?.Imagem ?? "" };
    }
    static bool Tem(Jogo j, (HashSet<int> Apps, HashSet<string> Nomes) t) => j.App > 0 && t.Apps.Contains(j.App) || t.Nomes.Contains(j.Chave);
    (HashSet<int> Apps, HashSet<string> Nomes) Meus() { var (a, n) = tenho(); return (a, n.Select(Chave).ToHashSet()); }

    List<(string Nome, List<Jogo> Itens)> Secoes()
    {
        var t = Meus(); var usados = new HashSet<string>(); bool Vale(Jogo j) => !j.Extra && j.Preco > 0 && j.Corte >= 20 && !Tem(j, t) && !(j.App > 0 && SteamDetalhes.De(j.App) is { } d && (d.Adulto || d.Votos >= 300 && d.Nota < 70)); var bons = jogos.Values.Where(Vale).OrderBy(j => j.Pop).ToList();
        var r = new List<(string, List<Jogo>)>(); void S(string nome, IEnumerable<Jogo> l) { var x = l.Where(j => !usados.Contains(j.Id)).Take(18).ToList(); if (x.Count < 4) return; foreach (var j in x) usados.Add(j.Id); r.Add((nome, x)); }
        S("Menor preço da história", bons.Where(j => j.Minimo > 0 && j.Preco <= j.Minimo)); S("Mais queridos em promoção", bons); S("Até R$ 20", bons.Where(j => j.Preco <= 2000)); S("75% de desconto ou mais", bons.Where(j => j.Corte >= 75));
        S("Acaba logo", bons.Where(j => j.Ate > DateTime.UtcNow && j.Ate < DateTime.UtcNow.AddHours(48)).OrderBy(j => j.Ate));
        return r;
    }

    async Task Vitrine()
    {
        Mandar(); var s = await Task.Run(Secoes); // mostra já; as imagens e as notas chegam em seguida e podem trocar um ou outro jogo
        if (await SteamDetalhes.Buscar(s.SelectMany(x => x.Itens).Concat(desejos.Itens.Select(d => jogos.GetValueOrDefault(d.Id)).Where(j => j != null)).Select(j => j.App))) { Mandar(); await SteamDetalhes.Buscar((await Task.Run(Secoes)).SelectMany(x => x.Itens).Select(j => j.App)); Mandar(); }
    }

    public void Renovar() { if (jogos.Count > 0) _ = Task.Run(async () => { try { await Vitrine(); } catch (Exception e) { Dados.Log("loja (vitrine): " + e.Message); } }); }

    public void Mandar()
    {
        var t = Meus();
        enviar(new
        {
            tipo = "loja", tem = jogos.Count > 0, quando = quando == default ? (DateTime?)null : quando, steam = Steam.Pasta != "",
            secoes = Secoes().Select(s => new { nome = s.Nome, itens = s.Itens.Select(j => Item(j, t)).ToList() }).ToList(),
            desejos = desejos.Itens.Where(d => jogos.ContainsKey(d.Id)).Select(d => jogos[d.Id]).Where(j => !Tem(j, t)).OrderByDescending(j => j.Minimo > 0 && j.Preco <= j.Minimo).ThenByDescending(j => j.Corte).Select(j => Item(j, t)).ToList()
        });
    }
    public string Achar(string nome) => porNome.GetValueOrDefault(Chave(nome))?.Id ?? "";
    public string Achar(int app) => porApp.GetValueOrDefault(app)?.Id ?? "";
    public int DesejosNoPreco() => desejos.Itens.Count(d => jogos.TryGetValue(d.Id, out var j) && NoPreco(d, j));

    public async Task Buscar(string texto)
    {
        string q = Chave(texto); var l = q.Length < 2 ? new List<Jogo>() : await Task.Run(() => jogos.Values.Where(j => j.Chave.Contains(q)).OrderBy(j => !j.Chave.StartsWith(q)).ThenBy(j => j.Extra).ThenBy(j => j.Pop).Take(36).ToList());
        void M() { var t = Meus(); enviar(new { tipo = "loja-busca", q = texto, itens = l.Select(j => Item(j, t)).ToList() }); }
        M(); if (await SteamDetalhes.Buscar(l.Select(j => j.App))) M();
    }

    // ---- página do jogo na loja ----
    public async Task Produto(string id)
    {
        if (!jogos.TryGetValue(id ?? "", out var j)) return; JsonObject f = null; bool falhou = false; string parte = id[^2..];
        Task det = j.App > 0 ? SteamDetalhes.Buscar(new[] { j.App }, TimeSpan.FromHours(3)) : Task.CompletedTask;
        lock (fatias) if (fatias.TryGetValue(parte, out var g) && DateTime.Now - g.Quando < TimeSpan.FromHours(2)) f = g.Dados;
        if (f == null) try { f = JsonNode.Parse(await Baixar("j/" + parte + ".json.gz")) as JsonObject ?? new(); lock (fatias) fatias[parte] = (DateTime.Now, f); } catch (Exception e) { Dados.Log("loja (ofertas): " + e.Message); falhou = true; }
        await det; var d = j.App > 0 ? SteamDetalhes.De(j.App) : null; var ofertas = new List<(string Loja, int Preco, int Normal, int Corte, string Url, string Cupom, long Ate)>();
        foreach (var n in f?[id] as JsonArray ?? new()) if (n is JsonArray a && a.Count >= 7 && ((string)a[4] ?? "").StartsWith("https://")) ofertas.Add((lojas.GetValueOrDefault(a[0]?.ToString() ?? "", "Loja"), (int?)a[1] ?? 0, (int?)a[2] ?? 0, (int?)a[3] ?? 0, (string)a[4], (string)a[5] ?? "", (long?)a[6] ?? 0));
        if (d is { Preco: >= 0 }) { int i = ofertas.FindIndex(o => o.Loja == "Steam"); if (i >= 0) { var o = ofertas[i]; ofertas[i] = (o.Loja, d.Preco, d.Normal, d.Normal > 0 ? (int)Math.Round(100 - 100.0 * d.Preco / d.Normal) : 0, o.Url, "", o.Preco == d.Preco ? o.Ate : 0); } } // o preço oficial da Steam, na hora
        ofertas = ofertas.OrderBy(o => o.Preco).ToList(); links[id] = ofertas.Select(o => (o.Loja, o.Url)).ToList(); int melhor = ofertas.Count > 0 ? ofertas[0].Preco : j.Preco, normal = ofertas.Count > 0 ? ofertas.Max(o => o.Normal) : j.Normal; var q = desejos.Itens.FirstOrDefault(x => x.Id == id);
        enviar(new
        {
            tipo = "produto", id, nome = j.Nome, falhou, ofertas = ofertas.Select(o => new { loja = o.Loja, preco = o.Preco, normal = o.Normal, corte = o.Corte, cupom = o.Cupom, ate = o.Ate > 0 ? DateTimeOffset.FromUnixTimeSeconds(o.Ate) : (DateTimeOffset?)null }).ToList(),
            selo = Selo(melhor, normal, j.Minimo), minimo = j.Minimo > 0 ? Math.Min(j.Minimo, melhor > 0 ? melhor : j.Minimo) : 0, minimoAno = j.Ano, minimoTres = j.Tres, tenho = Tem(j, Meus()), desejo = q != null, alvo = q?.Alvo ?? 0, app = j.App,
            larga = d?.Larga ?? "", texto = d?.Texto ?? "", telas = d?.Telas ?? new(), nota = d?.Nota ?? 0, votos = d?.Votos ?? 0, estudio = d?.Estudio ?? "", ano = d?.Ano ?? 0
        });
    }

    // Só abre endereço que veio na lista de ofertas daquele jogo
    public void Comprar(string id, string loja, bool noApp)
    {
        if (!links.TryGetValue(id ?? "", out var l) || l.FirstOrDefault(x => x.Loja == loja) is not { Url: { } u }) return;
        if (noApp && loja == "Steam" && jogos.TryGetValue(id, out var j) && j.App > 0) u = "steam://store/" + j.App;
        try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch (Exception e) { Dados.Log("comprar: " + e.Message); }
    }

    // ---- desejos ----
    public void Desejar(string id, bool quer, int alvo)
    {
        if (!jogos.TryGetValue(id ?? "", out var j)) return; var d = desejos.Itens.FirstOrDefault(x => x.Id == id);
        if (!quer) { if (d != null) desejos.Itens.Remove(d); if (j.App > 0) desejos.Fora.Add(j.App); }
        else { if (d == null) desejos.Itens.Add(d = new Desejo { Id = id, App = j.App, Nome = j.Nome, Desde = DateTime.Now, Avisado = j.Preco }); d.Alvo = Math.Clamp(alvo, 0, 10_000_00); desejos.Fora.Remove(j.App); if (alvo > 0) d.Avisado = 0; }
        GravarDesejos(); Mandar();
    }
    // Traz a lista de desejos da Steam; o que a pessoa tirou aqui não volta
    void DesejosDaSteam()
    {
        int n = 0; var agora = SteamConta.Desejos;
        foreach (var a in agora) if (!desejos.Fora.Contains(a) && porApp.TryGetValue(a, out var j) && desejos.Itens.All(d => d.Id != j.Id)) { desejos.Itens.Add(new Desejo { Id = j.Id, App = a, Nome = j.Nome, Desde = DateTime.Now, Avisado = j.Preco, DaSteam = true }); n++; }
        if (agora.Count > 0) n += desejos.Itens.RemoveAll(d => d.DaSteam && d.Alvo == 0 && !agora.Contains(d.App));
        if (n > 0) { Dados.Log("desejos da Steam: " + desejos.Itens.Count(d => d.DaSteam)); GravarDesejos(); }
    }
    static bool NoPreco(Desejo d, Jogo j) => j.Preco > 0 && (d.Alvo > 0 ? j.Preco <= d.Alvo : j.Corte > 0 && j.Minimo > 0 && j.Preco <= j.Minimo);
    // Avisa quando chega no preço que a pessoa pôs, ou no menor da história. Uma vez por preço.
    void AvisarPrecos()
    {
        var t = Meus(); var l = new List<Jogo>();
        foreach (var d in desejos.Itens) if (jogos.TryGetValue(d.Id, out var j) && !Tem(j, t)) { if (NoPreco(d, j) && (d.Avisado == 0 || j.Preco < d.Avisado)) { l.Add(j); d.Avisado = j.Preco; } else if (!NoPreco(d, j) && j.Preco > d.Avisado) d.Avisado = d.Alvo > 0 ? 0 : j.Preco; }
        if (l.Count == 0) return; GravarDesejos(); if (!Ajustes.AvisarPreco) return;
        avisar(l.Count == 1 ? l[0].Nome + " por R$ " + (l[0].Preco / 100m).ToString("0.00").Replace('.', ',') : l.Count + " jogos da sua lista em bom preço", l.Count == 1 ? "Na " + l[0].Loja : string.Join(", ", l.Take(3).Select(j => j.Nome)));
    }
}
