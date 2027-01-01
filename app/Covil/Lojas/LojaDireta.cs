// Molde das lojas além da Steam. Umas o Covil atende sozinho (GOG, Epic e Prime: baixa, instala, atualiza);
// outras só abrem pelo programa delas (Ubisoft, EA e Xbox, em Programas.cs).
// O número do jogo na página é "loja:id" (ex.: "gog:1207664663").
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Covil.Lojas;

abstract class LojaDireta
{
    public sealed class Item
    {
        public string Id { get; set; } = ""; public string Nome { get; set; } = ""; public string Capa { get; set; } = ""; public string Larga { get; set; } = "";
        public string Estudio { get; set; } = ""; public int Ano { get; set; } public bool Visto { get; set; } // já buscou arte e estúdio
        public string Fora { get; set; } = ""; public string Abrir { get; set; } = ""; // comprado aqui, mas roda pelo programa de outra loja; endereço que abre
    }
    // Abrir: endereço do programa da loja (ex.: uplay://launch/4/0). Vazio = o Covil abre o jogo direto.
    public sealed record Posse(string Nome, string Pasta, string Exe, string Args, string Desinstalador, long Tamanho, string Abrir = "");

    public abstract string Chave { get; }
    public abstract string Nome { get; }
    public List<Item> Itens { get; protected set; } = new();
    public bool Conectada { get; protected set; }
    public bool PrecisaEntrar { get; protected set; }
    public DateTime? Quando { get; protected set; }

    public virtual bool TemConta => true;                               // tem página de login
    public virtual bool Presente => true;                               // aparece em Ajustes
    public virtual string Programa => "";                               // "o EA app": quando quem instala é o programa da loja
    public virtual bool BuscaArte => false;                             // capas ruins ou nenhuma: procura o mesmo jogo na Steam
    public HashSet<string> Atualizar { get; protected set; } = new();   // instalados com versão nova

    // Só no modo de desenvolvedor: o teste automático usa lojas de mentira neste mesmo PC
    protected static readonly string Teste = LerTeste();
    static string LerTeste() { try { string a = Path.Combine(Dados.Pasta, "lojas-teste.txt"); string u = Dados.Dev && File.Exists(a) ? File.ReadAllText(a).Trim() : ""; return System.Text.RegularExpressions.Regex.IsMatch(u, @"^http://127\.0\.0\.1:\d+$") ? u : ""; } catch { return ""; } }
    public static string End(string host, string resto) => (Teste != "" ? Teste + "/" + host : "https://" + host) + resto;

    public abstract Task<bool> Entrar(Form dona);                       // página oficial de login
    public abstract void Sair();
    public abstract Task<bool> Sincronizar(Action novidade);            // o que a conta tem hoje
    public abstract Dictionary<string, Posse> Instalados();
    public abstract Task<(long Baixa, long Precisa)> Tamanho(string id); // tamanho do download e espaço livre necessário
    // Perguntar o tamanho leva segundos na Epic e na Prime: a resposta fica guardada por 7 dias, e dois pedidos juntos viram um
    static readonly string GuardaMedidas = Path.Combine(Dados.Pasta, "tamanhos-lojas.json"); static Dictionary<string, long[]> medidas; static readonly Dictionary<string, Task<(long, long)>> medindo = new();
    string ChaveMedida(string id) => GetType().Name + ":" + id;
    public (long Baixa, long Precisa) MedidaGuardada(string id)
    {
        lock (medindo)
        {
            if (medidas == null) try { medidas = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, long[]>>(File.ReadAllText(GuardaMedidas)); } catch { } medidas ??= new();
            return medidas.TryGetValue(ChaveMedida(id), out var m) && m?.Length == 3 && DateTimeOffset.UtcNow.ToUnixTimeSeconds() - m[2] < 7 * 86400 ? (m[0], m[1]) : (0, 0);
        }
    }
    public async Task<(long Baixa, long Precisa)> Medida(string id)
    {
        var g = MedidaGuardada(id); if (g.Baixa > 0) return g; string k = ChaveMedida(id); Task<(long, long)> t; var r = Stopwatch.StartNew();
        lock (medindo) if (!medindo.TryGetValue(k, out t)) medindo[k] = t = Task.Run(() => Tamanho(id));
        try
        {
            var m = await t; lock (medindo) { medidas[k] = new[] { m.Item1, m.Item2, DateTimeOffset.UtcNow.ToUnixTimeSeconds() }; try { File.WriteAllText(GuardaMedidas, System.Text.Json.JsonSerializer.Serialize(medidas)); } catch { } }
            Dados.Log("tamanho pela " + Nome + ": " + r.ElapsedMilliseconds + " ms"); return m;
        }
        finally { lock (medindo) if (medindo.TryGetValue(k, out var x) && x == t) medindo.Remove(k); }
    }
    public virtual Task ConferirAtualizacoes() => Task.CompletedTask;
    public abstract Task Baixar(Tarefa t, CancellationToken parar);     // baixa e instala; continua de onde parou
    public abstract void LimparDownload(Tarefa t);

