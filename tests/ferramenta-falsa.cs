// Um legendary e um nile de mentira, só para o teste: respondem no mesmo formato e "baixam" um joguinho, devagar e podendo parar.
using System; using System.Diagnostics; using System.IO; using System.Linq; using System.Threading;
class F {
  static string aqui = AppDomain.CurrentDomain.BaseDirectory, jogo = @"C:\GogTeste\jogo.exe";
  static string J(string s) { return s.Replace("\\", "\\\\"); }
  static string Ler(string a) { return File.Exists(a) ? File.ReadAllText(a) : ""; }
  static void Baixar(string pasta, string memoria, Action<int> conta) {
    Directory.CreateDirectory(pasta); int de = memoria != "" && File.Exists(memoria) ? int.Parse(File.ReadAllText(memoria)) : 0;
    File.AppendAllText(@"C:\GogTeste\pedidos.txt", "ferramenta continua de " + de + "\n");
    for (int i = de; i <= 100; i += 4) { conta(i); File.WriteAllText(Path.Combine(pasta, "parte.bin"), new string('x', i * 1000)); if (memoria != "") File.WriteAllText(memoria, i.ToString()); Thread.Sleep(900); }
    if (memoria != "") File.Delete(memoria); File.Copy(jogo, Path.Combine(pasta, "jogo.exe"), true);
  }
  static int Main(string[] a) {
    string nome = Path.GetFileNameWithoutExtension(Process.GetCurrentProcess().MainModule.FileName), tudo = string.Join(" ", a);
    Func<string, string> depois = k => { int i = Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; };
    if (nome == "legendary") {
      string c = Environment.GetEnvironmentVariable("LEGENDARY_CONFIG_PATH"), inst = Path.Combine(c, "installed.json"), conta = Path.Combine(c, "user.json");
      Action<string, string> gravar = (pasta, v) => File.WriteAllText(inst, "{\"Falso1\":{\"app_name\":\"Falso1\",\"title\":\"Epic Falso\",\"install_path\":\"" + J(pasta) + "\",\"install_size\":60000000,\"version\":\"" + v + "\",\"is_dlc\":false,\"install_tags\":[" + (tudo.Contains("--install-tag pt-BR") ? "\"\",\"pt-BR\"" : "\"\"") + "],\"prereq_info\":null}}");
      Func<string> onde = () => { var m = System.Text.RegularExpressions.Regex.Match(Ler(inst), "install_path\":\"(.*?)\""); return m.Groups[1].Value.Replace("\\\\", "\\"); };
      if (tudo.StartsWith("auth --code")) { if (a[2] != "c0d1g0ep1c") return 1; File.WriteAllText(conta, "{\"displayName\":\"Teste\"}"); return 0; }
      if (tudo.StartsWith("list-games")) {
        File.WriteAllText(Path.Combine(c, "version.json"), "{\"data\":{\"game_overrides\":{\"sdl_config\":{\"Falso1\":1}}}}");
        Directory.CreateDirectory(Path.Combine(c, "metadata")); string m = "{\"app_name\":\"@\",\"app_title\":\"#\",\"metadata\":{\"title\":\"#\",\"namespace\":\"ns\",\"id\":\"it\",\"developer\":\"Estúdio Épico\",\"categories\":[{\"path\":\"games\"},{\"path\":\"applications\"}],\"keyImages\":[]$}}";
        File.WriteAllText(Path.Combine(c, "metadata", "Falso1.json"), m.Replace("@", "Falso1").Replace("#", "Epic Falso").Replace("$", "")); File.WriteAllText(Path.Combine(c, "metadata", "Fora1.json"), m.Replace("@", "Fora1").Replace("#", "Vive na EA").Replace("$", ",\"customAttributes\":{\"ThirdPartyManagedApp\":{\"value\":\"The EA App\"}}"));
        Console.WriteLine("App name,App title,Version,Is DLC\nFalso1,\"Epic, Falso\",2,False\nDlc1,Extra,1,True\nFora1,Vive na EA,,False"); return 0; }
      if (a[0] == "info") { Console.WriteLine("{\"game\":{},\"install\":null,\"manifest\":{\"download_size\":50000000,\"disk_size\":60000000}}"); return 0; }
      // o português é uma parte separada, e de propósito não vem na primeira vez: o Covil tem que notar e completar
      if (tudo.StartsWith("list-files Falso1")) { Console.WriteLine("[{\"filename\":\"jogo.exe\",\"sha_hash\":\"aa\",\"install_tags\":[],\"file_size\":" + new FileInfo(jogo).Length + "},{\"filename\":\"vozes-pt.bin\",\"sha_hash\":\"bb\",\"install_tags\":[\"pt-BR\"],\"file_size\":10},{\"filename\":\"vozes-de.bin\",\"sha_hash\":\"cc\",\"install_tags\":[\"de-DE\"],\"file_size\":10}]"); return 0; }
      if (tudo.StartsWith("-y install Falso1") && tudo.Contains("--disable-patching")) { File.WriteAllText(Path.Combine(onde(), "vozes-pt.bin"), "0123456789"); File.Copy(Path.Combine(c, "tmp", "Falso1.resume"), @"C:\GogTeste\completar.txt", true); File.Delete(Path.Combine(c, "tmp", "Falso1.resume")); Console.Error.WriteLine("[cli] INFO: Finished installation process in 1.00 seconds."); return 0; }
      if (tudo.StartsWith("-y install Falso1") || tudo.StartsWith("-y update Falso1")) {
        bool novo = a[1] == "install"; string pasta = novo ? Path.Combine(depois("--base-path"), depois("--game-folder")) : onde(); Directory.CreateDirectory(Path.Combine(c, "tmp"));
        Console.Error.WriteLine("[cli] INFO: Download size: 47.68 MiB (Compression savings: 9.0%)");
        Baixar(pasta, Path.Combine(c, "tmp", "Falso1.resume"), i => { Console.Error.WriteLine("[DLManager] INFO: = Progress: " + i + ".00% (" + i + "/100), Running for 00:00:01, ETA: 00:00:09"); Console.Error.WriteLine("[DLManager] INFO:  + Download\t- 5.00 MiB/s (raw) / 6.00 MiB/s (decompressed)"); });
        gravar(pasta, novo ? "1" : "2"); Console.Error.WriteLine("[cli] INFO: Finished installation process in 9.00 seconds."); return 0; }
      if (a[0] == "launch") { Process.Start(new ProcessStartInfo(Path.Combine(onde(), "jogo.exe")) { UseShellExecute = false }); return 0; }
      if (tudo.StartsWith("-y uninstall")) { Directory.Delete(onde(), true); File.WriteAllText(inst, "{}"); return 0; }
      if (a[0] == "list-installed") { Console.WriteLine("App name\tApp title\tInstalled version\tAvailable version\tUpdate available\tInstall size\tInstall path\tPlatform"); if (onde() != "") Console.WriteLine("Falso1\tEpic Falso\t1\t2\t" + (Ler(inst).Contains("\"version\":\"1\"") ? "True" : "False") + "\t1\tx\tWindows"); return 0; }
    } else {
      string c = Path.Combine(Environment.GetEnvironmentVariable("NILE_CONFIG_PATH"), "nile"), inst = Path.Combine(c, "installed.json"); Directory.CreateDirectory(c);
      Func<string> onde = () => { var m = System.Text.RegularExpressions.Regex.Match(Ler(inst), "path\": \"(.*?)\""); return m.Groups[1].Value.Replace("\\\\", "\\"); };
      if (tudo == "auth --login --non-interactive") { Console.WriteLine("{\"client_id\": \"cid\", \"code_verifier\": \"ver\", \"serial\": \"ser\", \"url\": \"http://127.0.0.1:8099/amazon/ap/signin?x=1\"}"); return 0; }
      if (a[0] == "register") { if (depois("--code") != "codigo-amazon" || depois("--serial") != "ser") return 1; File.WriteAllText(Path.Combine(c, "current_user.json"), "{\"name\": \"T\", \"user_id\": \"amzn1.x\"}"); return 0; }
      if (tudo.StartsWith("library sync")) { File.WriteAllText(Path.Combine(c, "library.json"), "[{\"id\": \"e1\", \"product\": {\"id\": \"amzn1.adg.product.p1\", \"title\": \"Prime Falso\", \"productDetail\": {\"details\": {\"developer\": \"Estúdio P\", \"releaseDate\": \"2020-02-02T00:00:00Z\"}}}}]"); return 0; }
      if (tudo.StartsWith("install --info")) { Console.WriteLine("{\"download_size\": 30000000}"); return 0; }
      if (a[0] == "install") { string p = depois("--path"); Baixar(p, "", i => Console.Error.WriteLine("INFO [PROGRESS]:\t = Progress: " + i + ".00 " + i * 300000 + "/30000000, Running for: 00:00:01, ETA: 00:00:09")); File.WriteAllText(inst, "[{\"id\": \"" + a[a.Length - 1] + "\", \"version\": \"1\", \"path\": \"" + J(p) + "\", \"size\": 30000000}]"); Console.Error.WriteLine("INFO [CLI]:\t Download complete"); return 0; }
      if (a[0] == "launch") { Process.Start(new ProcessStartInfo(Path.Combine(onde(), "jogo.exe")) { UseShellExecute = false }); return 0; }
      if (a[0] == "uninstall") { Directory.Delete(onde(), true); File.WriteAllText(inst, "[]"); return 0; }
      if (a[0] == "list-updates") { Console.WriteLine("[]"); return 0; }
    }
    Console.Error.WriteLine("ERROR: pedido desconhecido " + tudo); return 2;
  }
}
