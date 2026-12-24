// O que o botão Home faz e o que o painel por cima do jogo mostra e pede.
using System.Text.Json.Nodes;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    DateTime jogandoDesde; string jogoDoPainel = "";
    public void ConferirControle() => Controle.Acordado = janela.Visible || Aberto != "";

    // Com o Covil na frente, o botão abre o menu dele; com um jogo, o painel; sem nada, não faz nada
    public void ApertouHome()
    {
        if (janela.Painel.Aberto) { janela.Painel.Fechar(true); return; }
        if (janela.NaFrente) { janela.Enviar(new { tipo = "home" }); return; }
        if (!Ajustes.BotaoHome) return; if (Aberto != "") AbrirPainel(); else if (janela.Tv) janela.Mostrar(); // minimizado no Modo TV: volta
    }
    // Traz a janela do jogo para a frente; se não achar, tira o Covil do caminho
    public async void VoltarAoJogo()
    {
        string pasta = PastaDoJogo(Aberto) ?? ""; IntPtr h = IntPtr.Zero;
        try { h = await Task.Run(() => { var l = Processos.Na(pasta); var a = IntPtr.Zero; foreach (var p in l) { try { if (a == IntPtr.Zero) a = p.MainWindowHandle; } catch { } p.Dispose(); } return a; }); } catch { }
        if (h != IntPtr.Zero) global::Covil.Painel.Trazer(h); if (h == IntPtr.Zero || janela.NaFrente) janela.WindowState = FormWindowState.Minimized; Dados.Log("voltou ao jogo" + (h == IntPtr.Zero ? " (janela não achada)" : ""));
    }
    public void AbrirPainel()
    {
        string id = Aberto; var c = cartoes.FirstOrDefault(x => x.Id == id); if (c == null) return; jogoDoPainel = id; var o = outros.GetValueOrDefault(id);
        string U(string f) => !string.IsNullOrEmpty(f) && File.Exists(f) && Path.GetFullPath(f).StartsWith(Path.GetFullPath(Dados.PastaImagens)) ? "https://imagens.covil.app/" + Path.GetRelativePath(Dados.PastaImagens, f).Replace('\\', '/') : "";
        _ = janela.Painel.Abrir(new { tipo = "jogo", id, nome = c.Nome, capa = U(c.Capa), minutos = jogandoDesde == default ? 0 : (int)(DateTime.Now - jogandoDesde).TotalMinutes, total = c.Minutos, rapido = Rapido(id) != "", save = Classico(id) || Saves.Pasta != "" });
        _ = SaveDoPainel(id);
    }
    async Task SaveDoPainel(string id) { string n = NomeDoJogo(id), p = PastaDoJogo(id); try { var e = await Task.Run(() => Classico(id) ? classicos.EstadoDoSave(id) : Saves.Estado(id, n, p)); var j = System.Text.Json.JsonSerializer.SerializeToNode(e); janela.Painel.Mandar(new { tipo = "save", tem = (bool?)j["tem"] == true && (string)j["pasta"] is { Length: > 0 } }); } catch (Exception e) { Dados.Log("painel (save): " + e.Message); } }

    // Save rápido só nos emuladores que o Covil preparou
    string Rapido(string id) { var c = Classico(id) ? classicos.De(id)?.Console : null; return c == null || Classicos.Emuladores.Meu(c.Emu) ? "" : c.Emu is "retroarch" or "pcsx2" ? c.Emu : ""; }

    public async void PedidoDoPainel(JsonObject m)
    {
        string id = jogoDoPainel;
        switch ((string)m?["tipo"])
        {
            case "continuar": janela.Painel.Fechar(true); break;
            case "covil": janela.Painel.Fechar(false); janela.Mostrar(); break;
            case "fechar-jogo": janela.Painel.Fechar(true); Pedido(new JsonObject { ["acao"] = "parar", ["id"] = id }); break;
            case "guardar":
                { string n = NomeDoJogo(id), p = PastaDoJogo(id), t; try { bool novo = await Task.Run(async () => Classico(id) ? classicos.Guardar(id) : await Saves.Fazer(id, n, p)); t = novo ? "Save guardado" : "O save já está guardado"; } catch (Exception e) { Dados.Log("painel (guardar): " + e.Message); t = "Não consegui guardar o save"; } janela.Painel.Mandar(new { tipo = "disse", texto = t }); }
                break;
            case "rapido":
                bool salva = (bool?)m["salvar"] == true; string emu = Rapido(id); janela.Painel.Fechar(true); for (int i = 0; i < 20 && !janela.Painel.JogoNaFrente; i++) await Task.Delay(100); await Task.Delay(500); // o emulador volta do pause
                try
                {
                    if (!janela.Painel.JogoNaFrente) { Dados.Log("save rápido: o jogo não voltou para a frente"); break; } // a tecla iria para outro programa
                    if (emu == "retroarch") global::Covil.Painel.Apertar((byte)(salva ? 0x71 : 0x73)); // F2 e F4
                    else if (emu == "pcsx2") global::Covil.Painel.Apertar((byte)(salva ? 0x70 : 0x72)); // F1 e F3
                    Dados.Log("save rápido: " + (salva ? "guardar" : "voltar"));
                }
                catch (Exception e) { Dados.Log("save rápido: " + e.Message); }
                break;
        }
    }
}
