// Ajustes que a página mostra e muda. Só as chaves daqui são aceitas (config.json > ajustes).
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Covil;

static class Ajustes
{
    const string ChaveInicio = @"Software\Microsoft\Windows\CurrentVersion\Run", NomeInicio = "Covil.Novo";

    static JsonObject Guardados => Dados.LerConfig()["ajustes"] as JsonObject ?? new JsonObject();
    static string Texto(string chave, string padrao) { try { return (string)Guardados[chave] ?? padrao; } catch { return padrao; } }
    static bool Sim(string chave, bool padrao) { try { return (bool?)Guardados[chave] ?? padrao; } catch { return padrao; } }

    public static bool FecharDeVez => Texto("fechar", "guardar") == "sair";
    public static bool AtualizarSozinho => Sim("atualizar", true);
    public static bool AtualizarJogos => Sim("jogos", true);
    public static bool AvisarGratis => Sim("gratis", true);
    public static bool AvisarPreco => Sim("precos", true);
    public static bool SavesAuto => Sim("saves", true);
    public static string PastaDosSaves { get => Texto("pasta_saves", ""); set => Guardar("pasta_saves", value); } // vazio: desligado, até a pessoa escolher
    // Jogos de fora das lojas. Sem escolha: "Outros jogos", dentro da pasta dos jogos (o lugar fica guardado para não mudar depois). "-": desligada
    public static string PastaAvulsos { get { string p = Texto("pasta_avulsos", ""); return p == "-" ? "" : p != "" ? p : PadraoAvulsos; } set => Guardar("pasta_avulsos", value); }
    public static string PadraoAvulsos { get { string p = Texto("pasta_avulsos_padrao", ""); if (p == "") Guardar("pasta_avulsos_padrao", p = Path.Combine(PastaDosJogos, "Outros jogos")); return p; } }
    public static bool BotaoHome => Sim("home", true);
    public static string PastaClassicos { get => Texto("pasta_classicos", ""); set => Guardar("pasta_classicos", value); } // vazio: procura; "-": a pessoa desligou
    public static string Emulador(string emu) => Texto("emulador_" + emu, ""); public static void PorEmulador(string emu, string exe) => Guardar("emulador_" + emu, exe);
    static void Guardar(string chave, string valor) { var c = Dados.LerConfig(); if (c["ajustes"] is not JsonObject a) c["ajustes"] = a = new JsonObject(); a[chave] = valor; Dados.SalvarConfig(c); }

    // Onde ficam os jogos que o Covil baixa. Sem escolha: pasta Jogos no disco com mais espaço livre.
    public static string PastaDosJogos
    {
        get
        {
            string p = Texto("pasta_jogos", ""); if (p != "" && Directory.Exists(Path.GetPathRoot(p))) return p;
            try { return Path.Combine(DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).OrderByDescending(d => d.AvailableFreeSpace).First().Name, "Jogos"); }
            catch { return @"C:\Jogos"; }
        }
        set => Guardar("pasta_jogos", value);
    }

    static bool AbreComWindows
    {
        get { try { using var k = Registry.CurrentUser.OpenSubKey(ChaveInicio); return k?.GetValue(NomeInicio) != null; } catch { return false; } }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(ChaveInicio);
            if (value) k.SetValue(NomeInicio, "\"" + Path.Combine(Dados.Programa, "Covil.exe") + "\" --logon");
            else k.DeleteValue(NomeInicio, false);
        }
    }

    // A Barra de Jogos do Windows também abre com o botão Home, se estiver ligada
    static bool BarraDeJogos { get { try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\GameBar"); return k?.GetValue("UseNexusForGameBarEnabled") is not 0; } catch { return false; } } }

    public static object ParaPagina() => new
    {
        tipo = "ajustes",
        visual = Texto("visual", "jogo"),
        cor = Texto("cor", "#FFFFFF"),
        fechar = Texto("fechar", "guardar"),
        atualizar = AtualizarSozinho,
        jogos = AtualizarJogos,
        gratis = AvisarGratis,
        precos = AvisarPreco,
        saves = SavesAuto,
        home = BotaoHome,
        barraDeJogos = BarraDeJogos,
        resgatar = Texto("resgatar", "perguntar"),
        ordem = Texto("ordem", "recentes"),
        iniciar = AbreComWindows
    };

    public static void Mudar(string chave, JsonNode valor)
    {
        switch (chave)
        {
            case "visual" when (string)valor is "jogo" or "vidro" or "clara" or "preta": break;
            case "fechar" when (string)valor is "guardar" or "sair": break;
            case "cor" when Regex.IsMatch((string)valor ?? "", "^#[0-9A-Fa-f]{6}$"): break;
            case "atualizar" or "jogos" or "gratis" or "precos" or "saves" or "home": _ = (bool)valor; break;
            case "ordem" when (string)valor is "recentes" or "nome" or "horas" or "tamanho": break;
            case "resgatar" when (string)valor is "perguntar" or "navegador" or "app": break;
            case "iniciar": AbreComWindows = (bool)valor; return;
            default: Dados.Log("ajuste recusado: " + chave); return;
        }
        var c = Dados.LerConfig();
        if (c["ajustes"] is not JsonObject a) c["ajustes"] = a = new JsonObject();
        a[chave] = valor.DeepClone();
        Dados.SalvarConfig(c);
    }
}
