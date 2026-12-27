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

sealed partial class Precos
{
    sealed class Jogo { public string Id; public int App; public string Nome; public string Chave; public bool Extra; public int Preco, Normal, Corte, Minimo, Ano, Tres, Pop, Nota, Votos, Dia; public string Loja, Foto = ""; public int[] Estilos = Array.Empty<int>(), Casas = Array.Empty<int>(); public bool Adulto, Breve, SemPreco; public DateTime? Ate; }
    public sealed record Meu(HashSet<int> Apps, HashSet<string> Nomes, List<(int App, string Nome, int Minutos, long Ultima)> Jogados);
    sealed class Desejo { public string Id { get; set; } = ""; public int App { get; set; } public string Nome { get; set; } = ""; public int Alvo { get; set; } public DateTime Desde { get; set; } public int Avisado { get; set; } public bool DaSteam { get; set; } }
    sealed class Lista { public List<Desejo> Itens { get; set; } = new(); public HashSet<int> Fora { get; set; } = new(); }

    static string Arquivo => Path.Combine(Dados.Pasta, "loja.json"); static string ArquivoDesejos => Path.Combine(Dados.Pasta, "desejos.json");
    static string End(string f) => LojaDireta.End("raw.githubusercontent.com", "/Gabriel-Surdin/covil-versoes/dados/" + f);
    static readonly HttpClient http = new(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All }) { Timeout = TimeSpan.FromSeconds(60) };

    readonly Action<object> enviar; readonly Func<Meu> tenho; readonly Action<string, string> avisar;
    Dictionary<string, Jogo> jogos = new(); Dictionary<int, Jogo> porApp = new(); Dictionary<string, Jogo> porNome = new(); Dictionary<string, string> lojas = new();
    readonly Dictionary<string, (DateTime Quando, JsonObject Dados)> fatias = new(); Dictionary<string, List<(string Loja, string Url)>> links = new();
    Dictionary<int, string> estilos = new(); Dictionary<int, double> raro = new(); List<string> vendidos = new(), casas = new();
    readonly object trava = new(); Lista desejos = new(); DateTime quando, conferido; string etiqueta = ""; bool conferindo;

    public Precos(Action<object> enviar, Func<Meu> tenho, Action<string, string> avisar)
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
            if (a.Count >= 19) { var j = l[id]; j.Foto = (string)a[13] ?? ""; j.Estilos = (a[14] as JsonArray ?? new()).Select(x => (int)x).ToArray(); j.Nota = I(15); j.Votos = I(16); j.Dia = I(17); j.Adulto = (I(18) & 1) != 0 || j.Estilos.Any(x => x is 9130 or 24904) || j.Votos < 20000 && j.Estilos.Take(4).Any(x => x is 12095 or 6650); /* hentai; ou jogo pequeno em que sexo e nudez são o principal */ j.Breve = (I(18) & 2) != 0; if (a.Count >= 20) j.Casas = (a[19] as JsonArray ?? new()).Select(x => (int)x).ToArray(); }
        }
        casas = (o["casas"] as JsonArray ?? new()).Select(x => (string)x ?? "").ToList();
        estilos = (o["estilos"] as JsonObject ?? new()).Where(x => int.TryParse(x.Key, out _)).ToDictionary(x => int.Parse(x.Key), x => (string)x.Value ?? ""); vendidos = (o["vendidos"] as JsonArray ?? new()).Select(x => (string)x).ToList();
        raro = l.Values.SelectMany(j => j.Estilos).GroupBy(x => x).ToDictionary(g => g.Key, g => Math.Log((l.Count + 1.0) / g.Count())); // estilo que quase todo jogo tem diz pouco sobre o gosto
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
            await Task.Run(() => { DesejosDaSteam(); AvisarPrecos(); }); Renovar();
        }
        catch (Exception e) { Dados.Log("loja: " + e.Message); Renovar(); }
        finally { conferindo = false; }
    }

    // ---- vitrine ----
    static string Selo(int preco, int normal, int minimo) => preco <= 0 ? "" : minimo > 0 && preco <= minimo ? "minimo" : minimo > 0 && preco <= minimo * 1.1 ? "otimo" : normal > 0 && preco <= normal * .6 ? "bom" : "esperar";
    string FotoDe(Jogo j) => j.Foto != "" ? SteamDetalhes.Imagens + "steam/apps/" + j.App + "/" + j.Foto : j.App > 0 ? SteamDetalhes.De(j.App)?.Imagem ?? "" : "";
    object Item(Jogo j, Meu t, Dictionary<string, Desejo> d, string porque = "", string larga = "")
    {
        var q = d.GetValueOrDefault(j.Id);
        return new { id = j.Id, app = j.App, nome = j.Nome, preco = j.Preco, normal = j.Normal, corte = j.Corte, loja = j.Loja, selo = Selo(j.Preco, j.Normal, j.Minimo), ate = j.Ate, tenho = Tem(j, t), desejo = q != null, alvo = q?.Alvo ?? 0, imagem = FotoDe(j), larga, porque, semPreco = j.SemPreco, breve = j.Breve, sai = j.Breve && j.Dia > 0 ? j.Dia * 86400L : 0, estilos = j.Estilos.Take(3).Select(x => estilos.GetValueOrDefault(x, "")).Where(x => x != "") };
    }
    static bool Tem(Jogo j, Meu t) => j.App > 0 && t.Apps.Contains(j.App) || t.Nomes.Contains(j.Chave);
    Meu Meus() { var m = tenho(); return m with { Nomes = m.Nomes.Select(Chave).ToHashSet() }; }
    Dictionary<string, Desejo> Quero() { lock (trava) return desejos.Itens.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First()); }

    static bool DeGraca(SteamDetalhes.Det d) => d.Gratis == true && !d.Breve && d.Preco <= 0;
    // Jogo que não tem oferta na lista (gratuito, não lançou, saiu de venda): vale o que a Steam diz
    Jogo Pegar(string id)
    {
        if (jogos.TryGetValue(id ?? "", out var j)) return j;
        if (id == null || !id.StartsWith("app:") || !int.TryParse(id[4..], out int app)) return null; if (porApp.TryGetValue(app, out j)) return j;
        var d = SteamDetalhes.De(app); if (d == null || d.Nome == "") return null;
        bool gratis = DeGraca(d); return new Jogo { Id = id, App = app, Extra = d.Extra, Nome = d.Nome, Chave = Chave(d.Nome), Preco = Math.Max(0, d.Preco), Normal = d.Normal, Corte = d.Preco >= 0 && d.Normal > d.Preco ? (int)Math.Round(100 - 100.0 * d.Preco / d.Normal) : 0, Loja = "Steam", SemPreco = d.Preco < 0 && !gratis, Breve = d.Breve, Adulto = d.Adulto };
    }

    Jogo DoMeu(int app, string nome) => (app > 0 ? porApp.GetValueOrDefault(app) : null) ?? porNome.GetValueOrDefault(Chave(nome));
    static bool Bom(Jogo j) => j.Votos == 0 || j.Votos >= 300 && j.Nota >= 70; // sem ficha ainda, não dá para julgar
    bool Serve(Jogo j, Meu t) => !j.Extra && !j.Adulto && !j.Breve && j.Preco > 0 && !Tem(j, t);
    IEnumerable<Jogo> DaLista(string chave, Meu t)
    {
        var todos = jogos.Values.Where(j => Serve(j, t)); int hoje = (int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400);
        if (chave == "vendidos") return vendidos.Select(x => jogos.GetValueOrDefault(x)).Where(j => j != null && Serve(j, t));
        if (chave == "breve") return jogos.Values.Where(j => !j.Extra && !j.Adulto && j.Breve && j.Preco > 0 && !Tem(j, t)).OrderBy(j => j.Dia == 0).ThenBy(j => j.Dia);
        if (chave.StartsWith("estudio:")) { string q = Chave(chave[8..]); var n = casas.Select((c, i) => (c, i)).Where(x => Chave(x.c) == q).Select(x => x.i).ToHashSet(); return jogos.Values.Where(j => !j.Extra && !j.Adulto && j.Preco > 0 && j.Casas.Any(n.Contains)).OrderBy(j => j.Pop); }
        if (chave == "novidades") return todos.Where(j => j.Dia > hoje - 180 && j.Dia <= hoje && j.Votos >= 100 && j.Nota >= 70).OrderByDescending(j => j.Votos / (20.0 + hoje - j.Dia));
        if (chave == "minimo") return todos.Where(j => Bom(j) && j.Corte >= 20 && j.Minimo > 0 && j.Preco <= j.Minimo).OrderBy(j => j.Pop);
        if (chave.StartsWith("estilo:") && int.TryParse(chave[7..], out int e)) return todos.Where(j => Bom(j) && Array.IndexOf(j.Estilos, e) is >= 0 and < 5).OrderBy(j => j.Pop);
        if (chave.StartsWith("preco:") && int.TryParse(chave[6..], out int m)) return todos.Where(j => Bom(j) && j.Preco <= m * 100).OrderBy(j => j.Pop);
        return todos.Where(j => Bom(j) && j.Corte >= 20).OrderBy(j => j.Pop);
    }

    public Task Listar(string chave, string ordem, bool promo, int quantos) => Task.Run(async () =>
    {
        try
        {
            var t = Meus(); var q = Quero(); var l = DaLista(chave ?? "", t); if (promo) l = l.Where(j => j.Corte > 0);
            if (ordem == "gosto") { var g = Gosto(t); l = l.OrderByDescending(j => Combina(j, g)); }
            else l = ordem switch { "barato" => l.OrderBy(j => j.Preco), "desconto" => l.OrderByDescending(j => j.Corte), "nota" => l.OrderByDescending(j => j.Nota * Math.Log10(j.Votos + 10)), "novos" => l.OrderByDescending(j => j.Dia), "nome" => l.OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase), _ => l };
            var r = l.ToList(); var mostra = r.Take(Math.Clamp(quantos, 12, 600)).ToList(); void M() => enviar(new { tipo = "loja-lista", chave, ordem, promo, total = r.Count, itens = mostra.Select(j => Item(j, t, q)).ToList() });
            M(); if (await SteamDetalhes.Buscar(mostra.Where(j => j.Foto == "").Select(j => j.App))) M(); // a foto que faltava
        }
        catch (Exception e) { Dados.Log("loja (lista): " + e.Message); }
    });

    // Muitos pedidos seguidos (a biblioteca vai chegando aos poucos) viram uma montagem só, longe da linha da janela
    int pedidos; bool montando; string ultima = "";
    public void Renovar()
    {
        lock (trava) { pedidos++; if (montando) return; montando = true; }
        _ = Task.Run(async () =>
        {
            for (int visto = -1; ;)
            {
                lock (trava) { if (visto == pedidos) { montando = false; return; } visto = pedidos; }
                await Task.Delay(400); lock (trava) if (visto != pedidos) continue;
                try { await Montar(); } catch (Exception e) { Dados.Log("loja (vitrine): " + e.Message); }
            }
        });
    }

    async Task Montar()
    {
        var t = Meus(); var g = Gosto(t); var usados = new HashSet<string>(); List<Jogo> Usa(IEnumerable<Jogo> l, int n) { var x = l.Where(j => !usados.Contains(j.Id)).Take(n).ToList(); foreach (var j in x) usados.Add(j.Id); return x; }
        var meusJogos = Jogados(t); var (destaque, mais12) = Sugerir(t, g); foreach (var j in destaque.Concat(mais12)) usados.Add(j.Id);
        var parecidos = PorqueJogou(t, meusJogos, Usa); _ = BuscarDlcs(t);
        var minimo = Usa(DaLista("minimo", t), 6); var novos = DaLista("novidades", t).Take(6).ToList(); var mais = DaLista("vendidos", t).Take(6).ToList();
        var q = Quero(); var quero = q.Values.Select(d => (d, j: Pegar(d.Id))).ToList();
        // o que ainda falta saber: a arte grande do destaque e as fichas dos desejos fora da lista de preços
        var faltam = destaque.Take(1).Concat(quero.Where(x => x.j != null).Select(x => x.j).Concat(destaque).Concat(mais12).Concat(parecidos.SelectMany(p => p.Itens)).Concat(minimo).Concat(novos).Concat(mais).Where(j => j.Foto == "")).Select(j => j.App).Concat(quero.Where(x => x.j == null).Select(x => x.d.App)).Where(a => a > 0).Distinct().ToList();
        void Manda()
        {
            object I(Jogo j) => Item(j, t, q); if (quero.Any(x => x.j == null)) quero = quero.Select(x => (x.d, j: x.j ?? Pegar(x.d.Id))).ToList();
            var m = new
            {
                tipo = "loja", tem = jogos.Count > 0, quando = quando == default ? (DateTime?)null : quando, steam = Steam.Pasta != "", estudios = casas.Count > 0,
                rodada = Vez, sugeridos = g.Count > 0 ? mais12.Select(I).ToList() : new(), dlcs = dlcs.Where(j => !Tem(j, t)).Select(I).ToList(),
                destaque = destaque.Select((j, i) => Item(j, t, q, i == 0 ? Porque(j, meusJogos) : "", i == 0 && j.App > 0 ? SteamDetalhes.De(j.App)?.Larga ?? "" : "")).ToList(),
                parecidos = parecidos.Where(p => p.Itens.Count >= 4).Select(p => new { jogo = p.Jogo, itens = p.Itens.Select(I).ToList() }).ToList(),
                filas = new[] { ("vendidos", "Mais vendidos", mais), ("novidades", "Novidades", novos), ("minimo", "Menor preço da história", minimo) }.Where(x => x.Item3.Count >= 3).Select(x => new { chave = x.Item1, nome = x.Item2, itens = x.Item3.Select(I).ToList() }).ToList(),
                estilos = EstilosDaLoja.Where(e => estilos.ContainsKey(e)).Select(e => new { id = e, nome = estilos[e], imagem = CaraDo(e) }).ToList(),
                desejos = quero.Where(x => x.j != null && !Tem(x.j, t)).OrderByDescending(x => x.d.Desde).Select(x => Item(x.j, t, q)).ToList()
            };
            string texto = JsonSerializer.Serialize(m); if (texto == ultima) return; ultima = texto; enviar(m); // igual ao que a página já tem: não manda
        }
        Manda(); if (await SteamDetalhes.Buscar(faltam)) Manda();
    }
    // Ação, Aventura, RPG, Estratégia, Simulação, Terror, Mundo aberto, Sobrevivência, Corrida, Esportes, Cooperativo, Tiro, Quebra-cabeça, Plataforma, Luta, Roguelike, Metroidvania, Boa trama, Relaxante
    static readonly int[] EstilosDaLoja = { 19, 21, 122, 9, 599, 1667, 1695, 1662, 699, 701, 1685, 1774, 1664, 1625, 1743, 1716, 1628, 1742, 1654 };

    // A imagem de cada estilo: um jogo conhecido em que ele vem entre os primeiros, sem repetir jogo
    readonly Dictionary<int, string> caras = new(); DateTime carasDe;
    string CaraDo(int e)
    {
        if (carasDe != quando) { caras.Clear(); carasDe = quando; var ja = new HashSet<string>(); foreach (var x in EstilosDaLoja) { var j = jogos.Values.Where(j => j.Foto != "" && !j.Extra && !j.Adulto && j.Votos >= 5000 && !ja.Contains(j.Id) && Array.IndexOf(j.Estilos, x) is >= 0 and < 4).OrderBy(j => Array.IndexOf(j.Estilos, x) * 150 + j.Pop).FirstOrDefault(); if (j != null) { ja.Add(j.Id); caras[x] = FotoDe(j); } } }
        return caras.GetValueOrDefault(e, "");
    }
    // Outras versões deste jogo na lista de preços (Deluxe, Completa...)
    List<object> OutrasEdicoes(Jogo j) { string k = Chave(Curto(j.Nome)); if (k.Length < 3) return new(); return jogos.Values.Where(x => x != j && !x.Extra && x.Preco > 0 && x.Chave.StartsWith(k) && Chave(Curto(x.Nome)) == k && (x.Chave != k || j.Chave != k)).OrderBy(x => x.Preco).Take(4).Select(x => (object)new { id = x.Id, nome = x.Nome, preco = x.Preco, loja = x.Loja }).ToList(); }

    public void PaginaPronta() { ultima = ""; Renovar(); }
    // As DLCs de um jogo, com o melhor preço que se conhece
    public List<object> Dlcs(List<int> ids, HashSet<int> donos) { var t = Meus(); var q = Quero(); return ids.Select(a => Pegar("app:" + a)).Where(j => j != null).OrderBy(j => donos.Contains(j.App)).ThenBy(j => j.SemPreco).Select(j => (object)new { item = Item(j, t, q), meu = donos.Contains(j.App) }).ToList(); }
    public string Achar(string nome) => porNome.GetValueOrDefault(Chave(nome))?.Id ?? "";
    public string Achar(int app) => porApp.GetValueOrDefault(app)?.Id ?? "";
    public int DesejosNoPreco() { lock (trava) return desejos.Itens.Count(d => jogos.TryGetValue(d.Id, out var j) && NoPreco(d, j)); }

    // A lista de preços responde na hora; a busca da Steam completa com o que não tem preço nela: gratuitos, sem data, fora de venda.
    // A pergunta à Steam vai sem conta, então os filtros de idioma e de preferências da pessoa não escondem nada.
    int buscas; readonly Dictionary<string, List<int>> achados = new();
    public async Task Buscar(string texto)
    {
        int vez = Interlocked.Increment(ref buscas); string q = Chave(texto); var palavras = Palavras(texto); if (q.Length < 2) { enviar(new { tipo = "loja-busca", q = texto, itens = Array.Empty<object>() }); return; }
        bool procurando = true, falhou = false; var daqui = await Task.Run(() => jogos.Values.Where(j => Bate(j)).ToList()); var l = Ordem(daqui);
        bool Bate(Jogo j) => j.Chave.Contains(q) || palavras.Length > 1 && palavras.All(j.Chave.Contains) && Palavras(j.Nome) is var n && palavras.All(p => n.Any(x => x.StartsWith(p)));
        List<Jogo> Ordem(IEnumerable<Jogo> x) => x.OrderBy(j => j.Chave == q ? 0 : j.Chave.StartsWith(q) ? 1 : j.Chave.Contains(q) ? 2 : 3).ThenBy(j => j.Extra).ThenBy(j => j.Id.StartsWith("app:")).ThenBy(j => j.Pop).Take(36).ToList();
        void M() { var t = Meus(); var d = Quero(); enviar(new { tipo = "loja-busca", q = texto, procurando, falhou, itens = l.Select(j => Item(j, t, d)).ToList() }); }
        await Task.Run(M); await Task.Delay(250); if (vez != buscas) return; // ainda está digitando
        try
        {
            List<int> ids; lock (achados) ids = achados.GetValueOrDefault(q);
            if (ids == null)
            {
                string r = await http.GetStringAsync("https://store.steampowered.com/api/storesearch/?l=brazilian&cc=BR&term=" + Uri.EscapeDataString(texto));
                ids = (JsonNode.Parse(r)?["items"] as JsonArray ?? new()).Where(i => (string)i?["type"] == "app").Select(i => (int?)i["id"] ?? 0).Where(i => i > 0).Distinct().ToList();
                lock (achados) { if (achados.Count > 200) achados.Clear(); achados[q] = ids; }
            }
            await SteamDetalhes.Buscar(ids.Where(a => !porApp.ContainsKey(a)));
            falhou = ids.Any(a => !porApp.ContainsKey(a) && SteamDetalhes.De(a) == null); l = Ordem(daqui.Concat(ids.Select(a => Pegar("app:" + a)).Where(j => j != null && (jogos.ContainsKey(j.Id) || !j.Adulto))).DistinctBy(j => j.Id));
        }
        catch (Exception e) { Dados.Log("loja (busca na Steam): " + e.Message); falhou = true; }
        procurando = false; if (vez != buscas) return; await Task.Run(M);
        if (await SteamDetalhes.Buscar(l.Where(j => j.Foto == "").Select(j => j.App)) && vez == buscas) await Task.Run(M);
    }
    static string[] Palavras(string n) => Regex.Split(n ?? "", @"[^\p{L}\p{M}\p{Nd}]+").Select(Chave).Where(x => x != "").ToArray();

    // ---- página do jogo na loja ----
    public async Task Produto(string id)
    {
        if (Pegar(id) is not { } j) return; JsonObject f = null; bool fora = !jogos.ContainsKey(id); bool falhou = false; string parte = id[^2..];
        Task det = j.App > 0 ? SteamDetalhes.Buscar(new[] { j.App }, TimeSpan.FromHours(3)) : Task.CompletedTask;
        lock (fatias) if (fatias.TryGetValue(parte, out var g) && DateTime.Now - g.Quando < TimeSpan.FromHours(2)) f = g.Dados;
        if (f == null && !fora) try { f = JsonNode.Parse(await Baixar("j/" + parte + ".json.gz")) as JsonObject ?? new(); lock (fatias) fatias[parte] = (DateTime.Now, f); } catch (Exception e) { Dados.Log("loja (ofertas): " + e.Message); falhou = true; }
        await det; var d = j.App > 0 ? SteamDetalhes.De(j.App) : null; var ofertas = new List<(string Loja, int Preco, int Normal, int Corte, string Url, string Cupom, long Ate, string Ativa)>();
        foreach (var n in f?[id] as JsonArray ?? new()) if (n is JsonArray a && a.Count >= 7 && ((string)a[4] ?? "").StartsWith("https://")) ofertas.Add((lojas.GetValueOrDefault(a[0]?.ToString() ?? "", "Loja"), (int?)a[1] ?? 0, (int?)a[2] ?? 0, (int?)a[3] ?? 0, (string)a[4], (string)a[5] ?? "", (long?)a[6] ?? 0, a.Count > 7 ? (string)a[7] ?? "" : ""));
        if (fora && d != null && (d.Preco >= 0 || DeGraca(d))) ofertas.Add(("Steam", Math.Max(0, d.Preco), d.Normal, j.Corte, "https://store.steampowered.com/app/" + j.App + "/", "", 0, ""));
        if (d is { Preco: >= 0 }) { int i = ofertas.FindIndex(o => o.Loja == "Steam"); if (i >= 0) { var o = ofertas[i]; ofertas[i] = (o.Loja, d.Preco, d.Normal, d.Normal > 0 ? (int)Math.Round(100 - 100.0 * d.Preco / d.Normal) : 0, o.Url, "", o.Preco == d.Preco ? o.Ate : 0, o.Ativa); } } // o preço oficial da Steam, na hora
        ofertas = ofertas.OrderBy(o => o.Preco).ToList(); links[id] = ofertas.Select(o => (o.Loja, o.Url)).ToList(); int melhor = ofertas.Count > 0 ? ofertas[0].Preco : j.Preco, normal = ofertas.Count > 0 ? ofertas.Max(o => o.Normal) : j.Normal; var q = Quero().GetValueOrDefault(id);
        enviar(new
        {
            tipo = "produto", id, nome = j.Nome, falhou, ofertas = ofertas.Select(o => new { loja = o.Loja, preco = o.Preco, normal = o.Normal, corte = o.Corte, cupom = o.Cupom, ativa = o.Ativa, ate = o.Ate > 0 ? DateTimeOffset.FromUnixTimeSeconds(o.Ate) : (DateTimeOffset?)null }).ToList(),
            selo = Selo(melhor, normal, j.Minimo), minimo = j.Minimo > 0 ? Math.Min(j.Minimo, melhor > 0 ? melhor : j.Minimo) : 0, minimoAno = j.Ano, minimoTres = j.Tres, tenho = Tem(j, Meus()), breve = d?.Breve ?? j.Breve, estilos = j.Estilos.Take(4).Select(x => estilos.GetValueOrDefault(x, "")).Where(x => x != ""), desejo = q != null, alvo = q?.Alvo ?? 0, app = j.App,
            edicoes = OutrasEdicoes(j), larga = d?.Larga ?? "", texto = d?.Texto ?? "", telas = d?.Telas ?? new(), nota = d?.Nota ?? 0, votos = d?.Votos ?? 0, estudio = d?.Estudio ?? "", ano = d?.Ano ?? 0
        });
    }

    // Só abre endereço que veio na lista de ofertas daquele jogo
    public void Comprar(string id, string loja, bool noApp)
    {
        if (!links.TryGetValue(id ?? "", out var l) || l.FirstOrDefault(x => x.Loja == loja) is not { Url: { } u }) return;
        if (noApp && loja == "Steam" && Pegar(id) is { App: > 0 } j) u = "steam://store/" + j.App;
        try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch (Exception e) { Dados.Log("comprar: " + e.Message); }
    }

    // ---- desejos ----
    public void Desejar(string id, bool quer, int alvo)
    {
        if (Pegar(id) is not { } j) return;
        lock (trava)
        {
            var d = desejos.Itens.FirstOrDefault(x => x.Id == id);
            if (!quer) { if (d != null) desejos.Itens.Remove(d); if (j.App > 0) desejos.Fora.Add(j.App); }
            else { if (d == null) desejos.Itens.Add(d = new Desejo { Id = id, App = j.App, Nome = j.Nome, Desde = DateTime.Now, Avisado = j.Preco }); d.Alvo = Math.Clamp(alvo, 0, 10_000_00); desejos.Fora.Remove(j.App); if (alvo > 0) d.Avisado = 0; }
            GravarDesejos();
        }
        Renovar();
    }
    // A conta foi lida de novo: a lista de desejos da Steam pode ter mudado
    public void ContaMudou() => _ = Task.Run(() => { try { DesejosDaSteam(); } catch (Exception e) { Dados.Log("desejos da Steam: " + e.Message); } Renovar(); });
    // Traz a lista de desejos da Steam, com os que ainda não têm preço; o que a pessoa tirou aqui não volta
    void DesejosDaSteam()
    {
        var agora = SteamConta.Desejos;
        lock (trava)
        {
            int n = 0;
            if (jogos.Count > 0) foreach (var d in desejos.Itens.Where(d => d.App > 0 && !jogos.ContainsKey(d.Id)))
            {
                if (porApp.TryGetValue(d.App, out var j)) { d.Id = j.Id; d.Nome = j.Nome; d.Avisado = d.Alvo > 0 ? 0 : j.Preco; n++; } // ganhou preço
                else if (!d.Id.StartsWith("app:")) { d.Id = "app:" + d.App; n++; }                                               // saiu de venda: continua na lista
            }
            foreach (var a in agora) if (!desejos.Fora.Contains(a) && desejos.Itens.All(d => d.App != a)) { var j = porApp.GetValueOrDefault(a); desejos.Itens.Add(new Desejo { Id = j?.Id ?? "app:" + a, App = a, Nome = j?.Nome ?? "", Desde = DateTime.Now, Avisado = j?.Preco ?? 0, DaSteam = true }); n++; }
            if (agora.Count > 0) n += desejos.Itens.RemoveAll(d => d.DaSteam && d.Alvo == 0 && !agora.Contains(d.App));
            if (n > 0) { Dados.Log("desejos da Steam: " + desejos.Itens.Count(d => d.DaSteam)); GravarDesejos(); }
        }
    }
    static bool NoPreco(Desejo d, Jogo j) => j.Preco > 0 && (d.Alvo > 0 ? j.Preco <= d.Alvo : j.Corte > 0 && j.Minimo > 0 && j.Preco <= j.Minimo);
    // Avisa quando chega no preço que a pessoa pôs, ou no menor da história. Uma vez por preço.
    void AvisarPrecos()
    {
        var t = Meus(); var l = new List<Jogo>();
        lock (trava) foreach (var d in desejos.Itens) if (jogos.TryGetValue(d.Id, out var j) && !Tem(j, t)) { if (NoPreco(d, j) && (d.Avisado == 0 || j.Preco < d.Avisado)) { l.Add(j); d.Avisado = j.Preco; } else if (!NoPreco(d, j) && j.Preco > d.Avisado) d.Avisado = d.Alvo > 0 ? 0 : j.Preco; }
        if (l.Count == 0) return; lock (trava) GravarDesejos(); if (!Ajustes.AvisarPreco) return;
        avisar(l.Count == 1 ? l[0].Nome + " por R$ " + (l[0].Preco / 100m).ToString("0.00").Replace('.', ',') : l.Count + " jogos da sua lista em bom preço", l.Count == 1 ? "Na " + l[0].Loja : string.Join(", ", l.Take(3).Select(j => j.Nome)));
    }
}
