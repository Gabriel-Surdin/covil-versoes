// Jogos grátis para ficar: as promoções da Epic (página pública da loja) e o GamerPower.com, que junta as outras lojas
// e pede para ser citado. Confere a cada poucas horas e avisa quando surge um que a pessoa ainda não tem.
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Covil.Lojas;

namespace Covil;

sealed class Gratis
{
    public sealed class Oferta
    {
        public string Id { get; set; } = ""; public string Nome { get; set; } = ""; public string Loja { get; set; } = ""; public string Imagem { get; set; } = ""; public string Url { get; set; } = "";
        public string App { get; set; } = ""; public DateTime? De { get; set; } public DateTime? Ate { get; set; }
    }
    sealed class Guardado { public DateTime Quando { get; set; } public List<Oferta> Lista { get; set; } = new(); public HashSet<string> Avisados { get; set; } = new(); }

    static string Arquivo => Path.Combine(Dados.Pasta, "gratis.json");
    static readonly HttpClient http = Cliente();
    static HttpClient Cliente() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Covil/1.0"); return h; }
    readonly Action<object> enviar; readonly Func<HashSet<string>> tenho; readonly Action<string, string> avisar; readonly Func<string, string> naLoja;
    readonly HashSet<string> pedidas = new(); Guardado g = new(); bool conferindo, falhou;

    public Gratis(Action<object> enviar, Func<HashSet<string>> tenho, Action<string, string> avisar, Func<string, string> naLoja)
    {
        this.naLoja = naLoja; this.enviar = enviar; this.tenho = tenho; this.avisar = avisar;
        try { if (File.Exists(Arquivo)) g = JsonSerializer.Deserialize<Guardado>(File.ReadAllText(Arquivo)) ?? new(); } catch (Exception e) { Dados.Log("grátis (ler): " + e.Message); }
    }

    static string Chave(string n) => Regex.Replace((n ?? "").Normalize(NormalizationForm.FormD), @"[^\p{L}\p{Nd}]", "").ToLowerInvariant();
    List<Oferta> Valendo() => g.Lista.Where(o => o.Ate == null || o.Ate > DateTime.UtcNow).ToList();

    public void Mandar()
    {
        var meus = tenho().Select(Chave).ToHashSet();
        enviar(new
        {
            tipo = "gratis", chegou = g.Quando != default || falhou, falhou = falhou && g.Lista.Count == 0, epic = TemAppDaEpic(),
            itens = Valendo().OrderBy(o => o.De > DateTime.UtcNow).ThenBy(o => o.Ate ?? DateTime.MaxValue).Select(o => new { id = o.Id, nome = o.Nome, loja = o.Loja, de = o.De > DateTime.UtcNow ? o.De : null, ate = o.Ate, app = o.App != "", tenho = meus.Contains(Chave(o.Nome)), imagem = Imagem(o), produto = naLoja(o.Nome) }).ToList()
        });
    }

