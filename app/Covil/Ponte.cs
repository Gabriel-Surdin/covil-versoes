// Ponte com a Ilhota (contrato em docs/PONTE-ILHOTA.md): outro programa do mesmo usuário pergunta o que está jogando,
// busca jogos, manda jogar e recebe avisos. Canal local do Windows, fechado para outras contas; nada de rede.
// Nunca passam por aqui: contas, senhas, códigos de acesso nem caminhos de save. O Covil funciona igual sem ninguém do outro lado.
using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Win32;

namespace Covil;

sealed class Ponte
{
    public const int Protocolo = 1; const int Limite = 256 * 1024;
    const string Registro = @"Software\Surdin\Jogos";
    public static string Nome => "Surdin.Jogos." + WindowsIdentity.GetCurrent().User!.Value;
    readonly Func<string, JsonObject, Task<object>> atender; readonly ConcurrentDictionary<Guid, BlockingCollection<string>> ouvintes = new(); readonly CancellationTokenSource fim = new();

    // atender: recebe o tipo e o pedido, devolve os dados ou dá erro com um texto que pode ser mostrado
    public Ponte(Func<string, JsonObject, Task<object>> atender)
    {
        this.atender = atender;
        try { using var k = Registry.CurrentUser.CreateSubKey(Registro); k.SetValue("Exe", Path.Combine(Dados.Programa, "Covil.exe")); k.SetValue("Versao", Dados.Versao); k.SetValue("Protocolo", Protocolo, RegistryValueKind.DWord); k.SetValue("Nome", "Covil"); }
        catch (Exception e) { Dados.Log("ponte (registro): " + e.Message); }
        _ = Task.Run(Servir);
    }

    async Task Servir()
    {
        while (!fim.IsCancellationRequested)
            try
            {
                var p = new NamedPipeServerStream(Nome, PipeDirection.InOut, 8, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await p.WaitForConnectionAsync(fim.Token); _ = Task.Run(() => Conversar(p));
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { Dados.Log("ponte: " + e.Message); await Task.Delay(3000); }
    }

    async Task Conversar(NamedPipeServerStream p)
    {
        var eu = Guid.NewGuid(); var fila = new BlockingCollection<string>(200); using var _ = p;
        var escreve = Task.Run(() => { try { foreach (var l in fila.GetConsumingEnumerable()) { var b = Encoding.UTF8.GetBytes(l + "\n"); p.Write(b); p.Flush(); } } catch { } });
        try
        {
            var junta = new List<byte>(); var b = new byte[8192]; int n;
            while ((n = await p.ReadAsync(b, fim.Token)) > 0)
                for (int i = 0; i < n; i++)
                {
                    if (b[i] != 10) { junta.Add(b[i]); if (junta.Count > Limite) return; continue; }
                    string linha = Encoding.UTF8.GetString(junta.ToArray()).Trim(); junta.Clear(); if (linha != "") await Responder(linha, eu, fila);
                }
        }
        catch { } // o outro lado fechou
        finally { ouvintes.TryRemove(eu, out BlockingCollection<string> fora); fila.CompleteAdding(); await Task.WhenAny(escreve, Task.Delay(2000)); }
    }

    async Task Responder(string linha, Guid eu, BlockingCollection<string> fila)
    {
        JsonNode id = null;
        try
        {
            var m = JsonNode.Parse(linha) as JsonObject ?? throw new Exception("Pedido inválido"); id = m["id"]?.DeepClone(); string tipo = (string)m["tipo"] ?? "";
            if ((int?)m["v"] is not int v || v < 1) throw new Exception("Pedido sem versão"); object dados;
            if (tipo == "ouvir") { ouvintes[eu] = fila; dados = new { protocolo = Protocolo }; } else dados = await atender(tipo, m);
            fila.TryAdd(JsonSerializer.Serialize(new { v = Protocolo, id, ok = true, dados }), 1000);
        }
        catch (Exception e) { fila.TryAdd(JsonSerializer.Serialize(new { v = Protocolo, id, ok = false, erro = e is JsonException or InvalidOperationException or FormatException ? "Pedido inválido" : e.Message }), 1000); }
    }

    public bool TemOuvinte => !ouvintes.IsEmpty;
    public void Avisar(string evento, object dados) { if (ouvintes.IsEmpty) return; string l = JsonSerializer.Serialize(new { v = Protocolo, evento, dados }); foreach (var f in ouvintes.Values) try { f.TryAdd(l); } catch { } }
    public void Parar() => fim.Cancel();
}
