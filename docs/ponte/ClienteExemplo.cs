// Exemplo de quem conversa com o app de jogos pela ponte (contrato em docs/PONTE-ILHOTA.md). O teste do Covil compila e usa este arquivo.
//   ClienteExemplo.exe                          diz se o app está instalado e qual o protocolo
//   ClienteExemplo.exe "{...}" "{...}"          manda cada pedido e mostra a resposta
//   ClienteExemplo.exe ouvir 10                 fica ouvindo eventos por 10 segundos
using System; using System.Diagnostics; using System.IO; using System.IO.Pipes; using System.Runtime.InteropServices; using System.Security.Principal; using System.Text; using System.Threading;
using Microsoft.Win32;

static class ClienteExemplo
{
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

    static NamedPipeClientStream Ligar(string exe)
    {
        string nome = "Surdin.Jogos." + WindowsIdentity.GetCurrent().User.Value;
        for (int i = 0; i < 20; i++)
        {
            var p = new NamedPipeClientStream(".", nome, PipeDirection.InOut, PipeOptions.Asynchronous, TokenImpersonationLevel.Identification);
            try { p.Connect(500); return p; } catch (TimeoutException) { p.Dispose(); } catch (IOException) { p.Dispose(); Thread.Sleep(200); }
            if (i == 0 && exe != null) Process.Start(new ProcessStartInfo(exe, "--fundo") { UseShellExecute = true }); // instalado, mas fechado: abre quieto. Com false, o Covil herdaria a saída deste programa
        }
        return null;
    }

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8; string exe = null; int protocolo = 0;
        using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Surdin\Jogos")) if (k != null) { exe = k.GetValue("Exe") as string; protocolo = (int)k.GetValue("Protocolo", 0); }
        if (exe == null || !File.Exists(exe)) { Console.WriteLine("nao instalado"); return 3; } // o que mostrar aqui: seção 1
        if (a.Length == 0) { Console.WriteLine("instalado, protocolo " + protocolo); return 0; }
        using (var p = Ligar(exe))
        {
            if (p == null) { Console.WriteLine("nao respondeu"); return 4; }
            var le = new StreamReader(p, Encoding.UTF8); AllowSetForegroundWindow(-1); // para o pedido "abrir" poder trazer a janela para a frente
            Action<string> manda = delegate (string s) { var b = Encoding.UTF8.GetBytes(s + "\n"); p.Write(b, 0, b.Length); p.Flush(); };
            if (a[0] == "ouvir")
            {
                manda("{\"v\":1,\"id\":1,\"tipo\":\"ouvir\"}"); new Thread(delegate () { Thread.Sleep(int.Parse(a[1]) * 1000); Environment.Exit(0); }) { IsBackground = true }.Start();
                for (string l; (l = le.ReadLine()) != null;) Console.WriteLine(l); return 0;
            }
            foreach (var x in a) { manda(x); Console.WriteLine(le.ReadLine()); }
        }
        return 0;
    }
}
