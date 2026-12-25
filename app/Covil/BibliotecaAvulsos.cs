// Pedidos sobre jogos avulsos e o tamanho em disco dos jogos cuja loja não informa (GOG, Ubisoft, EA, Xbox e avulsos).
using System.Text.Json;
using System.Text.Json.Nodes;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    Avulsos avulsos; Avulsos.Um tirado;
    IEnumerable<string> PastasDeJogos() => jogos.Values.Select(j => j.Inst?.Pasta).Concat(outros.Values.Select(o => o.Posse?.Pasta)).Where(p => !string.IsNullOrEmpty(p)).ToList();

    bool PedidoAvulso(string acao, string id, JsonObject m)
    {
        string num = id.StartsWith("avulso:") ? id[7..] : "";
        switch (acao)
        {
            case "avulso-escolher":
                janela.NaTela(() =>
                {
                    using var d = new OpenFileDialog { Title = "Escolha o programa do jogo", Filter = "Programas (*.exe)|*.exe", CheckFileExists = true };
                    try { if (d.ShowDialog(janela) == DialogResult.OK && !FazParte(Path.GetFullPath(d.FileName))) janela.Enviar(new { tipo = "avulso", nome = avulsos.Escolher(d.FileName, PastasDeJogos()) }); } catch (Exception e) { Avisar(e.Message); }
                    Fim("avulso-escolher");
                });
                return true;
            case "avulso-por": janela.NaTela(async () => { string n = avulsos.Por((string)m["nome"]); if (n == "") return; await Ler(); if (outros.ContainsKey("avulso:" + n)) MostrarTela?.Invoke("jogo", "avulso:" + n); }); return true;
            case "avulso-nome" when num != "": avulsos.Renomear(num, (string)m["nome"]); _ = Ler(); return true;
            case "avulso-tirar" when num != "": tirado = avulsos.Tirar(num); _ = Ler(); return true;
            case "avulso-devolver": avulsos.Devolver(tirado); tirado = null; _ = Ler(); return true;
            case "avulso-pasta":
                janela.NaTela(() =>
                {
                    using var d = new FolderBrowserDialog { Description = "Pasta dos jogos de fora das lojas", UseDescriptionForTitle = true, SelectedPath = Ajustes.PastaAvulsos };
                    if (d.ShowDialog(janela) == DialogResult.OK) { if (Path.GetPathRoot(d.SelectedPath) == d.SelectedPath) Avisar("Escolha uma pasta, não o disco inteiro"); else { Ajustes.PastaAvulsos = d.SelectedPath; MandarAvulsos(); _ = Ler(); } }
                    Fim("avulso-pasta");
                });
                return true;
            case "avulso-pasta-padrao": Ajustes.PastaAvulsos = ""; MandarAvulsos(); _ = Ler(); return true;
            case "avulso-pasta-abrir": try { Directory.CreateDirectory(Ajustes.PastaAvulsos); } catch { } Abrir(Ajustes.PastaAvulsos); return true;
        }
        return false;
    }
    void MandarAvulsos() => janela.Enviar(new { tipo = "avulsos", pasta = Ajustes.PastaAvulsos, padrao = Ajustes.PastaAvulsos == Ajustes.PadraoAvulsos });

    // ---- espaço em disco ----
    sealed class Medida { public long Bytes { get; set; } public DateTime Quando { get; set; } }
    Dictionary<string, Medida> tamanhos; bool medindo; static string ArquivoTamanhos => Path.Combine(Dados.Pasta, "tamanhos.json");
    long Tamanho(LojaDireta.Posse p) => p == null ? 0 : p.Tamanho > 0 ? p.Tamanho : tamanhos?.GetValueOrDefault(p.Pasta) is { } t ? (t.Bytes > 0 ? t.Bytes : -1) : 0; // -1: não deu para medir

    // Um de cada vez e sem pressa; vale por 3 dias
    async Task MedirPastas()
    {
        if (medindo) return; medindo = true;
        try
        {
            if (tamanhos == null) try { tamanhos = File.Exists(ArquivoTamanhos) ? JsonSerializer.Deserialize<Dictionary<string, Medida>>(File.ReadAllText(ArquivoTamanhos)) ?? new() : new(); } catch { tamanhos = new(); }
            var falta = outros.Values.Select(o => o.Posse).Where(p => p is { Tamanho: 0 } && p.Pasta != "" && !(tamanhos.TryGetValue(p.Pasta, out var t) && DateTime.Now - t.Quando < TimeSpan.FromDays(3))).Select(p => p.Pasta).Distinct().ToList(); if (falta.Count == 0) return;
            foreach (var p in falta)
            {
                if (Aberto != "") break; // com jogo aberto, o disco é dele
                long b = await Task.Run(() => { try { return new DirectoryInfo(p).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint }).Sum(f => f.Length); } catch { return 0L; } });
                tamanhos[p] = new Medida { Bytes = b, Quando = DateTime.Now }; if (!juntar.Enabled) juntar.Start();
            }
            File.WriteAllText(ArquivoTamanhos, JsonSerializer.Serialize(tamanhos));
        }
        catch (Exception e) { Dados.Log("tamanhos: " + e.Message); }
        finally { medindo = false; }
    }
}
