// A parte da biblioteca que cuida das lojas atendidas pelo próprio Covil (LojaDireta): lista, downloads, jogo aberto e horas.
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    sealed class Horas { public double Minutos { get; set; } public long Ultima { get; set; } }

    readonly List<LojaDireta> diretas = new() { new Epic(), new Gog(), new Prime(), new Ubisoft(), new Ea(), new Xbox() };
    readonly System.Windows.Forms.Timer andamento = new() { Interval = 1000 };
    readonly Dictionary<string, (LojaDireta Loja, LojaDireta.Item Item, LojaDireta.Posse Posse)> outros = new();
    readonly HashSet<string> sincronizando = new();
    Baixador baixador; Dictionary<string, Horas> tempos = new(); List<object> daSteam = new();
    string rodandoDireta = "", abrindoDireta = ""; DateTime abriuEm, contadoAte; bool olhando; int batidas;

    static string ArquivoTempos => Path.Combine(Dados.Pasta, "tempos.json");
    LojaDireta Direta(string chave) => diretas.FirstOrDefault(d => d.Chave == chave);

    Gratis gratis;

    void IniciarDiretas()
    {
        diretas.Add(avulsos = new Avulsos()); IniciarClassicos();
        gratis = new Gratis(m => janela.NaTela(() => janela.Enviar(m)), () => meus.Nomes, (t, x) => janela.NaTela(() => { Aviso?.Invoke(t, x, "gratis"); ponte?.Avisar("gratis", new { titulo = t, texto = x }); }), n => precos?.Achar(n) ?? "");
        try { if (File.Exists(ArquivoTempos)) tempos = JsonSerializer.Deserialize<Dictionary<string, Horas>>(File.ReadAllText(ArquivoTempos)) ?? new(); } catch (Exception e) { Dados.Log("tempos: " + e.Message); }
        baixador = new Baixador(Direta, () => { MandarDownloads(); andamento.Enabled = baixador.Trabalhando; }, t => { _ = Ler(); if (!t.Atualizar) Pronto?.Invoke(t.Nome); });
        andamento.Tick += (s, e) => { baixador.Medir(); if (janela.Visible) MandarDownloads(); else AvisarDownloads(); andamento.Enabled = baixador.Trabalhando; };
    }

    async Task LerDiretas()
    {
        var inst = await Task.Run(() => diretas.Select(d => (d, d.Instalados())).ToList());
        outros.Clear();
        foreach (var (d, posses) in inst)
        {
            foreach (var i in d.Itens.ToList()) outros[d.Chave + ":" + i.Id] = (d, i, posses.GetValueOrDefault(i.Id));
            foreach (var (id, p) in posses) if (!outros.ContainsKey(d.Chave + ":" + id)) outros[d.Chave + ":" + id] = (d, new LojaDireta.Item { Id = id, Nome = p.Nome }, p);
            foreach (var id in d.Atualizar) if (Ajustes.AtualizarJogos && outros.TryGetValue(d.Chave + ":" + id, out var o) && o.Posse is { Abrir: "" } && rodandoDireta != d.Chave + ":" + id && baixador.De(d.Chave + ":" + id) == null) baixador.Adicionar(d.Chave + ":" + id, o.Item.Nome, Path.GetDirectoryName(o.Posse.Pasta) ?? "", true);
        }
        _ = ProcurarArtes(); _ = MedirPastas();
        if (outros.Count > 0 && batidas == 0) Dados.Log("lojas diretas: " + outros.Count + " jogos, " + outros.Values.Count(o => o.Posse != null) + " instalados");
    }

    async Task Sincronizar(LojaDireta d)
    {
        if (!sincronizando.Add(d.Chave)) return;
        try
        {
            await Task.Run(async () =>
            {
                if (await d.Sincronizar(() => janela.NaTela(() => _ = Ler()))) try { await d.ConferirAtualizacoes(); if (d.Atualizar.Count > 0) Dados.Log(d.Chave + ": " + d.Atualizar.Count + " com versão nova"); } catch (Exception e) { Dados.Log(d.Chave + " (versões): " + e.Message); }
            });
        }
        finally { sincronizando.Remove(d.Chave); }
        await Ler();
    }

    // ---- para a página ----
    void MandarDiretas(List<object> l)
    {
        foreach (var (id, o) in outros)
        {
            var t = tempos.GetValueOrDefault(id); cartoes.Add(new Cartao(id, o.Item.Nome, o.Loja.Chave, o.Posse != null, (int)(t?.Minutos ?? 0), t?.Ultima ?? 0, Caminho(id, false)));
            var rom = o.Loja == classicos ? classicos.De(id) : null;
            l.Add(new
            {
                console = rom?.Console.Curto ?? "", consoleNome = rom?.Console.Nome ?? "", nuvem = rom?.Nuvem ?? false,
                id, nome = o.Item.Nome, loja = o.Loja.Nome, com = NomeCom(id), direta = Direto(o), programa = o.Item.Fora != "" && o.Posse == null ? "o app da Epic" : o.Loja.Programa, instalado = o.Posse != null, tamanho = Tamanho(o.Posse), minutos = (int)(t?.Minutos ?? 0), ultima = t?.Ultima ?? 0,
                estudio = o.Item.Estudio, ano = o.Item.Ano, capa = Arte(id, UrlDaArte(o, false), false), larga = File.Exists(Caminho(id, true)) ? Endereco(id, true) : ""
            });
        }
        foreach (var id in outros.Keys.Where(i => tempos.ContainsKey(i)).OrderByDescending(i => tempos[i].Ultima).Take(8)) Arte(id, UrlDaArte(outros[id], true), true);
    }

    // O Covil mesmo instala e tira? (falso: quem faz é o programa da loja)
    static bool Direto((LojaDireta Loja, LojaDireta.Item Item, LojaDireta.Posse Posse) o) => o.Loja.TemConta && (o.Posse != null ? o.Posse.Abrir == "" : o.Item.Fora == "");

    static string Caminho(string id, bool larga) => Path.Combine(Dados.PastaImagens, id[..id.IndexOf(':')], id[(id.IndexOf(':') + 1)..] + (larga ? "-larga.jpg" : "-capa.jpg"));
    static string Endereco(string id, bool larga) => "https://imagens.covil.app/" + id.Replace(':', '/') + (larga ? "-larga.jpg" : "-capa.jpg");

    // Endereço da imagem guardada no PC; se ainda não tem, baixa uma vez e avisa a página quando chegar
    string Arte(string id, string url, bool larga)
    {
        string destino = Caminho(id, larga); if (File.Exists(destino)) return Endereco(id, larga);
        if (!string.IsNullOrEmpty(url) && pedidas.Add(url + destino)) _ = Task.Run(async () =>
        {
            await baixando.WaitAsync();
            try { if (await SteamCatalogo.BaixarImagem(url, destino)) janela.NaTela(() => { if (!juntar.Enabled) juntar.Start(); }); }
            finally { baixando.Release(); }
        });
        return "";
    }

    object EstadoDasLojas() => diretas.Where(d => d != avulsos && d != classicos && (d.TemConta || d.Itens.Count > 0 || outros.Values.Any(o => o.Loja == d))).Select(d => new { conta = "", programa = !d.TemConta, chave = d.Chave, nome = d.Nome, conectada = d.Conectada, entrar = d.PrecisaEntrar, quando = d.Quando, total = d.TemConta ? d.Itens.Count : outros.Values.Count(o => o.Loja == d) }).ToList();

    void AvisarDownloads() { if (ponte?.TemOuvinte == true) ponte.Avisar("download", new { downloads = DownloadsDaPonte() }); }
    void MandarDownloads() { AvisarDownloads(); janela.Enviar(new
    {
        tipo = "downloads",
        itens = baixador.Fila.OrderByDescending(t => t.Estado is "baixando" or "instalando").Select(t => (object)new { id = t.Id, nosso = true, estado = t.Estado, erro = t.Erro, ativo = t.Estado is "baixando" or "instalando", baixado = t.Baixado, total = t.Total, velocidade = t.Velocidade, atualizacao = t.Atualizar }).Concat(daSteam).ToList()
    }); }

    // ---- jogo aberto e horas ----
    void BaterDiretas()
    {
        if (mudouPendente) AvisarMudou();
        if (++batidas % 12 == 0 && janela.Visible) _ = ConferirInstalados();
        if (batidas == 1 || batidas % 240 == 0) { _ = gratis.Conferir(); _ = precos.Conferir(); }
        gratis.Olhar();
        if (batidas % 120 == 0) { precos.Girar(false); _ = MandarNoticias(); }
        string id = rodandoDireta != "" ? rodandoDireta : abrindoDireta; if (id == "" || olhando) return;
        string pasta = outros.GetValueOrDefault(id).Posse?.Pasta ?? ""; olhando = true;
        _ = Task.Run(() =>
        {
            bool aberto = false; try { var l = Processos.Na(pasta); aberto = l.Count > 0; l.ForEach(p => p.Dispose()); } catch { }
            janela.NaTela(() =>
            {
                olhando = false;
                if (aberto && rodandoDireta == "") { rodandoDireta = id; abrindoDireta = ""; contadoAte = DateTime.Now; Dados.Log("abriu: " + id); Abriu(id); Contar(id); MandarRodando(); }
                else if (aberto) { if (DateTime.Now - contadoAte > TimeSpan.FromMinutes(1)) Contar(id); }
                else if (rodandoDireta != "") { Contar(id); rodandoDireta = ""; Dados.Log("fechou: " + id); Fechou(id); MandarRodando(); Mandar(); }
                else if (preparando == "" && DateTime.Now - abriuEm > TimeSpan.FromSeconds(outros.GetValueOrDefault(id).Posse?.Abrir is { Length: > 0 } || Com.ContainsKey(id) ? 120 : 60)) { abrindoDireta = ""; MandarRodando(); }
            });
        });
    }

    void Contar(string id)
    {
        var h = tempos.TryGetValue(id, out var x) ? x : tempos[id] = new Horas();
        double m = (DateTime.Now - contadoAte).TotalMinutes; if (m is > 0 and < 5) h.Minutos += m; // um salto grande é o PC que dormiu
        contadoAte = DateTime.Now; h.Ultima = DateTimeOffset.Now.ToUnixTimeSeconds();
        try { File.WriteAllText(ArquivoTempos + ".tmp", JsonSerializer.Serialize(tempos)); File.Move(ArquivoTempos + ".tmp", ArquivoTempos, true); } catch (Exception e) { Dados.Log("tempos (gravar): " + e.Message); }
    }

    // Alguém instalou ou tirou um jogo por fora?
    async Task ConferirInstalados()
    {
        var agora = await Task.Run(() => diretas.SelectMany(d => d.Instalados().Keys.Select(k => d.Chave + ":" + k)).ToHashSet());
        if (!agora.SetEquals(outros.Where(o => o.Value.Posse != null).Select(o => o.Key))) await Ler();
    }

    // ---- pedidos da página. Verdadeiro = era de uma loja direta ----
    bool PedidoDireta(string acao, string id, JsonObject m)
    {
        if (acao == "resgatar") { gratis.Resgatar(id, (string)m["onde"] == "app"); return true; }
        if (acao == "fonte-gratis") { Gratis.AbrirFonte(); return true; }
        if (acao == "escolher-pasta") { janela.NaTela(() => EscolherPasta(id)); return true; }
        if (Direta(id) is { } loja) // pedido sobre a conta
        {
            switch (acao)
            {
                case "conectar":
                    janela.NaTela(async () =>
                    {
                        bool ok = false; try { ok = await loja.Entrar(janela); } catch (Exception e) { Dados.Log(id + " (entrar): " + e.Message); Avisar("Não consegui falar com a " + loja.Nome + " agora"); }
                        Mandar(); Fim("conectar" + id); if (ok) { Avisar("Conta conectada: " + loja.Nome); await Sincronizar(loja); }
                    });
                    break;
                case "sair-da-conta": loja.Sair(); _ = Ler(); break;
                case "atualizar":
                    janela.NaTela(async () =>
                    {
                        var antes = loja.Quando; await Sincronizar(loja); Fim("atualizar" + id);
                        Avisar(loja.PrecisaEntrar ? "A " + loja.Nome + " pediu para entrar de novo" : loja.Quando != antes ? "Biblioteca em dia" : "Não consegui falar com a " + loja.Nome + " agora");
                    });
                    break;
            }
            return true;
        }
        if (!id.Contains(':') || Direta(id[..id.IndexOf(':')]) == null) return false;
        if (acao == "pausar") baixador.Pausar(id);
        else if (acao == "continuar") baixador.Continuar(id);
        else if (acao == "cancelar") baixador.Cancelar(id);
        else if (outros.TryGetValue(id, out var o))
            switch (acao)
            {
                case "arte": Arte(id, UrlDaArte(o, true), true); break;
                case "info": _ = Info(id, o.Loja, o.Item.Id); break;
                case "info-antes": if (Direto(o) && o.Posse == null && !antecipando) _ = Antecipar(o.Loja, o.Item.Id); break;
                case "instalar" when !Direto(o):
                    if (!o.Loja.Pedir("instalar", o.Item)) { Fim("instalar" + id); Avisar("Não encontrei " + o.Loja.Programa + " neste PC"); }
                    break;
                case "instalar": if (o.Posse == null) baixador.Adicionar(id, o.Item.Nome, Ajustes.PastaDosJogos); break;
                case "jogar" when !Classico(id) && SumiuCom(id): break;
                case "jogar":
                    janela.NaTela(async () =>
                    {
                        abrindoDireta = id; abriuEm = DateTime.Now; MandarRodando();
                        try
                        {
                            if (Classico(id) && rodandoDireta != "" && Classico(rodandoDireta)) throw new Exception("Feche o clássico que está aberto primeiro");
                            if (baixador.De(id)?.Estado is "baixando" or "instalando") throw new Exception("O jogo está sendo atualizado");
                            if (!Classico(id) && o.Posse != null && Com.TryGetValue(id, out var exe)) { AbrirPrograma(exe, 0); Dados.Log("abriu com " + Path.GetFileName(exe) + ": " + id); }
                            else await o.Loja.Jogar(o.Item.Id, o.Posse ?? throw new Exception("O jogo não está instalado"));
                        }
                        catch (OperationCanceledException) { if (abrindoDireta == id) abrindoDireta = ""; janela.Enviar(new { tipo = "rodando", id = "", abrindo = "-" }); MandarRodando(); }
                        catch (Exception e)
                        {
                            if (abrindoDireta == id) abrindoDireta = "";
                            Dados.Log("jogar " + id + ": " + e.Message); if (e is not System.ComponentModel.Win32Exception { NativeErrorCode: 1223 }) Avisar(e.Message);
                            janela.Enviar(new { tipo = "rodando", id = "", abrindo = "-" }); MandarRodando();
                        }
                    });
                    break;
                case "parar": _ = Parar(id, o.Posse?.Pasta, false); break;
                case "parar-forca": _ = Parar(id, o.Posse?.Pasta, true); break;
                case "pasta": if (Directory.Exists(o.Posse?.Pasta)) Process.Start(new ProcessStartInfo(o.Posse.Pasta) { UseShellExecute = true }); break;
                case "desinstalar":
                    janela.NaTela(async () =>
                    {
                        try { await o.Loja.Desinstalar(o.Item.Id, o.Posse); await Ler(); Dados.Log("desinstalado: " + id); Avisar(o.Item.Nome + " foi desinstalado"); }
                        catch (Exception e) { Dados.Log("desinstalar " + id + ": " + e.Message); await Ler(); Avisar(e.Message); }
                        Fim("desinstalar" + id);
                    });
                    break;
            }
        return true;
    }

    // A pessoa está olhando um jogo que não tem: pergunta o tamanho antes de ela clicar em instalar. Um por vez
    bool antecipando;
    async Task Antecipar(LojaDireta loja, string numero) { antecipando = true; try { await loja.Medida(numero); } catch (Exception e) { Dados.Log("tamanho antes: " + e.Message); } finally { antecipando = false; } }

    // Tamanho, pasta e espaço livre, para a pergunta antes de instalar. O que o PC sabe vai na hora; o tamanho chega depois
    async Task Info(string id, LojaDireta loja, string numero)
    {
        var (tam, precisa) = loja.MedidaGuardada(numero); string erro = ""; MandarInfo(id, tam, "", precisa, tam == 0); if (tam > 0) return;
        try { (tam, precisa) = await loja.Medida(numero); } catch (Exception e) { Dados.Log("info " + id + ": " + e.Message); erro = e is HttpRequestException or TaskCanceledException ? "Não consegui falar com a " + loja.Nome + " agora" : e.Message; }
        MandarInfo(id, tam, erro, precisa);
    }
    void MandarInfo(string id, long tamanho, string erro, long precisa = 0, bool medindo = false)
    {
        string p = Ajustes.PastaDosJogos; long livre = 0; try { livre = new DriveInfo(Path.GetPathRoot(p)!).AvailableFreeSpace; } catch { }
        janela.Enviar(new { tipo = "info", id, tamanho, precisa, pasta = p, livre, erro, medindo });
    }

    void EscolherPasta(string id)
    {
        using var d = new FolderBrowserDialog { Description = "Onde guardar os jogos", UseDescriptionForTitle = true, SelectedPath = Directory.Exists(Ajustes.PastaDosJogos) ? Ajustes.PastaDosJogos : "" };
        if (d.ShowDialog(janela) == DialogResult.OK) Ajustes.PastaDosJogos = Path.GetPathRoot(d.SelectedPath) == d.SelectedPath ? Path.Combine(d.SelectedPath, "Jogos") : d.SelectedPath;
        MandarInfo(id, -1, "");
    }
}
