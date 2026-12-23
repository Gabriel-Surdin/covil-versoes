// Volta automática: se a versão nova não abrir direito, a anterior retorna sozinha.
//
// Antes de instalar, o Covil guarda uma cópia do programa em %LOCALAPPDATA%\Covil\anterior e deixa essa cópia
// rodando como vigia. Quando a página da versão nova termina de carregar, ela grava o próprio número em
// saude.txt. Se isso não acontecer em 2 minutos depois do instalador, o vigia devolve os arquivos, marca a versão
// como ruim (para não ser instalada de novo) e abre o Covil.
using System.Diagnostics;
using Microsoft.Win32;

namespace Covil;

static class Vigia
{
    static string Copia => Path.Combine(Dados.Pasta, "anterior");
    static string Saude => Path.Combine(Dados.Pasta, "saude.txt");
    const string ChaveDesinstalar = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{3C6A1E3A-F48C-47C4-A046-2859F91F9636}_is1";

    // A versão que está rodando abriu inteira (chamado quando a página avisa que está pronta)
    public static void EstouBem()
    {
        try { File.WriteAllText(Saude, Dados.Versao); } catch (Exception e) { Dados.Log("vigia (saúde): " + e.Message); }
    }

    // Guarda a cópia antes de atualizar. Sem cópia, a atualização segue como antes, só sem a volta automática.
    public static bool Guardar()
    {
        try
        {
            if (Directory.Exists(Copia)) Directory.Delete(Copia, true);
            Copiar(Dados.Programa, Copia);
            File.Delete(Saude);
            return true;
        }
        catch (Exception e) { Dados.Log("vigia (guardar): " + e.Message); return false; }
    }

    public static void Comecar(string versaoNova, int instalador, bool escondido)
    {
        try
        {
            var i = new ProcessStartInfo(Path.Combine(Copia, "Covil.exe")) { UseShellExecute = false, WorkingDirectory = Copia };
            foreach (var a in new[] { "--vigia", versaoNova, instalador.ToString(), Dados.Programa.TrimEnd('\\'), escondido ? "escondido" : "janela", Dados.Versao }) i.ArgumentList.Add(a);
            Process.Start(i);
        }
        catch (Exception e) { Dados.Log("vigia (começar): " + e.Message); }
    }

    // --vigia <versão nova> <pid do instalador> <pasta do programa> <escondido|janela> <versão anterior>
    public static int Esperar(string[] a)
    {
        if (a.Length < 6 || !int.TryParse(a[2], out int pid)) return 1;
        string nova = a[1], destino = a[3], anterior = a[5]; bool escondido = a[4] == "escondido";
        // só devolve para uma pasta que já é do Covil
        if (!File.Exists(Path.Combine(destino, "Covil.exe")) && !File.Exists(Path.Combine(destino, "unins000.exe"))) return 1;
        try { using var p = Process.GetProcessById(pid); p.WaitForExit(10 * 60 * 1000); } catch { } // já terminou

        var t = Stopwatch.StartNew();
        while (t.Elapsed < TimeSpan.FromSeconds(120))
        {
            try { if (File.Exists(Saude) && File.ReadAllText(Saude).Trim() == nova) { Dados.Log("vigia: a versão " + nova + " abriu bem"); return 0; } } catch { }
            Thread.Sleep(1000);
        }

        Dados.Log("vigia: a versão " + nova + " não abriu, voltando para a " + anterior);
        try
        {
            // o Windows pode segurar um arquivo por um instante depois de o programa fechar
            for (int i = 1; ; i++)
            {
                FecharDe(destino);
                try { Copiar(AppContext.BaseDirectory, destino); break; }
                catch (Exception e) when (i < 6 && (e is IOException or UnauthorizedAccessException)) { Thread.Sleep(2000); }
            }
            string pagina = Path.Combine(destino, "interface");
            if (Directory.Exists(pagina)) Directory.Delete(pagina, true);
            Copiar(Path.Combine(AppContext.BaseDirectory, "interface"), pagina);
            var c = Dados.LerConfig();
            c["atualizacao_ruim"] = nova; c["atualizacao_voltou"] = nova;
            Dados.SalvarConfig(c);
            try { Directory.Delete(Dados.PastaAtualizacao, true); } catch { }
            try { using var k = Registry.CurrentUser.OpenSubKey(ChaveDesinstalar, true); k?.SetValue("DisplayVersion", anterior); } catch { }
            Dados.Log("vigia: a versão " + anterior + " está de volta");
        }
        catch (Exception e) { Dados.Log("vigia (devolver): " + e); return 1; }
        Process.Start(new ProcessStartInfo(Path.Combine(destino, "Covil.exe"), escondido ? "--logon" : "") { UseShellExecute = false, WorkingDirectory = destino });
        return 0;
    }

    static void FecharDe(string pasta)
    {
        string exe = Path.GetFullPath(Path.Combine(pasta, "Covil.exe"));
        foreach (var p in Process.GetProcessesByName("Covil"))
        {
            try
            {
                if (p.Id == Environment.ProcessId || !string.Equals(p.MainModule?.FileName, exe, StringComparison.OrdinalIgnoreCase)) continue;
                p.Kill(); p.WaitForExit(10000); // só ele: o vigia pode ser "filho" dele, e o WebView2 fecha sozinho
            }
            catch (Exception e) { Dados.Log("vigia (fechar): " + e.Message); }
        }
        Thread.Sleep(500);
    }

    static void Copiar(string de, string para)
    {
        Directory.CreateDirectory(para);
        foreach (var f in Directory.GetFiles(de)) File.Copy(f, Path.Combine(para, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(de)) Copiar(d, Path.Combine(para, Path.GetFileName(d)));
    }
}
