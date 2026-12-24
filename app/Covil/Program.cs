// Covil: o launcher de jogos.
//
// Modos do Covil.exe:
//   (sem nada)   abre a janela (se já estiver aberto, traz para a frente)
//   --fundo      o mesmo que --logon (a Ilhota usa)
//   --logon      abre escondido, só no ícone perto do relógio (início com o Windows e atualizações em segundo plano)
//   --tv         abre no Modo TV (serve para um atalho na Steam ou no Moonlight)
//   --ir <tela>, --jogar <id>, --parar <id>, --reiniciar, --sair   pedidos do menu da barra de tarefas (ver BarraDeTarefas.cs)
//   --fechar     fecha o Covil aberto (o instalador e o desinstalador usam)
//   --vigia ...  roda da cópia guardada: se a versão nova não abrir, devolve a anterior (ver Vigia.cs)
using System.Runtime.InteropServices;

namespace Covil;

static class Program
{
    // Identidade do app no Windows (agrupa a janela na barra de tarefas e no Menu Iniciar)
    public const string AppId = "GabrielSurdin.Covil";
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);

    [STAThread]
    static int Main(string[] args)
    {
        Dados.Preparar();
        if (args.Length > 0 && args[0] == "--vigia") return Vigia.Esperar(args);
        if (args.Contains("--fechar")) { Sinal.FecharAberto(); return 0; }
        bool escondido = args.Contains("--logon") || args.Contains("--fundo"), tv = args.Contains("--tv"); string pedido = args.Length > 0 && args[0] is "--ir" or "--jogar" or "--parar" or "--reiniciar" or "--sair" ? string.Join(' ', args.Take(2)) : "";

        using var unica = new Mutex(true, @"Local\GabrielSurdin.Covil", out bool primeira);
        if (!primeira) { if (pedido != "") Sinal.Pedir(pedido); else if (!escondido) { Dados.Log("já tem um Covil aberto, chamando"); Sinal.PedirParaMostrar(tv); } return 0; }

        if (pedido.StartsWith("--parar") || pedido == "--sair") return 0; if (pedido.StartsWith("--jogar")) escondido = true;
        // Atualização já baixada: instala antes de abrir (o instalador fecha, instala e abre de novo)
        if (Atualizacao.AplicarPendente(escondido)) return 0;

        try { SetCurrentProcessExplicitAppUserModelID(AppId); } catch { }
        try { using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AppId); k.SetValue("DisplayName", "Covil"); k.SetValue("IconUri", Path.Combine(Dados.Interface, "icone.png")); } catch { } // nome e ícone nos avisos
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => Dados.Log("erro: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Dados.Log("erro fatal: " + e.ExceptionObject);

        Dados.Log("abrindo o Covil " + Dados.Versao + (escondido ? " (escondido)" : ""));
        try { Application.Run(new Contexto(escondido, tv, pedido)); if (Contexto.reabrir) { unica.ReleaseMutex(); unica.Dispose(); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Dados.Programa, "Covil.exe")) { UseShellExecute = true }); } }
        catch (Exception e)
        {
            Dados.Log("erro ao abrir: " + e);
            MessageBox.Show("O Covil não conseguiu abrir.\n\n" + e.Message, "Covil", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return 0;
    }
}
