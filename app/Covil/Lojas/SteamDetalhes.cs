// Mais sobre cada jogo (descrição, imagens, nota), do catálogo público da loja da Steam. Usado na Loja e na página do jogo.
// Fica em detalhes.json por 14 dias. As imagens não são baixadas: a página mostra direto do endereço da Steam.
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Covil.Lojas;

static class SteamDetalhes
{
    public sealed class Det
    {
        public string Nome { get; set; } = ""; public string Imagem { get; set; } = ""; public string Larga { get; set; } = ""; public string Capa { get; set; } = ""; public string Texto { get; set; } = ""; public List<string> Telas { get; set; } = new();
        public int Nota { get; set; } public int Votos { get; set; } public string Estudio { get; set; } = ""; public int Ano { get; set; } public bool Adulto { get; set; } public bool Breve { get; set; }
        public bool? Gratis { get; set; } public bool Extra { get; set; } public int Preco { get; set; } = -1; public int Normal { get; set; } public DateTime Visto { get; set; }
    }
    public const string Imagens = "https://shared.akamai.steamstatic.com/store_item_assets/";
    static string Arquivo => Path.Combine(Dados.Pasta, "detalhes.json");
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(40) }; static readonly object trava = new(); static readonly SemaphoreSlim uma = new(1, 1);
    static Dictionary<int, Det> todos;
    static Dictionary<int, Det> Todos { get { lock (trava) { if (todos == null) try { todos = File.Exists(Arquivo) ? JsonSerializer.Deserialize<Dictionary<int, Det>>(File.ReadAllText(Arquivo)) : new(); } catch { } return todos ??= new(); } } }
    public static Det De(int id) { lock (trava) return Todos.GetValueOrDefault(id); }

    public static async Task<bool> Buscar(IEnumerable<int> ids, TimeSpan? validade = null)
    {
        List<int> faltam; var v = validade ?? TimeSpan.FromDays(14); lock (trava) faltam = ids.Where(i => i > 0).Distinct().Where(i => !Todos.TryGetValue(i, out var d) || d.Gratis == null /* ficha de antes da 0.13.1 */ || DateTime.UtcNow - d.Visto > v).ToList();
        if (faltam.Count == 0) return false; await uma.WaitAsync(); bool novo = false;
        try
        {
            foreach (var lote in faltam.Chunk(60))
            {
                var q = new JsonObject
                {
                    ["ids"] = new JsonArray(lote.Select(i => (JsonNode)new JsonObject { ["appid"] = i }).ToArray()), ["context"] = new JsonObject { ["language"] = "brazilian", ["country_code"] = "BR", ["steam_realm"] = 1 },
                    ["data_request"] = new JsonObject { ["include_assets"] = true, ["include_basic_info"] = true, ["include_release"] = true, ["include_reviews"] = true, ["include_screenshots"] = true }
                };
                using var r = await http.GetAsync("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(q.ToJsonString())); if (!r.IsSuccessStatusCode) { Dados.Log("detalhes: a Steam respondeu " + (int)r.StatusCode); break; }
                var itens = JsonNode.Parse(await r.Content.ReadAsStringAsync())?["response"]?["store_items"] as JsonArray ?? new();
                Dictionary<int, Det> copia;
                lock (trava)
                {
                    foreach (var i in lote) Todos[i] = new Det { Visto = DateTime.UtcNow, Gratis = false };
                    foreach (var n in itens) try { if ((int?)n?["appid"] is int id && (string)n["name"] is { Length: > 0 }) Todos[id] = Ler(n); } catch (Exception e) { Dados.Log("detalhes (ficha): " + e.Message); }
                    copia = new(Todos); novo = true;
                }
                File.WriteAllText(Arquivo + ".tmp", JsonSerializer.Serialize(copia)); File.Move(Arquivo + ".tmp", Arquivo, true); // fora da trava: gravar não pode fazer a janela esperar
                if (faltam.Count > 60) await Task.Delay(600);
            }
        }
        catch (Exception e) { Dados.Log("detalhes: " + e.Message); }
        finally { uma.Release(); }
        return novo;
    }

    static Det Ler(JsonNode n)
    {
        var a = n["assets"]; string molde = (string)a?["asset_url_format"] ?? ""; string U(params string[] ks) { foreach (var k in ks) if ((string)a?[k] is { Length: > 0 } f && molde != "") return Imagens + molde.Replace("${FILENAME}", f); return ""; }
        long quando = (long?)n["release"]?["steam_release_date"] ?? 0; var preco = n["best_purchase_option"]; int Num(JsonNode x) => x == null ? 0 : int.TryParse(x.ToString(), out var i) ? i : 0;
        return new Det
        {
            Nome = (string)n["name"], Imagem = U("header", "main_capsule"), Larga = U("library_hero", "header"), Capa = U("library_capsule"), Texto = (string)n["basic_info"]?["short_description"] ?? "", Visto = DateTime.UtcNow,
            Telas = (n["screenshots"]?["all_ages_screenshots"] as JsonArray ?? new()).Select(t => (string)t?["filename"] ?? "").Where(t => t != "").Take(8).Select(t => Imagens + t).ToList(),
            Nota = (int?)n["reviews"]?["summary_filtered"]?["percent_positive"] ?? 0, Votos = (int?)n["reviews"]?["summary_filtered"]?["review_count"] ?? 0,
            Estudio = (string)(n["basic_info"]?["developers"] as JsonArray)?.FirstOrDefault()?["name"] ?? "", Ano = quando > 0 ? DateTimeOffset.FromUnixTimeSeconds(quando).Year : 0, Breve = (bool?)n["release"]?["is_coming_soon"] ?? false,
            Adulto = (n["content_descriptorids"] as JsonArray ?? new()).Any(x => (int?)x is 3 or 4), Gratis = (bool?)n["is_free"] ?? false, Extra = ((int?)n["type"] ?? 0) != 0, Preco = preco == null ? -1 : Num(preco["final_price_in_cents"]), Normal = preco == null ? 0 : Math.Max(Num(preco["original_price_in_cents"]), Num(preco["final_price_in_cents"]))
        };
    }
}
