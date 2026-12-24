// A página completa de um jogo: texto, vídeos, imagens, requisitos, recursos, DLCs e análises, do endereço público da
// loja da Steam. Só é buscada quando alguém abre o jogo; fica guardada 3 dias. Também lê as conquistas dos arquivos da
// Steam deste PC e as peças do computador (que nunca saem dele).
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace Covil.Lojas;

static class SteamFicha
{
    static readonly HttpClient http = Cliente(); static string Pasta => Path.Combine(Dados.Pasta, "fichas");
    static HttpClient Cliente() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(25) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Covil"); return h; }
    static string T(JsonNode n) => n is JsonValue ? n.ToString() : ""; static int I(JsonNode n) => n is JsonValue && double.TryParse(n.ToString(), System.Globalization.CultureInfo.InvariantCulture, out var d) ? (int)d : 0;
    static JsonNode P(JsonNode n, string k) => n is JsonObject o ? o[k] : null; static IEnumerable<JsonNode> L(JsonNode n) => (n as JsonArray)?.Where(x => x != null) ?? Enumerable.Empty<JsonNode>(); // a Steam manda [] no lugar de {} quando está vazio
    static string S(JsonNode n) { string u = T(n).Replace("http://", "https://"); return u.StartsWith("https://") ? u : ""; }