    string Imagem(Oferta o)
    {
        if (!o.Imagem.StartsWith("https://")) return "";
        string nome = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(o.Imagem)))[..16].ToLowerInvariant() + ".jpg", destino = Path.Combine(Dados.PastaImagens, "gratis", nome);
        if (File.Exists(destino)) return "https://imagens.covil.app/gratis/" + nome;
        if (pedidas.Add(nome)) _ = Task.Run(async () => { if (await SteamCatalogo.BaixarImagem(o.Imagem, destino)) Mandar(); });
        return "";
    }

    // Na hora em que um jogo começa ou deixa de ser grátis (a Epic troca às 13:00), a lista muda e o Covil pergunta de novo;
    // e repete depois de 2, 10 e 30 minutos, porque a loja às vezes demora a publicar os próximos. Chamado a cada batida.
    DateTime olhou = DateTime.UtcNow; readonly List<DateTime> repetir = new();
    public void Olhar()
    {
        var antes = olhou; var agora = olhou = DateTime.UtcNow; bool Passou(DateTime? d) => d > antes && d <= agora;
        if (g.Lista.Any(o => Passou(o.De) || Passou(o.Ate))) { Dados.Log("grátis: mudou de hora"); repetir.Clear(); repetir.AddRange(new[] { 2, 10, 30 }.Select(m => agora.AddMinutes(m))); Mandar(); _ = Conferir(true); }
        else if (repetir.RemoveAll(d => d <= agora) > 0) _ = Conferir(true);
        else if (agora - g.Quando > TimeSpan.FromHours(1) && agora - tentou > TimeSpan.FromMinutes(10)) _ = Conferir();
    }
    DateTime tentou;
    public async Task Conferir(bool agora = false)
    {
        if (conferindo || !agora && DateTime.UtcNow - g.Quando < TimeSpan.FromHours(1)) return; conferindo = true; tentou = DateTime.UtcNow;
        try
        {
            var l = new List<Oferta>(); bool epic = false, outras = false;
            try { l.AddRange(await DaEpic()); epic = true; } catch (Exception e) { Dados.Log("grátis (epic): " + e.Message); }
            try { l.AddRange((await DoGamerPower()).Where(o => l.All(x => Chave(x.Nome) != Chave(o.Nome)))); outras = true; } catch (Exception e) { Dados.Log("grátis (outras): " + e.Message); }
            falhou = !epic && !outras; if (falhou) { Mandar(); return; }
            if (!epic) l.AddRange(g.Lista.Where(o => o.App != "" && l.All(x => x.Id != o.Id))); if (!outras) l.AddRange(g.Lista.Where(o => o.App == "" && l.All(x => x.Id != o.Id)));
            g.Lista = l; g.Quando = DateTime.UtcNow;
            var meus = tenho().Select(Chave).ToHashSet(); var novos = Valendo().Where(o => !(o.De > DateTime.UtcNow) && !g.Avisados.Contains(o.Id) && !meus.Contains(Chave(o.Nome))).ToList();
            if (novos.Count > 0 && g.Avisados.Count > 0 && Ajustes.AvisarGratis) avisar(novos.Count == 1 ? novos[0].Nome + " está grátis" : novos.Count + " jogos novos de graça", novos.Count == 1 ? "Na " + novos[0].Loja : string.Join(", ", novos.Take(3).Select(o => o.Nome)));
            g.Avisados.UnionWith(l.Where(o => !(o.De > DateTime.UtcNow)).Select(o => o.Id)); if (g.Avisados.Count > 400) g.Avisados = l.Select(o => o.Id).ToHashSet();
            File.WriteAllText(Arquivo + ".tmp", JsonSerializer.Serialize(g)); File.Move(Arquivo + ".tmp", Arquivo, true);
            Dados.Log("grátis: " + Valendo().Count + " ofertas"); Mandar();
        }
        catch (Exception e) { Dados.Log("grátis: " + e.Message); }
        finally { conferindo = false; }
    }

    static async Task<List<Oferta>> DaEpic()
    {
        var o = JsonNode.Parse(await http.GetStringAsync(LojaDireta.End("store-site-backend-static-ipv4.ak.epicgames.com", "/freeGamesPromotions?locale=pt-BR&country=BR&allowCountries=BR"))); var l = new List<Oferta>();
        foreach (var e in o?["data"]?["Catalog"]?["searchStore"]?["elements"] as JsonArray ?? new())
        {
            JsonNode Gratis(string k) => (e?["promotions"]?[k] as JsonArray ?? new()).SelectMany(p => p?["promotionalOffers"] as JsonArray ?? new()).FirstOrDefault(p => (int?)p?["discountSetting"]?["discountPercentage"] == 0);
            var p = Gratis("promotionalOffers") ?? Gratis("upcomingPromotionalOffers"); string nome = (string)e?["title"] ?? ""; if (p == null || nome == "" || nome.StartsWith("Mystery Game")) continue;
            string slug = (string)(e["catalogNs"]?["mappings"] as JsonArray)?.FirstOrDefault(m => (string)m?["pageType"] == "productHome")?["pageSlug"] ?? (string)(e["offerMappings"] as JsonArray)?.FirstOrDefault()?["pageSlug"] ?? (string)e["productSlug"] ?? "";
            slug = Regex.Replace(slug, "/home$", ""); if (!Regex.IsMatch(slug, @"^[\w-]+$")) slug = "";
            string img = new[] { "OfferImageWide", "DieselStoreFrontWide", "featuredMedia", "Thumbnail" }.Select(t => (string)(e["keyImages"] as JsonArray)?.FirstOrDefault(k => (string)k?["type"] == t)?["url"]).FirstOrDefault(u => !string.IsNullOrEmpty(u)) ?? "";
            string tipo = (e["categories"] as JsonArray ?? new()).Any(c => ((string)c?["path"] ?? "").StartsWith("bundles")) ? "bundles" : "p";
            l.Add(new Oferta { Id = "epic:" + (string)e["id"], Nome = nome, Loja = "Epic", Imagem = img, De = Data((string)p["startDate"]), Ate = Data((string)p["endDate"]), Url = slug == "" ? "https://store.epicgames.com/pt-BR/free-games" : "https://store.epicgames.com/pt-BR/" + tipo + "/" + slug, App = slug == "" ? "" : "com.epicgames.launcher://store/" + tipo + "/" + slug });
        }
        return l;
    }
    static DateTime? Data(string t) => DateTime.TryParse(t, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d) ? d : null;

    static async Task<List<Oferta>> DoGamerPower()
    {
        var l = new List<Oferta>();
        foreach (var e in JsonNode.Parse(await http.GetStringAsync(LojaDireta.End("www.gamerpower.com", "/api/giveaways?platform=pc&type=game"))) as JsonArray ?? new())
        {
            string titulo = (string)e?["title"] ?? "", onde = (string)e?["platforms"] ?? "", url = (string)e?["open_giveaway_url"] ?? "", tudo = titulo + " " + onde + " " + (string)e?["instructions"] + " " + url;
            if ((string)e?["status"] != "Active" || !url.StartsWith("https://www.gamerpower.com/")) continue;
            string loja = Regex.IsMatch(tudo, "Prime Gaming|Amazon Prime|Amazon Games|luna.amazon", RegexOptions.IgnoreCase) ? "Prime" : onde.Contains("Epic") ? "Epic" : onde.Contains("Steam") ? "Steam" : onde.Contains("GOG") ? "GOG" : onde.Contains("Ubisoft") ? "Ubisoft" : Regex.IsMatch(onde, @"\b(Origin|EA)\b") ? "EA" : "";
            if (loja == "") continue; // chaves em sites desconhecidos ficam de fora
            string nome = Regex.Replace(Regex.Replace(titulo, @"\s*\((?:[^()]*)\)", ""), @"\s*(Steam Key\s*)?Giveaway\s*$", "", RegexOptions.IgnoreCase).Trim(); if (nome == "") continue;
            l.Add(new Oferta { Id = "gp:" + e["id"], Nome = nome, Loja = loja, Imagem = (string)e["image"] ?? "", Ate = Data((string)e["end_date"]), Url = url });
        }
        return l.GroupBy(o => Chave(o.Nome)).Select(x => x.First()).ToList();
    }

    static bool TemAppDaEpic() { try { using var k = Microsoft.Win32.Registry.ClassesRoot.OpenSubKey("com.epicgames.launcher"); return k != null; } catch { return false; } }

    // Só abre endereço que veio na própria lista
    public void Resgatar(string id, bool noApp)
    {
        if (id == "conferir") { _ = Conferir(true); return; }
        var o = g.Lista.FirstOrDefault(x => x.Id == id); if (o == null) return;
        string u = noApp && o.App != "" ? o.App : o.Url; if (!u.StartsWith("https://") && !u.StartsWith("com.epicgames.launcher://store/")) return;
        try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch (Exception e) { Dados.Log("grátis (abrir): " + e.Message); }
    }
    public static void AbrirFonte() => Abrir("https://www.gamerpower.com/");
    public static void Abrir(string u) { try { Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); } catch { } }
    public int Quantos() { var meus = tenho().Select(Chave).ToHashSet(); return Valendo().Count(o => !(o.De > DateTime.UtcNow) && !meus.Contains(Chave(o.Nome))); }
}
