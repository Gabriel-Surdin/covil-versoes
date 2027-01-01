// A biblioteca: junta o que cada loja informa, guarda as listas da pessoa (favoritos, escondidos, coleções),
// acompanha downloads e o jogo aberto, e conta tudo para a página. Por enquanto só a Steam.
// O número de cada jogo na página é "loja:id" (ex.: "steam:620"), o mesmo que a ponte com a Ilhota vai usar.
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    sealed class Jogo { public int Id; public string Nome = ""; public Steam.Instalacao Inst; public int Minutos; public long Ultima; }

    readonly Janela janela;
    readonly System.Windows.Forms.Timer relogio = new() { Interval = 2500 }, juntar = new() { Interval = 600 };
    readonly SemaphoreSlim baixando = new(4);
    readonly HashSet<string> pedidas = new();
    Dictionary<int, Jogo> jogos = new();
    string assinatura = "";
    int rodando, abrindo, volta; DateTime abrindoDesde;
    bool lendo, comecou, primeira = true;
    readonly Dictionary<int, (long Bytes, DateTime Quando, long Vel)> medidas = new();
    HashSet<int> pendentes = new(); List<Steam.Instalacao> steamBaixando = new();

    public event Action<string> Pronto; // um jogo terminou de instalar

    public Biblioteca(Janela janela)
    {
        this.janela = janela;
        SteamConta.Carregar();
        IniciarDiretas(); IniciarExtras();
        relogio.Tick += (s, e) => Bater();
        juntar.Tick += (s, e) => { juntar.Stop(); Mandar(); };
    }

    // Chamado quando a página avisa que está pronta
    public void PaginaPronta()
    {
        if (!comecou)
        {
            comecou = true; relogio.Start(); _ = precos.Conferir(); _ = Task.Run(SteamCatalogo.EncolherAntigas); _ = Ler();
        }
        else Mandar();
        MandarNuvens(); MandarAvulsos(); MandarClassicos(); MandarAtualizando(); _ = MandarNoticias(); precos.PaginaPronta();
    }

    // ---- leitura ----
    async Task Ler()
    {
        if (lendo) { relendo = true; return; } lendo = true; // pediram no meio de uma leitura: lê de novo no fim, senão a novidade se perde
        try
        {
            var (inst, jog, ass) = await Task.Run(() => (Steam.Instalados(), Steam.Jogados(), Steam.Assinatura()));
            await LerDiretas();
            assinatura = ass;
            var novos = new Dictionary<int, Jogo>();
            Jogo J(int id) { if (!novos.TryGetValue(id, out var j)) novos[id] = j = new Jogo { Id = id }; return j; }
            foreach (var id in SteamConta.Donos) J(id);
            foreach (var i in inst) { var j = J(i.Id); j.Inst = i; j.Nome = i.Nome; }
            // O histórico da Steam guarda também jogo reembolsado ou emprestado: só dá horas a quem já está na lista, nunca põe jogo nela
            foreach (var (id, p) in jog) if (novos.TryGetValue(id, out var j)) { j.Minutos = p.Minutos; j.Ultima = p.Ultima; }
            jogos = novos;
            VerDownloads(inst);
            if (primeira) { primeira = false; Dados.Log("biblioteca: " + inst.Count + " instalados, " + jog.Count + " jogados, " + SteamConta.Donos.Count + " na conta, " + novos.Count + " na lista"); }
            _ = Completar(novos.Keys.OrderByDescending(i => novos[i].Inst != null).ThenByDescending(i => novos[i].Ultima).ToList());
        }
        catch (Exception e) { Dados.Log("biblioteca: " + e); }
        finally { lendo = false; if (relendo) { relendo = false; _ = Ler(); } }
    }

    // Busca nome e tipo do que ainda não tem ficha; enquanto isso a página conta quantos faltam
    int trazendo; bool relendo;
    async Task Completar(List<int> ids)
    {
        trazendo++; Mandar();
        try { await SteamCatalogo.Completar(ids, () => janela.NaTela(() => Mandar())); }
        finally { trazendo--; janela.NaTela(() => Mandar()); }
    }

    // Bate a cada 2,5 s com a janela à vista e a cada 10 s guardada
    void Bater()
    {
        if (!janela.Visible && ++volta % 4 != 0) return;
        OlharCom(); int r = SemFantasma(Steam.Rodando()); if (r == 0 && comAberto) r = comId;
        if (r != rodando || abrindo != 0 && (r == abrindo || DateTime.Now - abrindoDesde > TimeSpan.FromSeconds(45)))
        {
            int antes = rodando; rodando = r; abrindo = 0;
            MandarRodando();
            if (antes != 0 && antes != r) { Fechou("steam:" + antes); _ = Ler(); } // fechou um jogo: horas e última vez mudaram
            if (r != 0 && r != antes) Abriu("steam:" + r);
        }
        if (lendo) return;
        ConferirSePreciso(); BaterDiretas();
        _ = Task.Run(() =>
        {
            string a = Steam.Assinatura(); if (a == assinatura && pendentes.Count == 0) return;
            var inst = Steam.Instalados();
            janela.NaTela(() => { if (a != assinatura) _ = Ler(); else VerDownloads(inst); });
        });
    }

    // Às vezes o jogo fecha e a Steam continua dizendo que ele está aberto. Se o Covil viu o jogo rodando na pasta dele e
    // ele sumiu de lá, vale o que o Covil viu. Jogo que nunca apareceu na pasta (roda de outro lugar) segue a palavra da Steam.
    int steamId, steamSumiu, fantasma; bool steamVisto, steamOlhando;
    int SemFantasma(int r)
    {
        if (r != steamId) { steamId = r; steamSumiu = fantasma = 0; steamVisto = false; }
        if (r == 0) return 0;
        string pasta = jogos.GetValueOrDefault(r)?.Inst?.Pasta;
        if (!steamOlhando && !string.IsNullOrEmpty(pasta))
        {
            steamOlhando = true;
            _ = Task.Run(() =>
            {
                bool? aberto = null; try { aberto = Processos.JogoAberto(pasta); } catch { }
                janela.NaTela(() =>
                {
                    steamOlhando = false; if (r != steamId || aberto == null) return;
                    if (aberto == true) { steamVisto = true; steamSumiu = fantasma = 0; }
                    else if (steamVisto && ++steamSumiu >= 3) { steamVisto = false; fantasma = r; Dados.Log("fechou, mas a Steam ainda diz que está aberto: steam:" + r); } // um iniciador fecha antes de o jogo abrir: espera um pouco
                });
            });
        }
        return r == fantasma ? 0 : r;
    }

    void VerDownloads(List<Steam.Instalacao> inst)
    {
        var agora = inst.Where(i => i.Total > 0 || !i.Pronto).ToList(); steamBaixando = agora;
        foreach (var id in pendentes)
        {
            var i = inst.FirstOrDefault(x => x.Id == id);
            if (i != null && i.Pronto && i.Total == 0) { Dados.Log("pronto: " + Nome(id)); Pronto?.Invoke(Nome(id)); }
        }
        pendentes = agora.Select(i => i.Id).ToHashSet();
        long doRegistro = agora.Any(i => i.Ativo) ? Steam.Velocidade() : 0;
        var itens = agora.OrderByDescending(i => i.Ativo).Select(i =>
        {
            var m = medidas.GetValueOrDefault(i.Id); double seg = (DateTime.Now - m.Quando).TotalSeconds; long vel = m.Vel;
            if (m.Quando == default) medidas[i.Id] = (i.Baixado, DateTime.Now, 0);
            else if (i.Baixado != m.Bytes) { vel = (long)Math.Max(0, (i.Baixado - m.Bytes) / Math.Max(1, seg)); medidas[i.Id] = (i.Baixado, DateTime.Now, vel); }
            if (doRegistro > 0) vel = doRegistro;
            return new { id = "steam:" + i.Id, ativo = i.Ativo, baixado = i.Baixado, total = i.Total, velocidade = i.Ativo ? vel : 0, atualizacao = i.Tamanho > 0 && i.Pronto, estimado = i.Estimado };
        }).ToList();
        daSteam = itens.Cast<object>().ToList(); MandarDownloads();
    }

    string Nome(int id) => SteamCatalogo.De(id)?.Nome is { Length: > 0 } n ? n : jogos.GetValueOrDefault(id)?.Nome ?? "";

    // ---- para a página ----
    void Mandar()
    {
        var (conta, _) = Steam.Conta(); var listas = Listas();
        var l = new List<object>(); var ordem = new List<int>(); cartoes.Clear();
        foreach (var j in jogos.Values)
        {
            var f = SteamCatalogo.De(j.Id); string nome = Nome(j.Id);
            if (nome == "") continue;                                         // ainda sem ficha
            if (f != null && f.Tipo > 0 && !(j.Inst != null && f.Tipo == 1)) continue; // DLC, programa, vídeo (demo instalada fica)
            if (f == null || f.Tipo < 0) { if (j.Inst == null) continue; }
            bool capa = Imagem(j.Id, false);
            l.Add(new
            {
                id = "steam:" + j.Id, nome, loja = "Steam", com = NomeCom("steam:" + j.Id), instalado = j.Inst?.Pronto == true, tamanho = j.Inst?.Tamanho ?? 0, minutos = j.Minutos, ultima = j.Ultima,
                estudio = f?.Estudio ?? "", ano = f?.Ano ?? 0, capa = capa ? Url(j.Id, false) : "", larga = File.Exists(SteamCatalogo.Caminho(j.Id, true)) ? Url(j.Id, true) : ""
            });
            ordem.Add(j.Id); cartoes.Add(new Cartao("steam:" + j.Id, nome, "steam", j.Inst?.Pronto == true, j.Minutos, j.Ultima, SteamCatalogo.Caminho(j.Id, false)));
        }
        MandarDiretas(l); var tinha = meus; var deLoja = cartoes.Where(c => c.Loja != "classico").ToList(); meus = new(jogos.Keys.ToHashSet(), deLoja.Select(c => c.Nome).ToHashSet(), deLoja.Select(c => (Numero(c.Id), c.Nome, c.Minutos, c.Ultima)).ToList());
        if (!ReferenceEquals(desejosVistos, SteamConta.Desejos)) { desejosVistos = SteamConta.Desejos; precos.ContaMudou(); }
        else if (!tinha.Apps.SetEquals(meus.Apps) || !tinha.Nomes.SetEquals(meus.Nomes)) precos.Renovar(); // a vitrine não oferece o que a pessoa já tem
        // a arte grande só dos que aparecem no Início; as outras vêm quando a página do jogo abre
        foreach (var id in ordem.OrderByDescending(i => jogos[i].Ultima).Take(8)) Imagem(id, true);
        janela.Enviar(new
        {
            tipo = "biblioteca", jogos = l, lojas = EstadoDasLojas(), listas, faltam = trazendo > 0 ? jogos.Keys.Count(i => SteamCatalogo.De(i) == null) : 0,
            steam = new { instalada = Steam.Pasta != "", conta, conectada = SteamConta.Conectada, entrar = SteamConta.PrecisaEntrar, quando = SteamConta.Quando }
        });
        MandarRodando(); gratis.Mandar(); AvisarMudou();
    }

    void MandarRodando() { Mudou?.Invoke(); janela.Enviar(new { tipo = "rodando", id = rodandoDireta != "" ? rodandoDireta : rodando == 0 ? "" : "steam:" + rodando, abrindo = abrindoDireta != "" ? abrindoDireta : abrindo == 0 ? "" : "steam:" + abrindo }); }

    static string Url(int id, bool larga) => "https://imagens.covil.app/steam/" + Path.GetFileName(SteamCatalogo.Caminho(id, larga));

    // Já tem a imagem? Se não, pede uma vez e avisa a página quando chegar
    bool Imagem(int id, bool larga)
    {
        if (File.Exists(SteamCatalogo.Caminho(id, larga))) return true;
        var f = SteamCatalogo.De(id);
        if (!pedidas.Add(id + (larga ? "L" : "C") + (f == null ? "?" : ""))) return false;
        _ = Task.Run(async () =>
        {
            await baixando.WaitAsync();
            try { if (await SteamCatalogo.Baixar(id, larga)) janela.NaTela(() => { if (!juntar.Enabled) juntar.Start(); }); }
            finally { baixando.Release(); }
        });
        return false;
    }

    // ---- pedidos da página ----
    static int Numero(string id) => id != null && id.StartsWith("steam:") && int.TryParse(id[6..], out int n) ? n : 0;

    public void Pedido(JsonObject m)
    {
        string acao = (string)m["acao"]; int id = Numero((string)m["id"]);
        if (PedidoClassico(acao, (string)m["id"] ?? "", m)) return;
        if (PedidoExtra(acao, (string)m["id"] ?? "", m)) return;
        if (PedidoAbrirCom(acao, (string)m["id"] ?? "", m)) return;
        if (PedidoAvulso(acao, (string)m["id"] ?? "", m)) return;
        if (PedidoDireta(acao, (string)m["id"] ?? "", m)) return;
        if (acao is not ("conectar" or "sair-da-conta" or "atualizar" or "downloads") && !jogos.ContainsKey(id)) return;
        switch (acao)
        {
            case "conectar": janela.NaTela(async () => { bool ok = await SteamConta.Entrar(janela, true); if (ok) await Ler(); else Mandar(); Fim("conectarsteam"); if (ok) Avisar("Conta conectada: Steam"); }); break;
            case "sair-da-conta": SteamConta.Sair(); _ = Ler(); break;
            case "atualizar": janela.NaTela(async () => { if (SteamConta.Conectada) await SteamConta.Entrar(janela, false); bool chegou = SteamConta.Respondeu; await Ler(); Fim("atualizarsteam"); Avisar(SteamConta.PrecisaEntrar ? "A Steam pediu para entrar de novo" : chegou ? "Biblioteca em dia" : "Não consegui falar com a Steam agora"); }); break;
            case "arte": Imagem(id, true); break;
            case "jogar" when SumiuCom("steam:" + id): break;
            case "jogar" when Com.TryGetValue("steam:" + id, out var exe): JogarCom(id, exe); break;
            case "jogar":
                if (Steam.Pedir("jogar", id)) { abrindo = id; abrindoDesde = DateTime.Now; MandarRodando(); } else SemSteam(acao, id); break;
            case "instalar": if (Steam.Pedir("instalar", id)) { } else SemSteam(acao, id); break;
            case "desinstalar": if (Steam.Pedir("desinstalar", id)) Avisar("Confirme na janela da Steam"); else SemSteam(acao, id); break;
            case "verificar": if (Steam.Pedir("verificar", id)) Avisar("A Steam está conferindo os arquivos"); else SemSteam(acao, id); break;
            case "downloads": if (!Steam.Pedir("downloads")) SemSteam(acao, 0); break;
            case "pasta":
                string p = jogos[id].Inst?.Pasta;
                if (Directory.Exists(p)) Process.Start(new ProcessStartInfo(p) { UseShellExecute = true });
                break;
            case "parar": _ = Parar("steam:" + id, jogos[id].Inst?.Pasta, false); break;
            case "parar-forca": _ = Parar("steam:" + id, jogos[id].Inst?.Pasta, true); break;
        }
    }

    void Avisar(string texto) => janela.Enviar(new { tipo = "avisar", texto });
    void SemSteam(string acao, int id) { Fim(acao + (id == 0 ? "" : "steam:" + id)); MandarRodando(); Avisar("Não encontrei a Steam neste PC"); }
    void Fim(string acao) => janela.Enviar(new { tipo = "fim", acao }); // solta o botão que ficou esperando

    // Pede para o jogo fechar; se ele não der ouvidos, encerra. Só sobra pergunta quando o Windows não deixa (jogo aberto como administrador)
    readonly HashSet<string> parando = new();
    async Task Parar(string id, string pasta, bool forcar)
    {
        if (string.IsNullOrEmpty(pasta) || !Directory.Exists(pasta)) { Dados.Log("parar: sem pasta, " + id); Fim("parar" + id); Fim("parar-forca" + id); Avisar("Não achei a pasta do jogo para fechar"); return; }
        if (!parando.Add(id)) return; bool sobrou = true; string como = "";
        try { (sobrou, como) = await Task.Run(() => Processos.Encerrar(pasta, forcar)); } catch (Exception e) { Dados.Log("parar: " + e.Message); } finally { parando.Remove(id); }
        Dados.Log("parar: " + id + ", " + (sobrou ? "não fechou" : como)); Fim("parar" + id); Fim("parar-forca" + id);
        if (sobrou)
        {
            if (forcar) { Avisar("Não consegui fechar o jogo"); return; }
            if (!janela.NaFrente) MostrarTela?.Invoke("jogo", id); // o pedido veio da Ilhota, da bandeja ou do painel
            janela.Enviar(new { tipo = "nao-fechou", id });
        }
        else if (rodando != 0 && id == "steam:" + rodando) { fantasma = steamId == rodando ? rodando : 0; steamVisto = false; if (comId == rodando) { comId = 0; comAberto = false; } Bater(); }
    }

    // ---- listas da pessoa ----
    static string ArquivoListas => Path.Combine(Dados.Pasta, "listas.json");

    static JsonObject Listas()
    {
        foreach (var a in new[] { ArquivoListas, ArquivoListas + ".bak" })
            try { if (File.Exists(a) && JsonNode.Parse(File.ReadAllText(a)) is JsonObject o) return o; } catch (Exception e) { Dados.Log("listas: " + e.Message); }
        return new JsonObject { ["favoritos"] = new JsonArray(), ["escondidos"] = new JsonArray(), ["colecoes"] = new JsonArray() };
    }

    // A página manda as listas inteiras; aqui só passa o que tem o formato certo
    public void GuardarListas(JsonObject m)
    {
        static JsonArray Ids(JsonNode n) => new((n as JsonArray ?? new()).Select(x => (string)x).Where(x => x is { Length: > 2 and < 80 }).Distinct().Select(x => (JsonNode)x).ToArray());
        var c = new JsonArray();
        foreach (var n in (m["colecoes"] as JsonArray ?? new()).Take(200))
        {
            string nome = ((string)n?["nome"] ?? "").Trim(), id = (string)n?["id"] ?? "";
            if (nome != "" && id != "") c.Add(new JsonObject { ["id"] = id[..Math.Min(40, id.Length)], ["nome"] = nome[..Math.Min(60, nome.Length)], ["jogos"] = Ids(n["jogos"]) });
        }
        var v = new JsonObject(); // jogo repetido em duas lojas: qual versão a pessoa escolheu
        foreach (var (k, n) in (m["versoes"] as JsonObject ?? new()).Take(2000)) if (k.Length is > 0 and < 200 && (string)n is { Length: > 2 and < 80 } x) v[k] = x;
        var o = new JsonObject { ["favoritos"] = Ids(m["favoritos"]), ["escondidos"] = Ids(m["escondidos"]), ["colecoes"] = c, ["versoes"] = v };
        try
        {
            File.WriteAllText(ArquivoListas + ".tmp", o.ToJsonString());
            if (File.Exists(ArquivoListas)) File.Replace(ArquivoListas + ".tmp", ArquivoListas, ArquivoListas + ".bak"); else File.Move(ArquivoListas + ".tmp", ArquivoListas);
        }
        catch (Exception e) { Dados.Log("listas (gravar): " + e.Message); }
    }
}