    public static async Task<JsonObject> Buscar(int app)
    {
        string f = Path.Combine(Pasta, app + ".json"); JsonObject velha = null;
        try { if (File.Exists(f)) { velha = JsonNode.Parse(await File.ReadAllTextAsync(f)) as JsonObject; if (velha?["edicoes"] != null && DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromDays(3)) return velha; } } catch { }
        try
        {
            var r = P(JsonNode.Parse(await http.GetStringAsync("https://store.steampowered.com/api/appdetails?cc=BR&l=brazilian&appids=" + app)), app.ToString()); var d = P(r, "data"); if (d is not JsonObject) return velha;
            string idiomas = T(P(d, "supported_languages")); int br = idiomas.IndexOf("Brasil", StringComparison.OrdinalIgnoreCase); var req = P(d, "pc_requirements"); var lanc = P(d, "release_date");
            var o = new JsonObject
            {
                ["sobre"] = T(P(d, "about_the_game")), ["curta"] = T(P(d, "short_description")), ["devs"] = Textos(P(d, "developers")), ["pubs"] = Textos(P(d, "publishers")), ["lanc"] = T(P(lanc, "date")), ["breve"] = T(P(lanc, "coming_soon")) == "true",
                ["fotos"] = new JsonArray(L(P(d, "screenshots")).Take(16).Select(x => (JsonNode)new JsonObject { ["p"] = S(P(x, "path_thumbnail")), ["g"] = S(P(x, "path_full")) }).ToArray()),
                ["videos"] = new JsonArray(L(P(d, "movies")).Take(4).Select(x => (JsonNode)new JsonObject { ["nome"] = T(P(x, "name")), ["foto"] = S(P(x, "thumbnail")), ["hls"] = S(P(x, "hls_h264")), ["mp4"] = S(P(P(x, "mp4"), "max")) }).Where(x => (string)x["hls"] != "" || (string)x["mp4"] != "").ToArray()),
                ["recursos"] = new JsonArray(L(P(d, "categories")).Select(x => (JsonNode)I(P(x, "id"))).ToArray()), ["controle"] = T(P(d, "controller_support")), ["metacritic"] = I(P(P(d, "metacritic"), "score")),
                ["portugues"] = br < 0 ? "" : idiomas[br..Math.Min(idiomas.Length, br + 28)].Contains('*') ? "audio" : "texto", ["min"] = T(P(req, "minimum")), ["rec"] = T(P(req, "recommended")),
                ["dlcs"] = new JsonArray(L(P(d, "dlc")).Select(x => (JsonNode)I(x)).Where(x => (int)x > 0).Take(60).ToArray()), ["edicoes"] = Edicoes(d), ["base"] = I(P(P(d, "fullgame"), "appid")), ["baseNome"] = T(P(P(d, "fullgame"), "name"))
            };
            Directory.CreateDirectory(Pasta); await File.WriteAllTextAsync(f + ".tmp", o.ToJsonString()); File.Move(f + ".tmp", f, true); return o;
        }
        catch (Exception e) { Dados.Log("ficha: " + e.Message); return velha; }
    }
    // As versões que a Steam vende na página do jogo (padrão, Deluxe, completa...), com o preço de cada uma
    static JsonArray Edicoes(JsonNode d)
    {
        var l = new JsonArray();
        foreach (var s in L(P(d, "package_groups")).Where(g => T(P(g, "name")) == "default").SelectMany(g => L(P(g, "subs"))).Take(8))
        {
            string n = System.Net.WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Replace(T(P(s, "option_text")), "<[^>]+>", "")); int i = n.LastIndexOf(" - "); if (i > 0 && System.Text.RegularExpressions.Regex.IsMatch(n[i..], @"R\$|\d[.,]\d\d")) n = n[..i];
            int p = I(P(s, "price_in_cents_with_discount")); if (n.Trim() != "" && p > 0 && !l.Any(x => (string)x["nome"] == n.Trim())) l.Add(new JsonObject { ["nome"] = n.Trim(), ["preco"] = p });
        }
        return l;
    }
    static JsonArray Textos(JsonNode n) => new(L(n).Select(x => (JsonNode)T(x)).ToArray());

    // ---- análises ----
    public static async Task<object> Analises(int app, bool todas, string cursor)
    {
        async Task<JsonNode> Pagina(string idioma, string c, int n) => JsonNode.Parse(await http.GetStringAsync($"https://store.steampowered.com/ajaxappreviews/{app}?filter=summary&purchase_type=all&review_type=all&use_review_quality=1&filter_offtopic_activity=1&l=brazilian&num_per_page={n}&cursor={Uri.EscapeDataString(c)}&language={idioma}"));
        string id = todas ? "todas" : "br"; if (cursor == "") cursor = "*";
        try
        {
            var r = await Pagina(todas ? "all" : "brazilian", cursor, 10); var s = P(r, "query_summary"); JsonNode geral = null; if (cursor == "*") geral = todas ? s : P(await Pagina("all", "*", 1), "query_summary");
            object Resumo(JsonNode x) => x == null ? null : new { total = I(P(x, "total_reviews")), boas = I(P(x, "total_positive")), rotulo = T(P(x, "review_score_desc")) };
            var l = L(P(r, "reviews")).Select(x => { string t = T(P(x, "review")); var a = P(x, "author"); return new { id = T(P(x, "recommendationid")), texto = t[..Math.Min(3000, t.Length)], sim = T(P(x, "voted_up")) == "true", horas = Math.Round(I(P(a, "playtime_forever")) / 60.0, 1), uteis = I(P(x, "votes_up")), quando = I(P(x, "timestamp_created")), gratis = T(P(x, "received_for_free")) == "true", cedo = T(P(x, "written_during_early_access")) == "true" }; }).ToList();
            return new { tipo = "analises", app, idioma = id, primeira = cursor == "*", geral = Resumo(geral), aqui = Resumo(s), lista = l, cursor = l.Count >= 10 ? T(P(r, "cursor")) : "", falhou = false };
        }
        catch (Exception e) { Dados.Log("análises: " + e.Message); return new { tipo = "analises", app, idioma = id, primeira = cursor == "*", falhou = true }; }
    }

    // ---- conquistas: a Steam deste PC guarda um resumo dos jogos abertos na biblioteca dela ----
    public static object Conquistas(int app)
    {
        try
        {
            string pasta = Steam.Conta().Pasta; if (pasta == "") return null; string f = Path.Combine(pasta, "config", "librarycache", app + ".json"); if (!File.Exists(f)) return null;
            var d = L(JsonNode.Parse(File.ReadAllText(f))).OfType<JsonArray>().Where(x => x.Count > 1 && T(x[0]) == "achievements").Select(x => P(x[1], "data")).FirstOrDefault(); int total = I(P(d, "nTotal")); if (total == 0) return null;
            string Foto(string i) => i.StartsWith("https://") ? i : i == "" ? "" : "https://cdn.cloudflare.steamstatic.com/steamcommunity/public/images/apps/" + app + "/" + i;
            var l = new[] { "vecHighlight", "vecUnachieved", "vecAchievedHidden" }.SelectMany(k => L(P(d, k))).Select(x => new { id = T(P(x, "strID")), nome = T(P(x, "strName")), texto = T(P(x, "strDescription")), foto = Foto(T(P(x, "strImage"))), feita = T(P(x, "bAchieved")) == "true", quando = I(P(x, "rtUnlocked")), raro = Math.Round(double.TryParse(T(P(x, "flAchieved")), System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : 0, 1) })
                .Where(x => x.nome != "").DistinctBy(x => x.id).OrderByDescending(x => x.feita).ThenByDescending(x => x.quando).ToList();
            return new { feitas = I(P(d, "nAchieved")), total, lista = l };
        }
        catch (Exception e) { Dados.Log("conquistas: " + e.Message); return null; }
    }

    // ---- peças deste PC, para comparar com os requisitos ----
    [StructLayout(LayoutKind.Sequential)] struct Memoria { public uint Tamanho, Uso; public ulong Total, Livre, A, B, C, D, E; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memoria m);
    static object pc;
    public static object Pc()
    {
        if (pc != null) return pc;
        var m = new Memoria { Tamanho = (uint)Marshal.SizeOf<Memoria>() }; GlobalMemoryStatusEx(ref m); string cpu = "", gpu = "";
        try { using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"); cpu = (k?.GetValue("ProcessorNameString") as string ?? "").Trim(); } catch { }
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"); var l = new List<(string Nome, long Mem)>();
            foreach (var n in k?.GetSubKeyNames() ?? Array.Empty<string>()) if (n.Length == 4) try { using var s = k.OpenSubKey(n); if (s?.GetValue("DriverDesc") is string x && !new[] { "Basic", "Virtual", "Remote", "Parsec", "Meta ", "Hyper-V", "Mirror" }.Any(x.Contains)) l.Add((x, s.GetValue("HardwareInformation.qwMemorySize") is long q ? q : 0)); } catch { }
            gpu = l.OrderByDescending(x => x.Mem).Select(x => x.Nome).FirstOrDefault() ?? ""; // com duas placas, vale a de mais memória
        }
        catch { }
        return pc = new { cpu, gpu, ram = (int)Math.Round(m.Total / 1073741824.0) };
    }
}