    public virtual Task Jogar(string id, Posse p)
    {
        if (p.Abrir != "") { Abrir(p.Abrir); return Task.CompletedTask; }
        if (!File.Exists(p.Exe)) throw new FileNotFoundException("Não encontrei o programa do jogo");
        Process.Start(new ProcessStartInfo(p.Exe) { Arguments = p.Args, WorkingDirectory = Path.GetDirectoryName(p.Exe)!, UseShellExecute = true });
        return Task.CompletedTask;
    }

    // Pede algo ao programa da loja. Falso = ele não está instalado.
    public virtual bool Pedir(string acao, Item i) => i.Abrir != "" && Abrir(i.Abrir);
    protected static bool Abrir(string url)
    {
        try { Process.Start(url.StartsWith("shell:") ? new ProcessStartInfo("explorer.exe", url) : new ProcessStartInfo(url) { UseShellExecute = true }); return true; }
        catch (Exception e) { Dados.Log("abrir " + url.Split(':')[0] + ": " + e.Message); return false; }
    }
    protected static string NomeDePasta(string nome, string reserva) => System.Text.RegularExpressions.Regex.Replace(nome, "[\\\\/:*?\"<>|\\x00-\\x1f]", "").Trim(' ', '.') is { Length: > 0 } n ? n : reserva;

    // Roda um instalador ou desinstalador e espera. O Windows pode pedir permissão; se a pessoa negar, avisa com clareza.
    protected static async Task Rodar(string exe, string args)
    {
        Process p;
        try { p = Process.Start(new ProcessStartInfo(exe) { Arguments = args, UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe)! }); }
        catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { throw new Exception("O Windows precisa da sua permissão para continuar"); }
        if (p == null) throw new Exception("O instalador não abriu");
        using (p) { await p.WaitForExitAsync(); if (p.ExitCode != 0) throw new Exception("O instalador parou com o erro " + p.ExitCode); }
    }

    public virtual async Task Desinstalar(string id, Posse p)
    {
        // Só roda o desinstalador que está dentro da pasta do próprio jogo
        if (!Processos.Dentro(p.Desinstalador, p.Pasta) || !File.Exists(p.Desinstalador)) throw new Exception("Não encontrei o desinstalador deste jogo");
        await Rodar(p.Desinstalador, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART");
        for (int i = 0; i < 40 && Instalados().ContainsKey(id); i++) await Task.Delay(500); // ele termina o trabalho numa cópia
    }

    // Acesso da conta: guardado com a proteção do Windows, só abre nesta conta deste PC. Nunca vai para o registro de erros.
    protected static void GuardarSegredo(string arquivo, string texto) { File.WriteAllBytes(arquivo + ".tmp", ProtectedData.Protect(Encoding.UTF8.GetBytes(texto), null, DataProtectionScope.CurrentUser)); File.Move(arquivo + ".tmp", arquivo, true); }
    protected static string LerSegredo(string arquivo) { try { return File.Exists(arquivo) ? Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(arquivo), null, DataProtectionScope.CurrentUser)) : ""; } catch { return ""; } }
}

