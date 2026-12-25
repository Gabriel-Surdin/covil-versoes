// Roda o lado da Ilhota de verdade (Jogos.cs é cópia do arquivo dela) contra o Covil de verdade. Cada linha: o que a página dela receberia.
//   PonteTeste.exe <segundos> [pedido] ...   pedidos: entrar, arte:<id>, buscar:<texto>, abrir:<tela>, jogar:<id>, voltar, parar:<id>
using System.Text.Json;
namespace Ilhota { static class Dados { public static void Log(string s) => Console.WriteLine("log " + s); } }
static class Program
{
    static async Task Main(string[] a)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8; void Diz(string s) { lock (Console.Out) Console.WriteLine(System.Text.RegularExpressions.Regex.Replace(s, "base64,[^\"]+", m => "base64(" + m.Length / 1024 + ")")); }
        var fim = DateTime.Now.AddSeconds(int.Parse(a[0])); Ilhota.Sistema.Jogos.Comecar(Diz, () => false); await Task.Delay(1500);
        foreach (var p in a.Skip(1)) { var x = p.Split(':', 2); string v = x.Length > 1 ? x[1] : ""; await Ilhota.Sistema.Jogos.Pedir(JsonSerializer.SerializeToElement(new { pedido = x[0], jogo = v, q = v, tela = v }), Diz); Diz("feito " + x[0]); await Task.Delay(1500); }
        while (DateTime.Now < fim) await Task.Delay(200); Ilhota.Sistema.Jogos.Parar();
    }
}
