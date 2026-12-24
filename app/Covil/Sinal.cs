// Conversa entre um Covil.exe que acabou de ser aberto e o que já está aberto:
//  - "mostrar": abriu de novo (atalho, Ilhota) → o que já está aberto aparece na frente
//  - "fechar":  o instalador/desinstalador pede para fechar
// Só mexe no Covil desta instalação: o Covil antigo (C:\Covil) nunca é tocado.
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Covil;

static class Sinal
{
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    static EventWaitHandle Evento(string nome) => new(false, EventResetMode.AutoReset, @"Local\GabrielSurdin.Covil." + nome);
    static readonly List<(EventWaitHandle, RegisteredWaitHandle)> ouvindo = new();

    // O Covil aberto espera os sinais. (Eram mensagens de janela em difusão, que não chegavam à janela escondida.)
    public static void Ouvir(Action mostrar, Action fechar, Action tv, Action<string> pedido)
    {
        void Um(string nome, Action a) { var e = Evento(nome); ouvindo.Add((e, ThreadPool.RegisterWaitForSingleObject(e, (_, _) => a(), null, Timeout.Infinite, false))); }
        Um("Mostrar", mostrar); Um("Fechar", fechar); Um("Tv", tv); Um("Pedido", () => { try { string p = File.ReadAllText(Recado); File.Delete(Recado); pedido(p); } catch (Exception e) { Dados.Log("pedido: " + e.Message); } });
    }

    // O pedido do menu da barra de tarefas vai num arquivinho, e o sinal avisa que ele chegou
    static readonly string Recado = Path.Combine(Dados.Pasta, "pedido.txt");
    public static void Pedir(string p) { AllowSetForegroundWindow(-1); try { File.WriteAllText(Recado, p); using var e = Evento("Pedido"); e.Set(); } catch (Exception x) { Dados.Log("pedido: " + x.Message); } }

    public static void PedirParaMostrar(bool tv = false)
    {
        AllowSetForegroundWindow(-1); // deixa o Covil aberto vir para a frente
        using var e = Evento(tv ? "Tv" : "Mostrar"); e.Set();
    }

    // Pede para o Covil aberto fechar direitinho; se não fechar em 5 s, força.
    public static void FecharAberto()
    {
        using var e = Evento("Fechar");
        if (Outros().Any()) e.Set();
        var limite = DateTime.Now.AddSeconds(5);
        while (DateTime.Now < limite && Outros().Any()) Thread.Sleep(200);
        foreach (var p in Outros()) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
    }

    // Outros processos Covil.exe desta mesma pasta de instalação
    static IEnumerable<Process> Outros()
    {
        string meu = Path.GetFullPath(Path.Combine(Dados.Programa, "Covil.exe"));
        int eu = Environment.ProcessId;
        foreach (var p in Process.GetProcessesByName("Covil"))
        {
            if (p.Id == eu) continue;
            string arq = null;
            try { arq = p.MainModule?.FileName; } catch { }
            if (arq != null && string.Equals(Path.GetFullPath(arq), meu, StringComparison.OrdinalIgnoreCase)) yield return p;
        }
    }
}