// Programas abertos de dentro de uma pasta: diz se um jogo está rodando, mesmo que ele troque de programa ao abrir
static class Processos
{
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int acesso, bool herda, int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int f, StringBuilder nome, ref int tam);

    static string Caminho(int id)
    {
        var h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return ""; // só consulta: vale também para jogo aberto como administrador
        try { var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(h, 0, s, ref n) ? s.ToString() : ""; } finally { CloseHandle(h); }
    }

    public static bool Dentro(string caminho, string pasta)
    {
        if (string.IsNullOrWhiteSpace(caminho) || string.IsNullOrWhiteSpace(pasta)) return false;
        try { return Path.GetFullPath(caminho).StartsWith(Path.GetFullPath(pasta).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase); } catch { return false; }
    }

    // Quem recolhe o relatório de erro às vezes sobra depois que o jogo fecha: sozinho, não é o jogo
    static readonly string[] Ajudantes = { "CrashReportClient", "crashpad_handler", "UnityCrashHandler64", "UnityCrashHandler32" };
    public static bool JogoAberto(string pasta)
    {
        var l = Na(pasta); try { return l.Any(p => { try { return !Ajudantes.Contains(p.ProcessName, StringComparer.OrdinalIgnoreCase); } catch { return false; } }); } finally { l.ForEach(p => p.Dispose()); }
    }

    delegate bool Cada(IntPtr h, IntPtr x);
    [DllImport("user32.dll")] static extern bool EnumWindows(Cada f, IntPtr x);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr a, IntPtr b);
    static List<IntPtr> Janelas(List<Process> l)
    {
        var ids = l.Select(p => p.Id).ToHashSet(); var j = new List<IntPtr>();
        EnumWindows((h, x) => { if (IsWindowVisible(h)) { GetWindowThreadProcessId(h, out int pid); if (ids.Contains(pid)) j.Add(h); } return true; }, IntPtr.Zero); return j;
    }

    // Fecha tudo o que roda de dentro da pasta. Primeiro pede (WM_CLOSE) e dá 8 s; se a janela já sumiu, o jogo está se fechando
    // (pode estar gravando) e ganha até 20 s. Depois encerra. administrador = a pessoa aceitou fechar um jogo que o Windows protege.
    public static (bool Sobrou, string Como) Encerrar(string pasta, bool administrador)
    {
        List<Process> l = Na(pasta); void Solta() { foreach (var p in l) p.Dispose(); } bool Resta() { Solta(); l = Na(pasta); return l.Count > 0; }
        try
        {
            if (l.Count == 0) return (false, "já estava fechado");
            if (administrador)
            {
                try { using var t = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/F " + string.Join(" ", l.Select(p => "/PID " + p.Id))) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }); t?.WaitForExit(15000); }
                catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 1223) { Dados.Log("parar: a pessoa desistiu"); }
                for (int i = 0; i < 10; i++) { if (!Resta()) return (false, "encerrado como administrador"); Thread.Sleep(500); }
                return (true, "");
            }
            var js = Janelas(l); foreach (var h in js) PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero);
            var r = Stopwatch.StartNew(); double limite = js.Count > 0 ? 8 : 2;
            while (r.Elapsed.TotalSeconds < (js.Count > 0 && Janelas(l).Count == 0 ? 20 : limite)) { Thread.Sleep(500); if (!Resta()) return (false, "fechou ao pedir"); }
            string erro = "";
            for (int i = 0; i < 10; i++) // um iniciador pode abrir o jogo de novo: insiste um pouco
            {
                foreach (var p in l) try { p.Kill(); } catch (Exception e) { erro = e.Message; }
                Thread.Sleep(500); if (!Resta()) return (false, "encerrado");
            }
            Dados.Log("parar: " + erro); return (true, "");
        }
        finally { Solta(); }
    }

    public static List<Process> Na(string pasta)
    {
        try { pasta = new DirectoryInfo(pasta).ResolveLinkTarget(true)?.FullName ?? pasta; } catch { } // pasta levada para outro disco por um atalho: o Windows conta o lugar de verdade
        var l = new List<Process>();
        foreach (var p in Process.GetProcesses())
            if (p.Id != Environment.ProcessId && Dentro(Caminho(p.Id), pasta) && !Path.GetFileName(Caminho(p.Id)).StartsWith("unins", StringComparison.OrdinalIgnoreCase)) l.Add(p); else p.Dispose();
        return l;
    }
}

