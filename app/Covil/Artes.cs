// Capas para jogos de lojas que não têm capa boa (Prime, Ubisoft, EA, Xbox): procura o mesmo jogo na loja da Steam.
// Só vale nome igual (sem contar acento, pontuação e ®). O resultado fica em artes.json.
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    sealed class Achado { public int Id { get; set; } public DateTime Quando { get; set; } }
    static string ArquivoArtes => Path.Combine(Dados.Pasta, "artes.json");
    static readonly HttpClient httpArtes = new() { Timeout = TimeSpan.FromSeconds(20) };
    Dictionary<string, Achado> artes; bool procurando;

    static string Chave(string nome) => string.Concat((nome ?? "").Normalize(NormalizationForm.FormD).Where(c => char.IsLetterOrDigit(c) && CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)).ToLowerInvariant();

    string UrlDaArte((LojaDireta Loja, LojaDireta.Item Item, LojaDireta.Posse Posse) o, bool larga)
    {
        if (o.Loja == classicos) return ""; // as capas dos clássicos vêm de outro lugar
        string propria = larga ? o.Item.Larga : o.Item.Capa; if (!o.Loja.BuscaArte && propria != "") return propria;
        var a = artes?.GetValueOrDefault(Chave(o.Item.Nome)); if (a == null) return o.Loja.BuscaArte ? "" : propria; // ainda vai procurar
        var f = a.Id > 0 ? SteamCatalogo.De(a.Id) : null; string u = larga ? f?.Larga : f?.Capa;
        return string.IsNullOrEmpty(u) ? propria : u;
    }

    async Task ProcurarArtes()
    {
        if (procurando) return; procurando = true;
        try
        {
            if (artes == null) try { artes = File.Exists(ArquivoArtes) ? JsonSerializer.Deserialize<Dictionary<string, Achado>>(File.ReadAllText(ArquivoArtes)) ?? new() : new(); } catch { artes = new(); }
            var nomes = outros.Values.Where(o => o.Loja != classicos && (o.Loja.BuscaArte || o.Item.Capa == "")).Select(o => o.Item.Nome).Where(n => Chave(n) != "" && !(artes.TryGetValue(Chave(n), out var a) && (a.Id > 0 || DateTime.UtcNow - a.Quando < TimeSpan.FromDays(30)))).Distinct().ToList();
            if (nomes.Count == 0) return;
            int n = 0;
            foreach (var nome in nomes)
            {
                if (!await ProcurarArte(nome)) break;
                if (++n % 5 == 0) { GravarArtes(); Mandar(); }
                await Task.Delay(500); // sem pressa: é um serviço dos outros
            }
            GravarArtes(); Mandar();
        }
        finally { procurando = false; }
    }

    // Falso = sem internet, ou algo deu errado
    async Task<bool> ProcurarArte(string nome)
    {
                artes ??= new();
                try
                {
                    string t = await httpArtes.GetStringAsync("https://store.steampowered.com/api/storesearch/?l=brazilian&cc=BR&term=" + Uri.EscapeDataString(nome));
                    int id = (JsonNode.Parse(t)?["items"] as JsonArray ?? new()).Where(i => Chave((string)i?["name"]) == Chave(nome)).Select(i => (int?)i["id"] ?? 0).FirstOrDefault();
                    artes[Chave(nome)] = new Achado { Id = id, Quando = DateTime.UtcNow };
                    if (id > 0) await SteamCatalogo.Completar(new[] { id }, () => { });
                    return true;
                }
                catch (HttpRequestException) { return false; } // sem internet: tenta outra hora
                catch (Exception e) { Dados.Log("artes: " + e.Message); return false; }
    }
    void GravarArtes() { try { File.WriteAllText(ArquivoArtes + ".tmp", JsonSerializer.Serialize(artes)); File.Move(ArquivoArtes + ".tmp", ArquivoArtes, true); } catch (Exception e) { Dados.Log("artes (gravar): " + e.Message); } }
}
