// Pedidos sobre os clássicos: pasta, BIOS, emulador, saves e o andamento de abrir um jogo.
using System.Diagnostics;
using System.Text.Json.Nodes;
using Covil.Classicos;

namespace Covil;

sealed partial class Biblioteca
{
    LojaClassicos classicos; string preparando = ""; static bool Classico(string id) => id.StartsWith("classico:");
    void IniciarClassicos()
    {
        diretas.Add(classicos = new LojaClassicos()); classicos.Mudou = () => janela.NaTela(() => { if (!juntar.Enabled) juntar.Start(); });
        classicos.Andamento = (id, t) => janela.NaTela(() => { abriuEm = DateTime.Now; preparando = t == "" ? "" : id; janela.Enviar(new { tipo = "preparo", id, texto = t }); });
    }
    void MandarClassicos() => _ = Task.Run(() => { try { var m = classicos.ParaPagina(); janela.NaTela(() => janela.Enviar(m)); } catch (Exception e) { Dados.Log("clássicos: " + e.Message); } });
    static void Abrir(string pasta) { try { if (Directory.Exists(pasta)) Process.Start(new ProcessStartInfo(pasta) { UseShellExecute = true }); } catch (Exception e) { Dados.Log("abrir pasta: " + e.Message); } }

    bool PedidoClassico(string acao, string id, JsonObject m)
    {
        switch (acao)
        {
            case "classicos-pasta":
                janela.NaTela(() =>
                {
                    using var d = new FolderBrowserDialog { Description = "Pasta dos clássicos", UseDescriptionForTitle = true, SelectedPath = LojaClassicos.Raiz };
                    if (d.ShowDialog(janela) == DialogResult.OK)
                        if (Path.GetPathRoot(d.SelectedPath) == d.SelectedPath) Avisar("Escolha uma pasta, não o disco inteiro");
                        else try { LojaClassicos.Criar(d.SelectedPath); Ajustes.PastaClassicos = d.SelectedPath; classicos.Esquecer(); _ = LerEMandar(); } catch (Exception e) { Dados.Log("clássicos (pasta): " + e.Message); Avisar("Não consegui usar essa pasta"); }
                    Fim("classicos-pasta");
                });
                return true;
            case "classicos-sem-pasta": Ajustes.PastaClassicos = "-"; classicos.Esquecer(); _ = LerEMandar(); return true;
            case "classicos-abrir": Abrir(LojaClassicos.Raiz); return true;
            case "classicos-ver": MandarClassicos(); return true;
            case "classico-bios": if (LojaClassicos.Raiz != "" && Classicos.Console.De(id) is { } c) try { Abrir(LojaClassicos.AbrirBios(c)); } catch (Exception e) { Dados.Log("bios: " + e.Message); } return true;
            case "classico-emulador": if (Emuladores.Todos.Contains(id)) { Ajustes.PorEmulador(id, (bool?)m["meu"] == true ? Emuladores.NoPc(id) : ""); MandarClassicos(); } return true;
            case "classico-baixar-tudo" when Dados.Dev: // só o teste automático: confere se o endereço oficial de cada emulador ainda vale
                _ = Task.Run(async () => { foreach (var e in Emuladores.Todos) try { await Emuladores.Instalar(e, _ => { }, default); } catch (Exception x) { Dados.Log("emulador falhou: " + Emuladores.Nome(e) + ", " + x.Message); } Dados.Log("emuladores conferidos"); }); return true;
            case "classico-site": if (Emuladores.Todos.Contains(id)) Gratis.Abrir(Emuladores.Site(id)); return true;
            case "classico-escolher": // o próprio emulador da pessoa, apontado por ela
                if (Emuladores.Todos.Contains(id)) janela.NaTela(() =>
                {
                    using var d = new OpenFileDialog { Title = "Escolha o " + Emuladores.Nome(id), Filter = Emuladores.Programa(id) + "|" + Emuladores.Programa(id), CheckFileExists = true };
                    if (d.ShowDialog(janela) == DialogResult.OK && Path.GetFileName(d.FileName).Equals(Emuladores.Programa(id), StringComparison.OrdinalIgnoreCase)) { Ajustes.PorEmulador(id, d.FileName); Emuladores.Falhou.Remove(id); MandarClassicos(); }
                    Fim("classico-escolher" + id);
                });
                return true;
            case "classico-desistir": classicos.Desistir(); return true;
            case "sobre" when Classico(id): _ = SobreClassico(id); return true;
            case "pasta" when Classico(id): if (classicos.De(id) is { } r) Abrir(Path.GetDirectoryName(r.Caminho)); return true;
            case "save-guardar" when Classico(id):
                janela.NaTela(async () => { try { Avisar(await Task.Run(() => classicos.Guardar(id)) ? "Save guardado" : "O save já está guardado"); } catch (Exception e) { Dados.Log("save de clássico: " + e.Message); Avisar("Não consegui guardar o save"); } janela.Enviar(await Task.Run(() => classicos.EstadoDoSave(id))); Fim("save-guardar" + id); }); return true;
            case "save-voltar" when Classico(id):
                janela.NaTela(async () => { try { if (rodandoDireta != "" && Classico(rodandoDireta)) throw new Exception("Feche o jogo antes de voltar o save"); string v = (string)m["versao"]; await Task.Run(() => classicos.Voltar(id, v)); Avisar("Pronto, o save voltou"); } catch (Exception e) { Dados.Log("save de clássico (voltar): " + e.Message); Avisar(e.Message); } janela.Enviar(await Task.Run(() => classicos.EstadoDoSave(id))); Fim("save-voltar" + id); }); return true;
        }
        return false;
    }
    async Task LerEMandar() { await Ler(); MandarClassicos(); }
    async Task SobreClassico(string id)
    {
        var r = classicos.De(id); if (r == null) return; var (falta, save) = await Task.Run(() => (LojaClassicos.FaltaBios(r.Console), classicos.EstadoDoSave(id)));
        string U(string q) => File.Exists(LojaClassicos.Imagem(r.Id, q)) ? "https://imagens.covil.app/classico/" + r.Id + "-" + q + ".jpg" : "";
        janela.NaTela(() => { janela.Enviar(new { tipo = "sobre", id, texto = "", telas = Array.Empty<string>(), nota = 0, votos = 0, produto = "", app = 0, cenas = new[] { U("titulo"), U("cena") }.Where(x => x != "").ToList(), falta = falta ? r.Console.Chave : "" }); janela.Enviar(save); });
    }
    async Task FechouClassico(string id)
    {
        await Task.Delay(1500); // o emulador termina de gravar
        try { if (await Task.Run(() => classicos.Guardar(id))) { Dados.Log("save de clássico guardado"); janela.Enviar(await Task.Run(() => classicos.EstadoDoSave(id))); } }
        catch (Exception e) { Dados.Log("save de clássico: " + e.Message); Avisar("Não consegui guardar o save de " + NomeDoJogo(id)); }
    }
}