// A janela de login de uma loja: página oficial, navegador só dela. Devolve o endereço final, que traz o código de acesso.
static class Login
{
    // ler: páginas que mostram o código no texto em vez de no endereço (a Epic); devolve "" se ainda não for a hora
    public static async Task<string> Abrir(Form dona, string loja, string pasta, string url, Func<string, bool> chegou, Func<string, bool> comTexto = null, Func<string, string> ler = null)
    {
        var fim = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var f = new Form { Text = "Entrar na " + loja, Icon = dona.Icon, Size = new Size(900, 780), MinimumSize = new Size(480, 560), StartPosition = FormStartPosition.CenterScreen, BackColor = Color.FromArgb(24, 24, 24) };
        var web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = f.BackColor };
        f.Controls.Add(web); f.FormClosed += (s, e) => fim.TrySetResult("");
        try
        {
            f.Show(dona);
            await web.EnsureCoreWebView2Async(await CoreWebView2Environment.CreateAsync(null, pasta));
            var w = web.CoreWebView2;
            w.Settings.AreDevToolsEnabled = false; w.Settings.IsPasswordAutosaveEnabled = false; w.Settings.IsGeneralAutofillEnabled = false; w.Settings.IsStatusBarEnabled = false;
            w.NavigationStarting += (s, e) =>
            {
                if (chegou(e.Uri)) { e.Cancel = true; fim.TrySetResult(e.Uri); }
                else if (!e.Uri.StartsWith("https://") && !e.Uri.StartsWith("about:") && !e.Uri.StartsWith("http://127.0.0.1:")) e.Cancel = true;
            };
            if (ler != null)
            {
                var recado = new Label { Dock = DockStyle.Fill, Text = "Um instante…", ForeColor = Color.White, BackColor = f.BackColor, Font = new Font("Segoe UI", 14f), TextAlign = ContentAlignment.MiddleCenter, Visible = false };
                f.Controls.Add(recado);
                w.NavigationStarting += (s, e) => { recado.Visible = comTexto(e.Uri); if (recado.Visible) recado.BringToFront(); };
                w.NavigationCompleted += async (s, e) =>
                {
                    try
                    {
                        if (!e.IsSuccess || !comTexto(w.Source)) { recado.Visible = false; return; }
                        string achou = ler(System.Text.Json.JsonSerializer.Deserialize<string>(await w.ExecuteScriptAsync("document.body.innerText")) ?? "");
                        if (achou != "") fim.TrySetResult(achou); else { recado.Visible = false; w.Navigate(url); }
                    }
                    catch (Exception x) { Dados.Log(loja + " (login): " + x.Message); }
                };
            }
            w.SourceChanged += (s, e) => { if (Uri.TryCreate(w.Source, UriKind.Absolute, out var u)) f.Text = "Entrar na " + loja + " (" + u.Host + ")"; };
            w.Navigate(url);
            return await fim.Task;
        }
        catch (Exception e) { Dados.Log(loja + " (login): " + e.Message); return ""; }
        finally { try { web.Dispose(); f.Dispose(); } catch { } }
    }
}
