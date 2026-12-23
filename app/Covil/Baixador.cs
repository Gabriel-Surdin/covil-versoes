// Fila de downloads que o próprio Covil faz (lojas diretas). Um de cada vez; a fila continua depois de fechar o app,
// parada, esperando a pessoa mandar seguir. Tudo aqui roda na linha da janela, menos o download em si.
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Covil;

sealed class Tarefa
{
    public string Id { get; set; } = ""; public string Nome { get; set; } = ""; public string Pasta { get; set; } = "";
    public long Total { get; set; } public long Baixado { get; set; }
    public string Estado { get; set; } = "fila"; // fila, baixando, pausado, instalando, erro
    public string Erro { get; set; } = "";
    public bool Atualizar { get; set; } // versão nova de um jogo já instalado
    public bool Nova { get; set; }      // a pasta do jogo foi criada por este download (só então pode ser apagada)
    [JsonIgnore] public string Loja => Id[..Id.IndexOf(':')];
    [JsonIgnore] public string Numero => Id[(Id.IndexOf(':') + 1)..];
    [JsonIgnore] public CancellationTokenSource Parar;
    [JsonIgnore] public Task Trabalho;
    [JsonIgnore] public long Velocidade, Antes; [JsonIgnore] public DateTime Medida;
}

sealed class Baixador
{
    static string Arquivo => Path.Combine(Dados.Pasta, "downloads.json");
    public List<Tarefa> Fila { get; } = new();
    readonly Func<string, Lojas.LojaDireta> loja; readonly Action mudou; readonly Action<Tarefa> pronto;

    public Baixador(Func<string, Lojas.LojaDireta> loja, Action mudou, Action<Tarefa> pronto)
    {
        this.loja = loja; this.mudou = mudou; this.pronto = pronto;
        try { if (File.Exists(Arquivo)) foreach (var t in JsonSerializer.Deserialize<List<Tarefa>>(File.ReadAllText(Arquivo)) ?? new()) { if (loja(t.Loja) == null) continue; if (t.Estado != "erro") t.Estado = "pausado"; Fila.Add(t); } }
        catch (Exception e) { Dados.Log("downloads (ler): " + e.Message); }
    }

    public Tarefa De(string id) => Fila.FirstOrDefault(t => t.Id == id);
    public bool Trabalhando => Fila.Any(t => t.Estado is "baixando" or "instalando");

    void Mudou()
    {
        try { File.WriteAllText(Arquivo + ".tmp", JsonSerializer.Serialize(Fila)); File.Move(Arquivo + ".tmp", Arquivo, true); } catch (Exception e) { Dados.Log("downloads (gravar): " + e.Message); }
        mudou();
    }

    public void Adicionar(string id, string nome, string pasta, bool atualizar = false)
    {
        if (De(id) == null) Fila.Add(new Tarefa { Id = id, Nome = nome, Pasta = pasta, Atualizar = atualizar });
        Mudou(); Seguir();
    }

    async void Seguir()
    {
        if (Trabalhando || Fila.FirstOrDefault(x => x.Estado == "fila") is not { } t) return;
        t.Estado = "baixando"; t.Erro = ""; t.Medida = default; t.Velocidade = 0; t.Parar = new(); Mudou();
        try
        {
            t.Trabalho = Task.Run(() => loja(t.Loja).Baixar(t, t.Parar.Token));
            await t.Trabalho;
            Fila.Remove(t); Dados.Log("pronto: " + t.Nome); Mudou(); pronto(t);
        }
        catch (OperationCanceledException) when (t.Parar.IsCancellationRequested) { if (t.Estado is "baixando" or "instalando") t.Estado = "pausado"; }
        catch (Exception e)
        {
            Dados.Log("download " + t.Id + ": " + e.Message);
            t.Estado = "erro"; t.Erro = e is HttpRequestException or IOException or TimeoutException or TaskCanceledException ? "A internet ou a loja falhou" : e.Message;
        }
        Mudou(); Seguir();
    }

    public void Pausar(string id) { var t = De(id); if (t == null || t.Estado is not ("baixando" or "fila")) return; bool ia = t.Estado == "baixando"; t.Estado = "pausado"; Dados.Log("pausado: " + t.Nome); if (ia) t.Parar.Cancel(); else Mudou(); }
    public async void Continuar(string id)
    {
        var t = De(id); if (t == null || t.Estado is not ("pausado" or "erro")) return;
        t.Estado = "fila"; Mudou();
        try { if (t.Trabalho != null) await t.Trabalho; } catch { } // espera o anterior soltar os arquivos
        Seguir();
    }

    public async void Cancelar(string id)
    {
        var t = De(id); if (t == null || t.Estado == "instalando" || t.Atualizar && t.Baixado > 0) return; // parar uma atualização no meio estragaria o jogo
        Fila.Remove(t); t.Estado = "pausado"; t.Parar?.Cancel(); Mudou();
        try { if (t.Trabalho != null) await t.Trabalho; } catch { }
        try { await Task.Run(() => loja(t.Loja).LimparDownload(t)); } catch (Exception e) { Dados.Log("download (limpar): " + e.Message); }
        Seguir();
    }

    // Velocidade média, medida de tempos em tempos
    public void Medir()
    {
        foreach (var t in Fila)
        {
            if (t.Estado != "baixando") { t.Velocidade = 0; continue; }
            double s = (DateTime.Now - t.Medida).TotalSeconds;
            if (t.Medida != default && s > .5) { long v = (long)Math.Max(0, (t.Baixado - t.Antes) / s); t.Velocidade = t.Velocidade == 0 ? v : (t.Velocidade * 2 + v) / 3; }
            t.Antes = t.Baixado; t.Medida = DateTime.Now;
        }
    }
}
