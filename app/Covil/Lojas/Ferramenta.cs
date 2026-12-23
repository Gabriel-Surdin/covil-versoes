// Programas de código aberto que falam com a Epic (legendary) e com a Amazon (nile). Vêm junto com o Covil, montados
// a partir do código deles numa versão fixa (.github/workflows/build.yml); licença GPL-3 na pasta ferramentas.
// A saída deles pode trazer dados da conta: nunca vai inteira para o registro de erros.
using System.Diagnostics;
using System.Text;

namespace Covil.Lojas;

static class Ferramenta
{
    static string Pasta
    {
        get
        {
            string teste = Path.Combine(Dados.Pasta, "ferramentas-teste"); // só no modo de desenvolvedor
            return Dados.Dev && Directory.Exists(teste) ? teste : Path.Combine(Dados.Programa, "ferramentas");
        }
    }

    static ProcessStartInfo Preparar(string nome, IEnumerable<string> args, bool ler)
    {
        string exe = Path.Combine(Pasta, nome, nome + ".exe"); if (!File.Exists(exe)) throw new Exception("Faltou uma peça do Covil. Instale de novo por cima");
        var i = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = ler, RedirectStandardError = ler };
        if (ler) i.StandardOutputEncoding = i.StandardErrorEncoding = Encoding.UTF8;
        foreach (var a in args) i.ArgumentList.Add(a);
        i.Environment["PYTHONIOENCODING"] = "utf-8"; i.Environment["PYTHONUTF8"] = "1"; i.Environment["PYTHONUNBUFFERED"] = "1";
        i.Environment["LEGENDARY_CONFIG_PATH"] = Epic.Acesso; i.Environment["NILE_CONFIG_PATH"] = Prime.Acesso;
        return i;
    }

    // Roda e devolve o que escreveu
    public static async Task<(int Codigo, string Saida, string Erro)> Rodar(string nome, int segundos, params string[] args)
    {
        using var p = Process.Start(Preparar(nome, args, true));
        var saida = p.StandardOutput.ReadToEndAsync(); var erro = p.StandardError.ReadToEndAsync();
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(segundos));
        try { await p.WaitForExitAsync(limite.Token); }
        catch (OperationCanceledException) { try { p.Kill(true); } catch { } throw new TimeoutException(nome + " demorou demais"); }
        return (p.ExitCode, await saida, await erro);
    }

    // Abre um jogo: não segura a saída, porque o jogo a herda e ficaria preso
    public static async Task<int> Abrir(string nome, params string[] args)
    {
        using var p = Process.Start(Preparar(nome, args, false));
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        try { await p.WaitForExitAsync(limite.Token); return p.ExitCode; } catch (OperationCanceledException) { return 0; }
    }

    // Trabalho comprido (baixar): entrega cada linha; parar mata o programa e os ajudantes dele
    public static async Task Longo(string nome, Action<string> linha, CancellationToken parar, params string[] args)
    {
        using var p = Process.Start(Preparar(nome, args, true));
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        async Task Ler(StreamReader r) { while (await r.ReadLineAsync() is { } l) linha(l); }
        var tudo = Task.WhenAll(Ler(p.StandardOutput), Ler(p.StandardError));
        try { await p.WaitForExitAsync(parar); await tudo; }
        catch (OperationCanceledException) { try { p.Kill(true); p.WaitForExit(8000); } catch { } throw; }
    }
}
