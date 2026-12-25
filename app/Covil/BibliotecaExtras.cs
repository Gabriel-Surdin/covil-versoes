// O que se junta à biblioteca: Loja (Precos), saves na nuvem (Saves), "sobre o jogo" (SteamDetalhes) e a ponte com a Ilhota.
using System.Text.Json.Nodes;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    sealed record Cartao(string Id, string Nome, string Loja, bool Instalado, int Minutos, long Ultima, string Capa);
    readonly List<Cartao> cartoes = new(); Precos precos; Ponte ponte; Precos.Meu meus = new(new(), new(), new()); HashSet<int> desejosVistos; // cópia pronta: a Loja e o Grátis leem de outra linha
    DateTime mudouEm; readonly Dictionary<string, string> capasDaPonte = new();

    public event Action<string, string, string> Aviso; // título, texto e a tela para onde leva
    public Action<string, string> MostrarTela;

    void IniciarExtras()
    {
        precos = new Precos(m => janela.NaTela(() => janela.Enviar(m)), () => meus, (t, x) => janela.NaTela(() => { Aviso?.Invoke(t, x, "loja"); ponte?.Avisar("preco", new { titulo = t, texto = x }); }));
        precos.DlcsQueTenho = () => SteamConta.Donos.ToHashSet(); ponte = new Ponte(AtenderPonte);
    }
    public void Fechar() => ponte?.Parar();

    string PastaDoJogo(string id) => id.StartsWith("steam:") ? jogos.GetValueOrDefault(Numero(id))?.Inst?.Pasta : outros.GetValueOrDefault(id).Posse?.Pasta;
    string NomeDoJogo(string id) => id.StartsWith("steam:") ? Nome(Numero(id)) : outros.TryGetValue(id, out var o) ? o.Item.Nome : "";

    // ---- abriu e fechou ----
    void Abriu(string id) { jogandoDesde = DateTime.Now; ConferirControle(); ponte?.Avisar("jogo-abriu", new { id, nome = NomeDoJogo(id) }); }
    async void Fechou(string id)
    {
        ConferirControle(); janela.Painel.Fechar(false); if (janela.Tv) janela.Mostrar(); // no sofá, o fim do jogo volta ao Covil
        string nome = NomeDoJogo(id), pasta = PastaDoJogo(id); ponte?.Avisar("jogo-fechou", new { id, nome }); if (Classico(id)) { await FechouClassico(id); return; }
        if (nome == "" || Saves.Pasta == "" || !Ajustes.SavesAuto) return;
        await Task.Delay(4000); // o jogo termina de gravar
        try { if (await Task.Run(() => Saves.Fazer(id, nome, pasta))) await MandarSaves(id); }
        catch (Exception e) { Dados.Log("save de " + id + ": " + e.Message); Avisar("Não consegui guardar o save de " + nome + ". " + e.Message); }
    }

    // ---- saves ----
    async Task MandarSaves(string id) { string n = NomeDoJogo(id), p = PastaDoJogo(id); if (n != "") janela.Enviar(await Task.Run(() => Saves.Estado(id, n, p))); }
    void MandarNuvens() => janela.Enviar(new { tipo = "nuvens", pasta = Saves.Pasta, opcoes = Saves.Nuvens().Select(x => new { nome = x.Nome, caminho = x.Caminho }).ToList() });

    void EscolherNuvem(string caminho)
    {
        if (caminho == "") { using var d = new FolderBrowserDialog { Description = "Onde guardar os saves", UseDescriptionForTitle = true }; if (d.ShowDialog(janela) != DialogResult.OK) { MandarNuvens(); return; } caminho = Path.GetFileName(d.SelectedPath) == "Covil Saves" ? d.SelectedPath : Path.Combine(d.SelectedPath, "Covil Saves"); }
        else if (Saves.Nuvens().All(x => x.Caminho != caminho)) return;
        try { Directory.CreateDirectory(caminho); Ajustes.PastaDosSaves = caminho; } catch (Exception e) { Dados.Log("saves (pasta): " + e.Message); Avisar("Não consegui usar essa pasta"); }
        MandarNuvens();
    }

    bool PedidoExtra(string acao, string id, JsonObject m)
    {
        switch (acao)
        {
            case "loja-busca": _ = precos.Buscar(id); return true;
            case "loja-lista": _ = precos.Listar(id, (string)m["ordem"] ?? "", (bool?)m["promo"] ?? false, (int?)m["n"] ?? 48); return true;
            case "loja-girar": precos.Girar(true); return true;
            case "ver-na-loja":
                string vn = NomeDoJogo(id), vp = Numero(id) > 0 && precos.Achar(Numero(id)) is { Length: > 0 } v1 ? v1 : precos.Achar(vn); if (vp == "") Avisar("Não achei esse jogo na Loja"); else janela.Enviar(new { tipo = "abrir-produto", id = vp, nome = vn }); return true;
            case "abrir-steam": if (int.TryParse(id, out int sa) && sa > 0) Gratis.Abrir("https://store.steampowered.com/app/" + sa + "/"); return true;
            case "novidades": if (int.TryParse(id, out int na) && na > 0) _ = Task.Run(async () => { var l = await Noticias.De(na); janela.NaTela(() => janela.Enviar(new { tipo = "novidades", app = na, falhou = l == null, itens = l ?? new() })); }); return true;
            case "abrir-novidade": _ = Task.Run(async () => { if (int.TryParse(id, out int xa) && (await Noticias.De(xa))?.FirstOrDefault(x => x.Url == (string)m["url"]) is { } n) Gratis.Abrir(n.Url); }); return true;
            case "loja-conferir": _ = precos.Conferir(true); return true;
            case "produto": _ = precos.Produto(id); return true;
            case "ficha": if (int.TryParse(id, out int fa) && fa > 0) _ = Ficha(fa); return true;
            case "analises": if (int.TryParse(id, out int aa) && aa > 0) { bool todas = (bool?)m["todas"] ?? false; string cur = (string)m["cursor"] ?? ""; _ = Task.Run(async () => { var r = await SteamFicha.Analises(aa, todas, cur); janela.NaTela(() => janela.Enviar(r)); }); } return true;
            case "dlcs": if (int.TryParse(id, out int da) && da > 0) _ = Dlcs(da); return true;
            case "comprar": precos.Comprar(id, (string)m["loja"], (string)m["onde"] == "app"); return true;
            case "atualizar-tudo": janela.NaTela(() => _ = AtualizarTudo(true)); return true;
            case "desejo": precos.Desejar(id, (bool?)m["quer"] ?? false, (int?)m["alvo"] ?? 0); return true;
            case "fonte-precos": Gratis.Abrir("https://isthereanydeal.com/"); return true;
            case "nuvem": janela.NaTela(() => EscolherNuvem(id)); return true;
            case "nuvem-desligar": Ajustes.PastaDosSaves = ""; MandarNuvens(); return true;
            case "sobre": _ = Sobre(id); _ = MandarSaves(id); return true;
            case "save-guardar":
                janela.NaTela(async () =>
                {
                    string n = NomeDoJogo(id), p = PastaDoJogo(id);
                    try { bool fez = await Task.Run(() => Saves.Fazer(id, n, p)); Avisar(fez ? "Save guardado" : "O save já está guardado"); } catch (Exception e) { Dados.Log("save de " + id + ": " + e.Message); Avisar(e.Message); }
                    await MandarSaves(id); Fim("save-guardar" + id);
                });
                return true;
            case "save-voltar":
                janela.NaTela(async () =>
                {
                    string n = NomeDoJogo(id), p = PastaDoJogo(id);
                    try { if (rodandoDireta == id || "steam:" + rodando == id) throw new Exception("Feche o jogo antes de voltar o save"); string v = (string)m["versao"]; await Task.Run(() => Saves.Voltar(id, n, p, v)); Avisar("Pronto, o save voltou"); }
                    catch (Exception e) { Dados.Log("save (voltar) de " + id + ": " + e.Message); Avisar(e.Message); }
                    await MandarSaves(id); Fim("save-voltar" + id);
                });
                return true;
        }
        return false;
    }

    // ---- novidades dos jogados há pouco, para o Início ----
    async Task MandarNoticias()
    {
        var l = Unicos().Where(c => Numero(c.Id) > 0 && c.Ultima > 0).OrderByDescending(c => c.Ultima).Take(8).ToList(); if (l.Count == 0 || Aberto != "") return; var r = new List<(Cartao Jogo, Noticias.Uma N)>(); long limite = DateTimeOffset.Now.AddDays(-14).ToUnixTimeSeconds();
        foreach (var c in l) if ((await Noticias.De(Numero(c.Id)))?.FirstOrDefault() is { } n && n.Quando > limite) r.Add((c, n));
        janela.NaTela(() => janela.Enviar(new { tipo = "noticias", itens = r.OrderByDescending(x => x.N.Quando).Take(3).Select(x => new { id = x.Jogo.Id, app = x.N.App, titulo = x.N.Titulo, quando = x.N.Quando, patch = x.N.Patch }).ToList() }));
    }

    // ---- menu do ícone perto do relógio ----
    public sealed record NoMenu(string Id, string Nome, string Capa);
    public (NoMenu Aberto, List<NoMenu> Recentes, int Gratis, string Baixando) ParaMenu()
    {
        NoMenu M(Cartao c) => c == null ? null : new(c.Id, c.Nome, c.Capa); int dp = DownloadsDaPonte().Count;
        return (M(cartoes.FirstOrDefault(c => c.Id == Aberto)), Unicos().Where(c => c.Instalado && c.Id != Aberto).OrderByDescending(c => c.Ultima).Take(5).Select(M).ToList(), gratis.Quantos(), dp == 0 ? "" : dp.ToString());
    }

    // ---- página do jogo ----
    async Task Ficha(int app)
    {
        var f = await Task.Run(() => SteamFicha.Buscar(app)); if (SteamDetalhes.De(app) == null) await SteamDetalhes.Buscar(new[] { app }); var d = SteamDetalhes.De(app); var c = SteamConta.Donos.Contains(app) || jogos.ContainsKey(app) ? await Task.Run(() => SteamFicha.Conquistas(app)) : null; var pc = await Task.Run(SteamFicha.Pc);
        janela.NaTela(() => janela.Enviar(new { tipo = "ficha", app, falhou = f == null, ficha = f, nota = d?.Nota ?? 0, votos = d?.Votos ?? 0, conquistas = c, pc }));
    }
    async Task Dlcs(int app)
    {
        var f = await Task.Run(() => SteamFicha.Buscar(app)); var ids = (f?["dlcs"] as JsonArray ?? new()).Select(x => (int)x).ToList(); await SteamDetalhes.Buscar(ids, TimeSpan.FromDays(1));
        var itens = await Task.Run(() => precos.Dlcs(ids, SteamConta.Donos)); janela.NaTela(() => janela.Enviar(new { tipo = "dlcs", app, itens }));
    }
    async Task Sobre(string id)
    {
        string nome = NomeDoJogo(id); int app = Numero(id);
        if (app == 0 && nome != "") { if (artes?.GetValueOrDefault(Chave(nome)) == null) await ProcurarArte(nome); app = artes?.GetValueOrDefault(Chave(nome))?.Id ?? 0; }
        string produto = app > 0 && precos.Achar(app) is { Length: > 0 } x ? x : precos.Achar(nome); if (app > 0) await SteamDetalhes.Buscar(new[] { app }); var d = SteamDetalhes.De(app);
        janela.NaTela(() => janela.Enviar(new { tipo = "sobre", id, texto = d?.Texto ?? "", telas = d?.Telas ?? new(), nota = d?.Nota ?? 0, votos = d?.Votos ?? 0, produto, app }));
    }

    // ---- ponte ----
    Task<T> NoFio<T>(Func<T> f) { var t = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously); janela.NaTela(() => { try { t.TrySetResult(f()); } catch (Exception e) { t.TrySetException(e); } }); return t.Task; }

    // O mesmo jogo em duas lojas conta uma vez: o instalado, senão o jogado por último
    List<Cartao> Unicos()
    {
        var fora = (Listas()["escondidos"] as JsonArray ?? new()).Select(x => (string)x).ToHashSet();
        return cartoes.Where(c => !fora.Contains(c.Id)).GroupBy(c => c.Loja == "classico" ? c.Id : Chave(c.Nome)).Select(g => g.OrderByDescending(c => c.Instalado).ThenByDescending(c => c.Ultima).First()).ToList();
    }
    object ParaPonte(Cartao c) => new { id = c.Id, nome = c.Nome, loja = c.Loja, instalado = c.Instalado, horas = Math.Round(c.Minutos / 60.0, 1), ultima = c.Ultima > 0 ? DateTimeOffset.FromUnixTimeSeconds(c.Ultima).LocalDateTime.ToString("s") : null, capa = CapaPequena(c.Capa) };
    string CapaPequena(string arquivo)
    {
        if (arquivo == "" || !File.Exists(arquivo)) return ""; lock (capasDaPonte) if (capasDaPonte.TryGetValue(arquivo, out var s)) return s;
        byte[] b = SteamCatalogo.Pequena(arquivo, 200); string r = b.Length is > 0 and <= 40 * 1024 ? "data:image/jpeg;base64," + Convert.ToBase64String(b) : ""; lock (capasDaPonte) return capasDaPonte[arquivo] = r;
    }
    string Aberto => rodandoDireta != "" ? rodandoDireta : rodando != 0 ? "steam:" + rodando : "";
    // Primeiro o que anda, depois a fila. A capa só vai no resumo: o aviso sai a cada segundo e tem que ser leve
    List<object> DownloadsDaPonte(bool comCapa = false)
    {
        string C(string id) => comCapa ? CapaPequena(cartoes.FirstOrDefault(c => c.Id == id)?.Capa ?? "") : null; int P(long f, long t) => t > 0 ? (int)Math.Min(100, f * 100 / t) : 0;
        return baixador.Fila.OrderByDescending(t => t.Estado is "baixando" or "instalando").Select(t => (object)new { id = t.Id, nome = t.Nome, estado = t.Estado, porcento = P(t.Baixado, t.Total), velocidade = t.Velocidade, pausa = true, capa = C(t.Id) })
            .Concat(steamBaixando.OrderByDescending(i => i.Ativo).Select(i => (object)new { id = "steam:" + i.Id, nome = Nome(i.Id), estado = i.Ativo ? "baixando" : "pausado", porcento = P(i.Baixado, i.Total), velocidade = i.Ativo ? medidas.GetValueOrDefault(i.Id).Vel : 0L, pausa = false, capa = C("steam:" + i.Id) })).ToList();
    }
    // Arte larga do jogo; se ainda não está no PC, pede e volta vazia (o aviso "mudou" diz quando chegar)
    string ArteLarga(string id)
    {
        int n = id.StartsWith("steam:") ? Numero(id) : 0; if (n > 0) return Imagem(n, true) ? SteamCatalogo.Caminho(n, true) : ""; if (!outros.TryGetValue(id, out var o)) return "";
        Arte(id, UrlDaArte(o, true), true); return File.Exists(Caminho(id, true)) ? Caminho(id, true) : "";
    }

    async Task<object> AtenderPonte(string tipo, JsonObject m)
    {
        string jogo = (string)m["jogo"] ?? "";
        switch (tipo)
        {
            case "resumo":
                var (abertoAgora, recentes, baixar) = await NoFio(() => (cartoes.FirstOrDefault(c => c.Id == Aberto), Unicos().Where(c => c.Ultima > 0 || c.Instalado).OrderByDescending(c => c.Ultima).Take(8).ToList(), DownloadsDaPonte(true)));
                return new { nome = "Covil", versao = Dados.Versao, jogando = abertoAgora == null ? null : ParaPonte(abertoAgora), jogandoDesde = abertoAgora == null || jogandoDesde == default ? null : jogandoDesde.ToString("s"), recentes = recentes.Select(ParaPonte).ToList(), downloads = baixar, gratisNovos = gratis.Quantos(), desejosNoPreco = precos.DesejosNoPreco() };
            case "buscar":
                string q = Chave((string)m["q"]); if (q == "") return new { jogos = Array.Empty<object>() };
                var achados = await NoFio(() => Unicos().Where(c => Chave(c.Nome).Contains(q)).OrderByDescending(c => Chave(c.Nome).StartsWith(q)).ThenByDescending(c => c.Instalado).ThenByDescending(c => c.Ultima).Take(8).ToList());
                return new { jogos = achados.Select(ParaPonte).ToList() };
            case "jogar" or "parar" or "instalar":
                return await NoFio<object>(() =>
                {
                    var c = cartoes.FirstOrDefault(x => x.Id == jogo) ?? throw new Exception("Não encontrei esse jogo");
                    if (tipo == "jogar" && !c.Instalado) throw new Exception("O jogo não está instalado"); if (tipo == "parar" && Aberto != jogo) throw new Exception("O jogo não está aberto");
                    if (tipo == "instalar" && c.Instalado) throw new Exception("O jogo já está instalado");
                    if (tipo == "instalar" && !jogo.StartsWith("steam:")) MostrarTela?.Invoke("jogo", jogo); // a pasta e o tamanho se escolhem no Covil
                    else Pedido(new JsonObject { ["acao"] = tipo, ["id"] = jogo });
                    return new { };
                });
            case "arte":
                string arq = await NoFio(() => cartoes.All(c => c.Id != jogo) ? throw new Exception("Não encontrei esse jogo") : ArteLarga(jogo)); byte[] ba = arq == "" ? Array.Empty<byte>() : SteamCatalogo.Pequena(arq, 1000);
                return new { jogo, arte = ba.Length is > 0 and <= 400 * 1024 ? "data:image/jpeg;base64," + Convert.ToBase64String(ba) : "" };
            case "voltar": return await NoFio<object>(() => { if (Aberto == "") throw new Exception("Nenhum jogo está aberto"); VoltarAoJogo(); return new { }; });
            case "abrir":
                string tela = (string)m["tela"] ?? "inicio"; if (tela is not ("inicio" or "biblioteca" or "jogo" or "loja" or "gratis" or "downloads" or "ajustes")) throw new Exception("Essa tela não existe");
                return await NoFio<object>(() => { if (tela == "jogo" && cartoes.All(c => c.Id != jogo)) throw new Exception("Não encontrei esse jogo"); MostrarTela?.Invoke(tela, jogo); return new { }; });
            case "download":
                return await NoFio<object>(() => { string id = (string)m["jogo"] ?? ""; if (baixador.De(id) == null) throw new Exception("Esse download é controlado pela loja"); switch ((string)m["acao"]) { case "pausar": baixador.Pausar(id); break; case "continuar": baixador.Continuar(id); break; default: throw new Exception("Isso não dá para fazer daqui"); } return new { }; });
            default: throw new Exception("Pedido desconhecido");
        }
    }
    // No máximo um aviso a cada 3 s; o que ficou para trás sai na próxima batida, para ninguém perder a última mudança
    bool mudouPendente;
    public event Action Mudou; public bool Conhece(string id) => cartoes.Any(c => c.Id == id);
    void AvisarMudou() { Mudou?.Invoke(); mudouPendente = DateTime.Now - mudouEm < TimeSpan.FromSeconds(3); if (mudouPendente) return; mudouEm = DateTime.Now; ponte?.Avisar("mudou", new { }); }
}
