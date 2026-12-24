// Novidades dos jogos: os avisos que cada estúdio publica na Steam (endereço público, sem login). As de um jogo aparecem
// na página dele; as últimas dos jogados há pouco aparecem no Início. Só texto: nada da página deles entra aqui.
using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Covil;

static class Noticias
{
    public sealed record Uma(int App, string Titulo, string Texto, string Url, long Quando, bool Patch);
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static readonly Dictionary<int, (DateTime Quando, List<Uma> Lista)> guardadas = new();

    public static async Task<List<Uma>> De(int app)
    {
        lock (guardadas) if (guardadas.TryGetValue(app, out var g) && DateTime.Now - g.Quando < TimeSpan.FromHours(6)) return g.Lista;
        try
        {
            var n = JsonNode.Parse(await http.GetStringAsync("https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/?count=8&maxlength=0&feeds=steam_community_announcements&format=json&appid=" + app))?["appnews"]?["newsitems"] as JsonArray ?? new();
            var l = n.OfType<JsonObject>().Select(x => new Uma(app, (string)x["title"] ?? "", Limpo((string)x["contents"] ?? ""), (string)x["url"] ?? "", (long?)x["date"] ?? 0, (x["tags"] as JsonArray ?? new()).Any(t => (string)t == "patchnotes"))).Where(x => x.Titulo != "" && x.Url.StartsWith("https://")).ToList();
            lock (guardadas) guardadas[app] = (DateTime.Now, l); return l;
        }
        catch (Exception e) { Dados.Log("novidades de " + app + ": " + e.Message); return null; }
    }
    static string Limpo(string t)
    {
        t = Regex.Replace(t, @"\[(img|previewyoutube|video)[^\]]*\].*?\[/\1\]|\{STEAM_CLAN_IMAGE\}\S*", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase); t = Regex.Replace(t, @"\[/?(h\d|p|list|olist|table|tr)[^\]]*\]|<br\s*/?>|\[\*\]", "\n", RegexOptions.IgnoreCase);
        t = WebUtility.HtmlDecode(Regex.Replace(t, @"\[/?[a-z0-9*]+(=[^\]]*)?[^\]]*\]|<[^>]+>|\\(?=\[)", " ", RegexOptions.IgnoreCase)); t = Regex.Replace(t, @"[ \t]+", " "); t = Regex.Replace(t, @"\s*\n\s*", "\n").Trim();
        return t.Length > 700 ? t[..700].TrimEnd() + "…" : t;
    }
}
