// Nome, tipo e arte de cada jogo, das páginas públicas da loja da Steam (sem conta e sem chave).
// Fica guardado em catalogo.json; cada jogo é conferido de novo depois de 30 dias.
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Covil.Lojas;

static class SteamCatalogo
{
    public sealed class Ficha
    {
        public string Nome { get; set; } = ""; public int Tipo { get; set; } = -1; public string Estudio { get; set; } = ""; public int Ano { get; set; }
        public string Capa { get; set; } = ""; public string Larga { get; set; } = ""; public DateTime Visto { get; set; }
    }

    const string Imagens = "https://shared.akamai.steamstatic.com/store_item_assets/";
    static string Arquivo => Path.Combine(Dados.Pasta, "catalogo.json");
    static Dictionary<int, Ficha> fichas;
    static readonly object trava = new();
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(40) };

    static Dictionary<int, Ficha> Fichas
    {
        get
        {
            lock (trava)
            {
                if (fichas != null) return fichas;
                try { if (File.Exists(Arquivo)) fichas = JsonSerializer.Deserialize<Dictionary<int, Ficha>>(File.ReadAllText(Arquivo)); } catch (Exception e) { Dados.Log("catálogo: " + e.Message); }
                return fichas ??= new();
            }
        }
    }

    public static Ficha De(int id) { lock (trava) return Fichas.GetValueOrDefault(id); }

    // Busca o que falta, em lotes. Devolve se chegou alguma novidade.
    public static async Task<bool> Completar(IEnumerable<int> ids, Action aCadaLote)
    {
        List<int> faltam;
        lock (trava) faltam = ids.Distinct().Where(i => !Fichas.TryGetValue(i, out var f) || DateTime.UtcNow - f.Visto > TimeSpan.FromDays(f.Tipo < 0 ? 2 : 30)).ToList();
        bool novo = false;
        foreach (var lote in faltam.Chunk(100))
        {
            var pedido = new JsonObject
            {
                ["ids"] = new JsonArray(lote.Select(i => (JsonNode)new JsonObject { ["appid"] = i }).ToArray()),
                ["context"] = new JsonObject { ["language"] = "brazilian", ["country_code"] = "BR", ["steam_realm"] = 1 },
                ["data_request"] = new JsonObject { ["include_assets"] = true, ["include_basic_info"] = true, ["include_release"] = true }
            };
            try
            {
                using var r = await http.GetAsync("https://api.steampowered.com/IStoreBrowseService/GetItems/v1/?input_json=" + Uri.EscapeDataString(pedido.ToJsonString()));
                if (!r.IsSuccessStatusCode) { Dados.Log("catálogo: a Steam respondeu " + (int)r.StatusCode); break; }
                var itens = JsonNode.Parse(await r.Content.ReadAsStringAsync())?["response"]?["store_items"] as JsonArray ?? new JsonArray();
                lock (trava)
                {
                    foreach (var i in lote) if (!Fichas.ContainsKey(i)) Fichas[i] = new Ficha { Visto = DateTime.UtcNow };
                    foreach (var n in itens) Guardar(n as JsonObject);
                    novo = true;
                    File.WriteAllText(Arquivo + ".tmp", JsonSerializer.Serialize(Fichas));
                    File.Move(Arquivo + ".tmp", Arquivo, true);
                }
                aCadaLote();
            }
            catch (Exception e) { Dados.Log("catálogo: " + e.Message); break; }
            await Task.Delay(700); // sem pressa: é um serviço dos outros
        }
        return novo;
    }

    static void Guardar(JsonObject n)
    {
        try
        {
            int id = (int?)n?["appid"] ?? 0; string nome = (string)n?["name"];
            if (id <= 0 || string.IsNullOrEmpty(nome)) return;
            var a = n["assets"]; string molde = (string)a?["asset_url_format"] ?? "";
            string Url(string k) { string f = (string)a?[k]; return molde == "" || string.IsNullOrEmpty(f) ? "" : Imagens + molde.Replace("${FILENAME}", f); }
            long lancado = (long?)n["release"]?["steam_release_date"] ?? 0;
            Fichas[id] = new Ficha
            {
                Nome = nome, Tipo = (int?)n["type"] ?? 0, Visto = DateTime.UtcNow, Capa = Url("library_capsule"), Larga = Url("library_hero"),
                Estudio = (string)(n["basic_info"]?["developers"] as JsonArray)?.FirstOrDefault()?["name"] ?? "",
                Ano = lancado > 0 ? DateTimeOffset.FromUnixTimeSeconds(lancado).Year : 0
            };
        }
        catch (Exception e) { Dados.Log("catálogo (ficha): " + e.Message); }
    }

    // Guarda a imagem em imagens\steam. Primeiro a que a Steam já tem no PC, depois a da loja.
    public static async Task<bool> Baixar(int id, bool larga)
    {
        string destino = Caminho(id, larga); if (File.Exists(destino)) return false;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            string local = Steam.ArteLocal(id, larga ? "library_hero.jpg" : "library_600x900.jpg");
            if (local != "") { File.Copy(local, destino, true); if (!larga) Encolher(destino); return true; }
            string url = larga ? De(id)?.Larga : De(id)?.Capa;
            if (string.IsNullOrEmpty(url)) return false;
            return await BaixarImagem(url, destino);
        }
        catch (Exception e) { Dados.Log("imagem " + id + ": " + e.Message); return false; }
    }

    // Capa no tamanho em que aparece (até 360 de largura, o bastante para tela de alta definição): a rolagem fica leve
    static bool Encolher(string arquivo)
    {
        try
        {
            byte[] b = File.ReadAllBytes(arquivo); using var m = new MemoryStream(b); using var i = Image.FromStream(m); if (i.Width <= 400) return false;
            using var p = new Bitmap(360, Math.Max(1, i.Height * 360 / i.Width), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(p)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality; using var a = new System.Drawing.Imaging.ImageAttributes(); a.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY); g.DrawImage(i, new Rectangle(0, 0, p.Width, p.Height), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, a); }
            using var q = new System.Drawing.Imaging.EncoderParameters(1); q.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 90L);
            string tmp = arquivo + ".mini"; p.Save(tmp, System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); File.Move(tmp, arquivo, true);
            return true;
        }
        catch (Exception e) { Dados.Log("capa (encolher): " + e.Message); return false; } // formato que o Windows não abre: fica como veio
    }

    // Capa pequena em JPEG, para mandar pela ponte
    public static byte[] Pequena(string arquivo, int largura)
    {
        try
        {
            using var m = new MemoryStream(File.ReadAllBytes(arquivo)); using var i = Image.FromStream(m); using var p = new Bitmap(largura, Math.Max(1, i.Height * largura / i.Width), System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(p)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.DrawImage(i, 0, 0, p.Width, p.Height); }
            using var q = new System.Drawing.Imaging.EncoderParameters(1); q.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 78L);
            using var s = new MemoryStream(); p.Save(s, System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), q); return s.ToArray();
        }
        catch { return Array.Empty<byte>(); }
    }

    // As capas baixadas antes da 0.5.1 eram grandes: encolhe uma vez, em segundo plano
    public static void EncolherAntigas()
    {
        string marca = Path.Combine(Dados.PastaImagens, "capas-pequenas"); if (File.Exists(marca)) return;
        try
        {
            Directory.CreateDirectory(Dados.PastaImagens); int n = 0;
            foreach (var a in Directory.GetFiles(Dados.PastaImagens, "*-capa.jpg", SearchOption.AllDirectories)) if (Encolher(a)) n++;
            File.WriteAllText(marca, ""); if (n > 0) Dados.Log("capas encolhidas: " + n);
        }
        catch (Exception e) { Dados.Log("capas antigas: " + e.Message); }
    }

    // Serve para qualquer loja: guarda uma imagem da internet neste PC
    public static async Task<bool> BaixarImagem(string url, string destino)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
            using var r = await http.GetAsync(url);
            if (!r.IsSuccessStatusCode || r.Content.Headers.ContentType?.MediaType?.StartsWith("image/") != true) return false;
            var b = await r.Content.ReadAsByteArrayAsync();
            await File.WriteAllBytesAsync(destino + ".tmp", b); if (destino.EndsWith("-capa.jpg")) Encolher(destino + ".tmp"); File.Move(destino + ".tmp", destino, true);
            return true;
        }
        catch (Exception e) { Dados.Log("imagem: " + e.Message); return false; }
    }

    public static string Caminho(int id, bool larga) => Path.Combine(Dados.PastaImagens, "steam", id + (larga ? "-larga.jpg" : "-capa.jpg"));
}
