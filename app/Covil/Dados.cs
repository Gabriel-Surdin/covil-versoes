// Onde o Covil guarda as coisas dele, o registro de erros e a versão.
// Programa: %LOCALAPPDATA%\Programs\Covil (o instalador cuida; nada é gravado lá).
// Dados:    %LOCALAPPDATA%\Covil (tudo o que é seu: configurações, logins, saves, registro de erros).
using System.Reflection;
using System.Text.Json.Nodes;

namespace Covil;

static class Dados
{
    public static readonly string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Covil");
    // Coisas descartáveis: o navegador interno e a atualização baixada (o desinstalador sempre apaga)
    public static string PastaNavegador => Path.Combine(Pasta, "navegador");
    public static string PastaAtualizacao => Path.Combine(Pasta, "atualizacao");
    public static string PastaImagens => Path.Combine(Pasta, "imagens");
    public static string Programa => AppContext.BaseDirectory;
    public static string Interface => Path.Combine(Programa, "interface");
    static string Config => Path.Combine(Pasta, "config.json");

    // Ferramentas de desenvolvedor na janela: criar o arquivo %LOCALAPPDATA%\Covil\dev.txt
    public static bool Dev => File.Exists(Path.Combine(Pasta, "dev.txt"));

    public static void Preparar()
    {
        try { Directory.CreateDirectory(Pasta); } catch { }
    }

    public static string Versao
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
            int mais = v.IndexOf('+'); // tira o "+commit" que o .NET acrescenta
            return mais > 0 ? v[..mais] : v;
        }
    }

    static readonly object trava = new();

    public static void Log(string s)
    {
        try
        {
            lock (trava)
            {
                string arq = Path.Combine(Pasta, "log.txt");
                var info = new FileInfo(arq);
                if (info.Exists && info.Length > 512 * 1024) File.Move(arq, Path.Combine(Pasta, "log-anterior.txt"), true);
                File.AppendAllText(arq, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + s + Environment.NewLine);
            }
        }
        catch { }
    }

    // Configurações simples (chave → valor) em config.json. A gravação troca o arquivo de uma vez e guarda o
    // anterior em config.json.bak: se a energia cair no meio, a leitura usa a cópia.
    public static JsonObject LerConfig()
    {
        lock (trava)
        {
            foreach (var arq in new[] { Config, Config + ".bak" })
            {
                try { if (File.Exists(arq) && JsonNode.Parse(File.ReadAllText(arq)) is JsonObject c) return c; }
                catch (Exception e) { Log("config (ler " + Path.GetFileName(arq) + "): " + e.Message); }
            }
            return new JsonObject();
        }
    }

    public static void SalvarConfig(JsonObject c)
    {
        try
        {
            lock (trava)
            {
                string tmp = Config + ".tmp";
                using (var f = new FileStream(tmp, FileMode.Create)) { f.Write(System.Text.Encoding.UTF8.GetBytes(c.ToJsonString())); f.Flush(true); }
                if (File.Exists(Config)) File.Replace(tmp, Config, Config + ".bak"); else File.Move(tmp, Config);
            }
        }
        catch (Exception e) { Log("config (salvar): " + e.Message); }
    }
}
