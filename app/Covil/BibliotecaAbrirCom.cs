// "Abrir com…": o botão Jogar de um jogo pode usar outro programa (SKSE do Skyrim, SMAPI do Stardew, um gerenciador de mods).
// A escolha fica em abrir-com.json, por jogo. A página nunca manda um caminho: só o número de uma opção que o Covil achou ou que a pessoa escolheu na janela do Windows.
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Covil.Lojas;

namespace Covil;

sealed partial class Biblioteca
{
    static string ArquivoCom => Path.Combine(Dados.Pasta, "abrir-com.json");
    Dictionary<string, string> com; readonly Dictionary<string, List<string>> opcoesCom = new(); (string Id, string Exe) parteDe;
    Dictionary<string, string> Com { get { if (com == null) try { com = File.Exists(ArquivoCom) ? JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ArquivoCom)) : null; } catch (Exception e) { Dados.Log("abrir com: " + e.Message); } return com ??= new(); } }
    string NomeCom(string id) => Com.TryGetValue(id, out var x) ? NomeDoPrograma(x) : "";

    // Programas de mods conhecidos, que ficam dentro da pasta do jogo e precisam ser abertos no lugar dele
    static readonly (string Arquivo, string Nome)[] Conhecidos =
    {
        ("skse64_loader", "SKSE"), ("skse_loader", "SKSE"), ("sksevr_loader", "SKSE VR"), ("f4se_loader", "F4SE"), ("f4sevr_loader", "F4SE VR"), ("sfse_loader", "SFSE"), ("nvse_loader", "NVSE"), ("fose_loader", "FOSE"), ("obse_loader", "OBSE"), ("obse64_loader", "OBSE"),
        ("StardewModdingAPI", "SMAPI"), ("modengine2_launcher", "Mod Engine"), ("ersc_launcher", "Seamless Co-op"), ("ModOrganizer", "Mod Organizer")
    };
    static string NomeDoPrograma(string exe) { string n = Path.GetFileNameWithoutExtension(exe); return Conhecidos.FirstOrDefault(c => c.Arquivo.Equals(n, StringComparison.OrdinalIgnoreCase)).Nome ?? n; }

    bool PedidoAbrirCom(string acao, string id, JsonObject m)
    {
        if (!acao.StartsWith("abrir-com")) return false;
        if (Classico(id) || string.IsNullOrEmpty(PastaDoJogo(id))) return true;
        switch (acao)
        {
            case "abrir-com": janela.NaTela(() => _ = MandarCom(id)); break;
            case "abrir-com-usar":
                int n = (int?)m["n"] ?? -1; var l = opcoesCom.GetValueOrDefault(id);
                if (n < 0) UsarCom(id, ""); else if (l != null && n < l.Count) UsarCom(id, l[n]);
                break;
            case "abrir-com-parte": if (parteDe.Id == id) { UsarCom(id, parteDe.Exe); parteDe = default; } break;
            case "abrir-com-escolher":
                janela.NaTela(() =>
                {
                    using var d = new OpenFileDialog { Title = "Escolha o programa que abre o jogo", Filter = "Programas (*.exe)|*.exe", CheckFileExists = true, InitialDirectory = PastaDoJogo(id) ?? "" };
                    bool foi = false; try { if (d.ShowDialog(janela) == DialogResult.OK) { string exe = ConferirCom(d.FileName); UsarCom(id, exe); foi = true; janela.Enviar(new { tipo = "abrir-com-feito", id, nome = NomeDoPrograma(exe) }); } } catch (Exception e) { Avisar(e.Message); }
                    Fim("abrir-com-escolher" + id); if (!foi) _ = MandarCom(id);
                });
                break;
        }
        return true;
    }

    static string ConferirCom(string exe)
    {
        exe = Path.GetFullPath(exe); if (!File.Exists(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) throw new Exception("Escolha um programa (um arquivo .exe)");
        if (Regex.IsMatch(Path.GetFileName(exe), @"^(unins|uninst)", RegexOptions.IgnoreCase)) throw new Exception("Esse programa desinstala o jogo. Escolha outro");
        if (Processos.Dentro(exe, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) || Processos.Dentro(exe, Dados.Programa)) throw new Exception("Esse programa não abre o jogo");
        return exe;
    }

    void UsarCom(string id, string exe)
    {
        if (exe == "") Com.Remove(id); else Com[id] = exe;
        try { File.WriteAllText(ArquivoCom + ".tmp", JsonSerializer.Serialize(Com)); File.Move(ArquivoCom + ".tmp", ArquivoCom, true); } catch (Exception e) { Dados.Log("abrir com (gravar): " + e.Message); }
        Dados.Log("abrir com: " + id + " usa " + (exe == "" ? "o original" : Path.GetFileName(exe))); Mandar();
    }

    async Task MandarCom(string id)
    {
        string pasta = PastaDoJogo(id), atual = Com.GetValueOrDefault(id, "");
        var l = await Task.Run(() =>
        {
            var achados = new List<string>();
            try { achados = new DirectoryInfo(pasta).EnumerateFiles("*.exe", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true }).Where(f => Conhecidos.Any(c => c.Arquivo.Equals(Path.GetFileNameWithoutExtension(f.Name), StringComparison.OrdinalIgnoreCase))).Select(f => f.FullName).Take(6).ToList(); }
            catch (Exception e) { Dados.Log("abrir com (procurar): " + e.Message); }
            return achados;
        });
        if (atual != "" && !l.Contains(atual, StringComparer.OrdinalIgnoreCase)) l.Add(atual); opcoesCom[id] = l;
        janela.Enviar(new { tipo = "abrir-com", id, atual = l.FindIndex(x => x.Equals(atual, StringComparison.OrdinalIgnoreCase)), opcoes = l.Select(x => new { nome = NomeDoPrograma(x), arquivo = Path.GetFileName(x) }).ToList() });
    }

    // O programa escolhido em "Adicionar jogo" fica na pasta de um jogo que a pessoa já tem? Então ele é uma peça desse jogo, não outro jogo
    bool FazParte(string exe)
    {
        var dono = jogos.Values.Select(j => (Id: "steam:" + j.Id, Pasta: j.Inst?.Pasta)).Concat(outros.Where(o => o.Value.Loja != classicos && !string.Equals(o.Value.Posse?.Exe, exe, StringComparison.OrdinalIgnoreCase)).Select(o => (Id: o.Key, Pasta: o.Value.Posse?.Pasta)))
            .Where(x => Processos.Dentro(exe, x.Pasta)).OrderByDescending(x => x.Pasta.Length).FirstOrDefault();
        if (dono.Id == null || outros.Values.Any(o => string.Equals(o.Posse?.Exe, exe, StringComparison.OrdinalIgnoreCase))) return false;
        parteDe = (dono.Id, ConferirCom(exe)); janela.Enviar(new { tipo = "faz-parte", id = dono.Id, nome = NomeDoJogo(dono.Id), programa = NomeDoPrograma(exe) }); return true;
    }

    // ---- jogar ----
    // Falso = o jogo abre do jeito dele. Verdadeiro = o programa escolhido sumiu, e a página pergunta o que fazer
    bool SumiuCom(string id)
    {
        if (!Com.TryGetValue(id, out var exe) || File.Exists(exe)) return false;
        Dados.Log("abrir com: sumiu " + Path.GetFileName(exe)); janela.Enviar(new { tipo = "rodando", id = "", abrindo = "-" }); MandarRodando();
        if (!janela.NaFrente) MostrarTela?.Invoke("jogo", id); // o pedido veio da Ilhota ou da bandeja
        janela.Enviar(new { tipo = "sem-abrir-com", id, nome = NomeDoJogo(id), programa = NomeDoPrograma(exe) }); return true;
    }

    // A Steam reconhece o jogo pelo número: sem ele, muitos jogos se fecham e abrem de novo pelo caminho original. O programa aberto herda a variável
    static void AbrirPrograma(string exe, int steam)
    {
        string[] v = { "SteamAppId", "SteamGameId" };
        try { if (steam > 0) foreach (var x in v) Environment.SetEnvironmentVariable(x, steam.ToString()); using var p = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = true }); }
        finally { if (steam > 0) foreach (var x in v) Environment.SetEnvironmentVariable(x, null); }
    }

    // Aberto por fora da Steam: nem sempre ela conta qual jogo está rodando, então o Covil olha a pasta do jogo
    int comId, comSumiu; bool comAberto, comOlhando; DateTime comDesde;
    async void JogarCom(int id, string exe)
    {
        string nome = "steam:" + id; abrindo = id; abrindoDesde = DateTime.Now; MandarRodando();
        try
        {
            await Task.Run(Steam.Acordar); AbrirPrograma(exe, id);
            comId = id; comAberto = false; comSumiu = 0; comDesde = abrindoDesde = DateTime.Now; if (rodando == 0) abrindo = id; Dados.Log("abriu com " + Path.GetFileName(exe) + ": " + nome); MandarRodando();
        }
        catch (Exception e)
        {
            abrindo = 0; Dados.Log("jogar com " + nome + ": " + e.Message); if (e is not System.ComponentModel.Win32Exception { NativeErrorCode: 1223 }) Avisar(e.Message);
            janela.Enviar(new { tipo = "rodando", id = "", abrindo = "-" }); MandarRodando();
        }
    }
    void OlharCom()
    {
        if (comId == 0 || comOlhando) return; int id = comId; string pasta = jogos.GetValueOrDefault(id)?.Inst?.Pasta ?? ""; comOlhando = true;
        _ = Task.Run(() =>
        {
            bool aberto = false; try { var l = Processos.Na(pasta); aberto = l.Count > 0; l.ForEach(p => p.Dispose()); } catch { }
            janela.NaTela(() =>
            {
                comOlhando = false; if (id != comId) return;
                if (aberto) { comAberto = true; comSumiu = 0; }
                else if (comAberto) { if (++comSumiu >= 2) { comAberto = false; comId = 0; } } // o iniciador fecha e o jogo abre: um instante sem ninguém não é o fim
                else if (DateTime.Now - comDesde > TimeSpan.FromMinutes(10)) comId = 0; // um gerenciador de mods pode ficar aberto um bom tempo antes do jogo
            });
        });
    }
}
