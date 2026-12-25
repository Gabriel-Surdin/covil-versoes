// Aba Jogos: conversa com o app de jogos (Covil) por um canal local do Windows, só do próprio usuário. Nada de rede.
// O contrato é dele: docs/PONTE-ILHOTA.md em github.com/Gabriel-Surdin/covil-versoes. Sem ele instalado, a Ilhota não mostra nada de jogos.
// Regras: nunca abrir o app de jogos sem a pessoa pedir; nunca travar por causa dele; nome de jogo não vai para o log.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace Ilhota.Sistema;

static class Jogos
{
    const int Limite = 4 * 1024 * 1024;
    static readonly string Canal = "Surdin.Jogos." + WindowsIdentity.GetCurrent().User.Value;
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool WaitNamedPipe(string nome, int ms);
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);

    static Action<string> js = _ => { }; static Func<bool> quieto = () => false;
    static readonly SemaphoreSlim acordar = new(0, 1), escrever = new(1, 1);
    static readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> espera = new();
    static NamedPipeClientStream ponte; static volatile bool ligado, chamando, fim; static long numero;
    static string ultimoResumo = "null", downloadsAntes = ""; static bool? instaladoAntes;

    static (string Exe, string Nome) Procurar()
    {
        try { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Surdin\Jogos"); string exe = k?.GetValue("Exe") as string; if (!string.IsNullOrEmpty(exe) && File.Exists(exe)) return (exe, k.GetValue("Nome") as string ?? "Covil"); } catch { }
        return (null, null);
    }
    static bool Existe() { try { return WaitNamedPipe(@"\\.\pipe\" + Canal, 1) || Marshal.GetLastWin32Error() == 121; } catch { return false; } } // 121 = existe, mas ocupado

    public static void Comecar(Action<string> paraPaginas, Func<bool> telaCheia) { js = paraPaginas; quieto = telaCheia; _ = Task.Run(Vigiar); }
    public static void Parar() { fim = true; try { ponte?.Dispose(); } catch { } }

    // Página nova (ou recriada): recebe o que já se sabe
    public static string Estado() { var (exe, nome) = Procurar(); return Montar(exe != null, nome); }
    static string Montar(bool instalado, string nome) => "window.ilhota && ilhota.jogos && ilhota.jogos({\"instalado\":" + (instalado ? "true" : "false") + ",\"nome\":" + JsonSerializer.Serialize(nome ?? "") + ",\"ligado\":" + (ligado ? "true" : "false") + ",\"resumo\":" + (ligado ? ultimoResumo : "null") + "})";
    static void Mandar() => js(Estado());

    static async Task Vigiar()
    {
        while (!fim)
        {
            try
            {
                bool tem = Procurar().Exe != null; if (tem != instaladoAntes) { instaladoAntes = tem; Mandar(); }
                if (tem && (chamando || Existe())) await Conversar();
            }
            catch (Exception e) { if (chamando) Dados.Log("jogos: " + e.GetType().Name); }
            try { await acordar.WaitAsync(chamando ? 300 : 5000); } catch { }
        }
    }

    static async Task Conversar()
    {
        using var p = new NamedPipeClientStream(".", Canal, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        await p.ConnectAsync(1000); ponte = p; downloadsAntes = "";
        try
        {
            var leitura = Ler(p); await Enviar(p, "ouvir", null); _ = Resumo(p); await leitura;
        }
        finally
        {
            ligado = false; ponte = null; foreach (var k in espera.Keys) if (espera.TryRemove(k, out var t)) t.TrySetException(new Exception("O app de jogos foi fechado")); if (!fim) Mandar();
        }
    }

    static async Task Ler(Stream p)
    {
        var junta = new MemoryStream(); var b = new byte[65536]; int n;
        while ((n = await p.ReadAsync(b)) > 0)
        {
            int de = 0;
            for (int i = 0; i < n; i++) if (b[i] == 10) { junta.Write(b, de, i - de); de = i + 1; var linha = junta.ToArray(); junta.SetLength(0); try { Linha(p, linha); } catch (JsonException) { } }
            junta.Write(b, de, n - de); if (junta.Length > Limite) return;
        }
    }

    static void Linha(Stream p, byte[] linha)
    {
        if (linha.Length == 0) return; var m = JsonDocument.Parse(linha).RootElement; if (m.ValueKind != JsonValueKind.Object) return;
        if (m.TryGetProperty("evento", out var ev))
        {
            m.TryGetProperty("dados", out var d);
            switch (ev.GetString())
            {
                case "download": // a cada segundo: só os números. Entrou ou saiu alguém da fila: pede o resumo, que traz as capas
                    if (!d.TryGetProperty("downloads", out var l) || l.ValueKind != JsonValueKind.Array) break;
                    string quem = string.Join("|", l.EnumerateArray().Select(x => x.TryGetProperty("id", out var i) ? i.ToString() : "")); if (quem != downloadsAntes) { downloadsAntes = quem; _ = Resumo(p); }
                    if (!quieto()) js("window.ilhota && ilhota.jogosBaixando && ilhota.jogosBaixando(" + JsonSerializer.Serialize(l) + ")"); break;
                case "jogo-abriu" or "jogo-fechou" or "mudou" or "gratis" or "preco": _ = Resumo(p); break;
            }
            return;
        }
        if (m.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number && id.TryGetInt64(out long n) && espera.TryRemove(n, out var t)) t.TrySetResult(m);
    }

    static async Task<JsonElement> Enviar(Stream p, string tipo, JsonObject extra)
    {
        long id = Interlocked.Increment(ref numero); var t = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously); espera[id] = t;
        var m = extra ?? new JsonObject(); m["v"] = 1; m["id"] = id; m["tipo"] = tipo; var b = Encoding.UTF8.GetBytes(m.ToJsonString() + "\n");
        try
        {
            await escrever.WaitAsync(); try { await p.WriteAsync(b); await p.FlushAsync(); } finally { escrever.Release(); }
            var r = await t.Task.WaitAsync(TimeSpan.FromSeconds(8)); if (r.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True) return r.TryGetProperty("dados", out var d) ? d : default;
            throw new Exception(r.TryGetProperty("erro", out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() : "O app de jogos não conseguiu");
        }
        catch (TimeoutException) { throw new Exception("O app de jogos não respondeu"); }
        finally { espera.TryRemove(id, out _); }
    }

    static int pedindoResumo, denovo;
    static async Task Resumo(Stream p)
    {
        if (Interlocked.Exchange(ref pedindoResumo, 1) == 1) { denovo = 1; return; }
        try { do { denovo = 0; ultimoResumo = JsonSerializer.Serialize(await Enviar(p, "resumo", null)); if (ponte == p) { ligado = true; chamando = false; Mandar(); } } while (denovo == 1 && ponte == p); }
        catch (Exception e) { Dados.Log("jogos (resumo): " + e.GetType().Name); }
        finally { pedindoResumo = 0; }
    }

    // A pessoa pediu algo: abre o app de jogos quieto, se estiver fechado, e espera ele responder
    static async Task Garantir()
    {
        if (ligado) return; var (exe, nome) = Procurar(); if (exe == null) throw new Exception("O app de jogos não está instalado");
        chamando = true; if (!Existe()) Process.Start(new ProcessStartInfo(exe, "--fundo") { UseShellExecute = true }); // com false, ele herdaria a saída da Ilhota
        try { acordar.Release(); } catch (SemaphoreFullException) { }
        for (int i = 0; i < 100 && !ligado && !fim; i++) await Task.Delay(200);
        chamando = false; if (!ligado) throw new Exception("O " + nome + " não respondeu");
    }

    // Pedido da página. 'entrar' só acorda a conversa; os outros são os do contrato
    public static async Task Pedir(JsonElement m, Action<string> responder)
    {
        string S(string k) => m.TryGetProperty(k, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : ""; string pedido = S("pedido"), jogo = S("jogo"), q = S("q");
        try
        {
            if (pedido == "buscar" && !ligado) return; // pesquisa não abre o app de jogos
            if (pedido is not ("entrar" or "buscar" or "arte" or "jogar" or "parar" or "instalar" or "voltar" or "abrir" or "download")) return;
            if (pedido is "abrir" or "voltar" or "instalar" or "jogar") AllowSetForegroundWindow(-1);
            await Garantir(); if (pedido == "entrar") { responder(Estado()); return; }
            var x = new JsonObject(); if (jogo != "") x["jogo"] = jogo; if (q != "") x["q"] = q; if (S("tela") != "") x["tela"] = S("tela"); if (S("acao") != "") x["acao"] = S("acao");
            var p = ponte ?? throw new Exception("O app de jogos foi fechado"); var d = await Enviar(p, pedido, x);
            if (pedido == "arte") responder("window.ilhota && ilhota.jogosArte(" + JsonSerializer.Serialize(d) + ")");
            else if (pedido == "buscar") responder("window.ilhota && ilhota.jogosBusca(" + JsonSerializer.Serialize(q) + "," + JsonSerializer.Serialize(d) + ")");
        }
        catch (Exception e)
        {
            string texto = e is IOException or ObjectDisposedException or System.ComponentModel.Win32Exception ? "O app de jogos não respondeu" : e.Message;
            if (pedido is not ("buscar" or "arte")) responder("window.ilhota && ilhota.jogosErro(" + JsonSerializer.Serialize(new { pedido, jogo, texto }) + ")");
        }
    }
}
