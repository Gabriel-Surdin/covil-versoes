// A janela do Covil: uma página (pasta interface\) aberta no WebView2, o motor do Edge que já vem no Windows 11.
// A página é servida em https://covil.app/ (endereço interno, não vai para a internet) e conversa com o app
// por mensagens JSON: a página manda {tipo:...} e recebe {tipo:...}.
//
// A faixa de título do Windows não aparece (WM_NCCALCSIZE), mas a janela continua normal para o sistema: encaixa,
// tem sombra, redimensiona e maximiza só na área livre da tela (a Ilhota reserva o topo).
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Covil;

sealed class Janela : Form
{
    const string Origem = "https://covil.app/";
    static readonly TimeSpan TempoParaLiberar = TimeSpan.FromMinutes(30);
    readonly Contexto contexto;
    readonly System.Windows.Forms.Timer liberar = new() { Interval = (int)TempoParaLiberar.TotalMilliseconds };
    WebView2 web;
    CoreWebView2Environment ambiente;
    public Biblioteca Biblioteca { get; }
    bool pronta, fechada, mostrada;
    string telaPendente, jogoPendente;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr depois, int x, int y, int l, int a, uint opcoes);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int i, uint dpi);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int tecla);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    public Janela(Contexto contexto)
    {
        this.contexto = contexto;
        Text = "Covil";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Color.Black;
        MinimumSize = new Size(1000, 640);
        StartPosition = FormStartPosition.Manual;
        RestaurarPosicao();
        Biblioteca = new Biblioteca(this);
        Painel = new Painel(async () => ambiente ??= await CoreWebView2Environment.CreateAsync(null, Dados.PastaNavegador), Biblioteca.PedidoDoPainel);
        VisibleChanged += (s, e) => Biblioteca.ConferirControle(); Controle.Home += () => NaTela(Biblioteca.ApertouHome); Controle.Comecar();
        liberar.Tick += (s, e) => { liberar.Stop(); if (!Visible) SoltarPagina(); };
        Activated += (s, e) => Foco(true);
        Deactivate += (s, e) => Foco(false);
        _ = Handle; // cria a janela já (mesmo escondida) para receber os sinais
        Sinal.Ouvir(() => { Dados.Log("sinal recebido"); NaTela(() => { Dados.Log("chamaram a janela"); Mostrar(); }); }, () => NaTela(contexto.Sair), () => NaTela(() => Mostrar("tv")), p => NaTela(() => contexto.Atender(p)));
        Iniciar();
    }

    // Roda na linha da janela, fora de qualquer aviso do WebView2
    public void NaTela(Action a) { try { if (!IsDisposed) BeginInvoke(a); } catch { } }

    async void Iniciar()
    {
        try
        {
            var este = web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.Black };
            Controls.Add(este);
            ambiente ??= await CoreWebView2Environment.CreateAsync(null, Dados.PastaNavegador);
            await este.EnsureCoreWebView2Async(ambiente);
            if (este != web) return;
            var w = este.CoreWebView2;
            bool dev = Dados.Dev;
            w.Settings.AreDevToolsEnabled = dev;
            w.Settings.AreDefaultContextMenusEnabled = dev;
            w.Settings.AreBrowserAcceleratorKeysEnabled = dev;
            w.Settings.IsStatusBarEnabled = false;
            w.Settings.IsZoomControlEnabled = false;
            w.Settings.IsPasswordAutosaveEnabled = false;
            w.Settings.IsGeneralAutofillEnabled = false;
            w.SetVirtualHostNameToFolderMapping("covil.app", Dados.Interface, CoreWebView2HostResourceAccessKind.DenyCors);
            Directory.CreateDirectory(Dados.PastaImagens);
            w.SetVirtualHostNameToFolderMapping("imagens.covil.app", Dados.PastaImagens, CoreWebView2HostResourceAccessKind.Allow); // Allow: a página lê a cor da arte

            // Só a página do Covil abre aqui dentro; links para fora vão para o navegador padrão
            w.NavigationStarting += (s, e) =>
            {
                if (e.Uri.StartsWith(Origem, StringComparison.OrdinalIgnoreCase)) return;
                e.Cancel = true;
                AbrirFora(e.Uri);
            };
            w.NewWindowRequested += (s, e) => { e.Handled = true; AbrirFora(e.Uri); };
            w.WebMessageReceived += (s, e) =>
            {
                if (!e.Source.StartsWith(Origem, StringComparison.OrdinalIgnoreCase)) return;
                try { Tratar(JsonNode.Parse(e.WebMessageAsJson) as JsonObject); }
                catch (Exception x) { Dados.Log("mensagem da página: " + x.Message); }
            };
            w.ProcessFailed += (s, e) =>
            {
                Dados.Log("navegador interno caiu: " + e.ProcessFailedKind);
                if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited) try { w.Reload(); } catch { }
                if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke(() => { SoltarPagina(); ambiente = null; if (Visible) Iniciar(); });
            };
            w.Navigate(Origem + "index.html");
        }
        catch (Exception e)
        {
            Dados.Log("WebView2: " + e);
            if (Visible) MessageBox.Show("O Covil precisa do WebView2 da Microsoft (já vem no Windows 11) e não conseguiu iniciá-lo.\n\n" + e.Message,
                "Covil", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // Libera a memória da página (janela fechada há um bom tempo); ela volta sozinha ao abrir
    void SoltarPagina()
    {
        pronta = false;
        var velha = web; web = null;
        if (velha == null) return;
        Controls.Remove(velha);
        try { velha.Dispose(); } catch { }
        Dados.Log("página liberada da memória");
    }

    static void AbrirFora(string url)
    {
        if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return;
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }

    // Mensagens que a página manda
    void Tratar(JsonObject m)
    {
        switch ((string)m?["tipo"])
        {
            case "pronta":
                pronta = true;
                Dados.Log("página pronta");
                Vigia.EstouBem();
                Enviar(Ajustes.ParaPagina());
                Enviar(new { tipo = "app", versao = Dados.Versao, voltou = VoltouDe() });
                Enviar(Atualizacao.Estado());
                EnviarJanela();
                Biblioteca.PaginaPronta(); if (Tv) Enviar(new { tipo = "ir", tela = "tv" });
                if (telaPendente != null) { Enviar(new { tipo = "ir", tela = telaPendente, jogo = jogoPendente }); telaPendente = null; }
                Foco(ContainsFocus || ActiveForm == this);
                break;
            case "ajuste": Ajustes.Mudar((string)m["chave"], m["valor"]); Enviar(Ajustes.ParaPagina()); break;
            case "jogo": Biblioteca.Pedido(m); break;
            case "listas": Biblioteca.GuardarListas(m); break;
            case "procurar-atualizacao": Atualizacao.Procurar(true); break;
            case "instalar-atualizacao": Atualizacao.InstalarAgora(); break;
            case "abrir-pasta-dados": try { Process.Start(new ProcessStartInfo(Dados.Pasta) { UseShellExecute = true }); } catch { } break;
            // NaTela: fora do aviso do WebView2, que não aceita ser chamado de volta lá de dentro
            case "janela-minimizar": NaTela(() => WindowState = FormWindowState.Minimized); break;
            case "janela-tamanho": NaTela(() => { if (!Tv) WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; }); break;
            case "janela-mover": NaTela(() => { if (!Tv) Arrastar(); }); break;
            case "tv": NaTela(() => TelaDaTv((bool?)m["ativo"] == true)); break;
            case "voltar-jogo": NaTela(Biblioteca.VoltarAoJogo); break;
            case "barra-de-jogos": try { Process.Start(new ProcessStartInfo("ms-settings:gaming-gamebar") { UseShellExecute = true }); } catch { } break;
            case "painel" when Dados.Dev: NaTela(Biblioteca.AbrirPainel); break; // só o teste automático: o computador dele não tem controle
            case "menu-bandeja" when Dados.Dev: NaTela(contexto.AbrirMenu); break;
            case "janela-fechar": NaTela(Close); break;
            case "janela-borda": // puxar pela borda de cima, que a página cobre
                NaTela(() => { if (WindowState == FormWindowState.Normal) { ReleaseCapture(); SendMessage(Handle, 0xA1, 12, IntPtr.Zero); } });
                break;
        }
    }

    // A pessoa segurou o topo da página e puxou: o Windows assume o movimento (encaixar nas bordas, outro monitor).
    // Maximizada, a janela volta ao tamanho normal embaixo do mouse, como em qualquer programa.
    void Arrastar()
    {
        if ((GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 2 : 1) & 0x8000) == 0) return; // já soltou
        var c = Cursor.Position;
        if (WindowState == FormWindowState.Maximized)
        {
            var antes = Bounds; double onde = Math.Clamp((c.X - antes.X) / (double)Math.Max(1, antes.Width), 0, 1); int alto = Math.Clamp(c.Y - Math.Max(antes.Y, Screen.FromHandle(Handle).WorkingArea.Y), 4, 50 * DeviceDpi / 96);
            WindowState = FormWindowState.Normal;
            SetWindowPos(Handle, IntPtr.Zero, c.X - (int)(onde * Width), c.Y - alto, 0, 0, 0x15); // muda só o lugar
        }
        ReleaseCapture(); SendMessage(Handle, 0xA1, 2, (IntPtr)((c.Y << 16) | (c.X & 0xFFFF)));
    }

    // Conta uma vez só que a atualização falhou e a versão anterior voltou
    static string VoltouDe()
    {
        var c = Dados.LerConfig();
        string v = (string)c["atualizacao_voltou"];
        if (v != null) { c.Remove("atualizacao_voltou"); Dados.SalvarConfig(c); }
        return v;
    }

    // Manda uma mensagem para a página (pode ser chamado de qualquer linha)
    public void Enviar(object msg)
    {
        if (IsDisposed || fechada) return;
        if (InvokeRequired) { try { BeginInvoke(() => Enviar(msg)); } catch { } return; }
        if (!pronta) return;
        try { web?.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(msg)); } catch { }
    }

    void EnviarJanela() => Enviar(new { tipo = "janela", max = WindowState == FormWindowState.Maximized });

    // ---- Modo TV: a janela cobre a tela principal inteira, até a barra de tarefas; ao sair, volta como estava ----
    public Painel Painel { get; private set; }
    Rectangle antesDaTv; bool maxAntesDaTv; public bool Tv { get; private set; }
    public bool NaFrente => Visible && GetForegroundWindow() == Handle;
    void TelaDaTv(bool liga)
    {
        if (liga == Tv) return;
        if (liga) { SalvarPosicao(); maxAntesDaTv = WindowState == FormWindowState.Maximized; antesDaTv = maxAntesDaTv ? RestoreBounds : Bounds; Tv = true; WindowState = FormWindowState.Normal; FormBorderStyle = FormBorderStyle.None; Bounds = Screen.PrimaryScreen.Bounds; }
        else { FormBorderStyle = FormBorderStyle.Sizable; Bounds = antesDaTv; if (maxAntesDaTv) WindowState = FormWindowState.Maximized; Tv = false; lembrouMaximizada = maxAntesDaTv; EnviarJanela(); }
        Dados.Log(liga ? "modo tv" : "saiu do modo tv");
    }

    void Foco(bool naFrente)
    {
        Enviar(new { tipo = "foco", ativo = naFrente });
        NaTela(() => Leve.Aplicar(web?.CoreWebView2 == null ? null : ambiente, naFrente));
    }

    public void Mostrar(string tela = null, string jogo = null)
    {
        liberar.Stop();
        if (tela != null) { if (pronta) Enviar(new { tipo = "ir", tela, jogo }); else { telaPendente = tela; jogoPendente = jogo; } }
        if (web == null) Iniciar();
        else { web.Visible = true; if (web.CoreWebView2 != null) web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; }
        if (!Visible)
        {
            // o Windows esquece o maximizado de uma janela criada escondida: pede de novo ao mostrar
            bool cheia = lembrouMaximizada;
            mostrada = true;
            Show();
            if (cheia && WindowState != FormWindowState.Maximized) WindowState = FormWindowState.Maximized;
        }
        if (WindowState == FormWindowState.Minimized) WindowState = lembrouMaximizada && !Tv ? FormWindowState.Maximized : FormWindowState.Normal;
        Activate();
        SetForegroundWindow(Handle); global::Covil.Painel.Frente(Handle);
    }

    // O X esconde: a página para de desenhar e, se tiver atualização baixada, aproveita para instalar
    public void Esconder()
    {
        if (Tv) { Enviar(new { tipo = "tv", ativo = false }); TelaDaTv(false); }
        SalvarPosicao();
        Hide();
        if (web != null)
        {
            web.Visible = false; // sem isto o WebView2 continua trabalhando escondido
            if (web.CoreWebView2 != null) web.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
        }
        Foco(false);
        liberar.Start();
        Atualizacao.AoEsconder();
        Dados.Log("janela guardada");
    }

    // ---- posição da janela (lembra onde estava; na primeira vez abre maximizada) ----
    bool lembrouMaximizada = true;

    void RestaurarPosicao()
    {
        var c = Dados.LerConfig();
        var area = Screen.PrimaryScreen.WorkingArea; // tamanho ao sair do maximizado na primeira vez
        var r = new Rectangle(area.X + area.Width / 10, area.Y + area.Height / 10, area.Width * 8 / 10, area.Height * 8 / 10);
        try
        {
            if (c["janela"] is JsonObject j)
            {
                var g = new Rectangle((int)j["x"], (int)j["y"], (int)j["l"], (int)j["a"]);
                if (Screen.AllScreens.Any(t => t.WorkingArea.IntersectsWith(g))) { r = g; lembrouMaximizada = (bool)j["max"]; }
            }
        }
        catch { }
        Bounds = r;
        if (lembrouMaximizada) WindowState = FormWindowState.Maximized;
    }

    public void SalvarPosicao()
    {
        if (!mostrada || Tv || WindowState == FormWindowState.Minimized) return;
        var r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        lembrouMaximizada = WindowState == FormWindowState.Maximized;
        var c = Dados.LerConfig();
        c["janela"] = new JsonObject { ["x"] = r.X, ["y"] = r.Y, ["l"] = r.Width, ["a"] = r.Height, ["max"] = lembrouMaximizada };
        Dados.SalvarConfig(c);
    }

    // Ao voltar do maximizado, o Windows já devolve o tamanho certo; o WinForms refaz a conta somando a faixa de
    // título, que aqui não existe, e a janela cresceria a cada vez. Dentro desse aviso, vale o que o Windows decidiu.
    bool windowsDecide;
    protected override void SetBoundsCore(int x, int y, int l, int a, BoundsSpecified quais) { if (!windowsDecide) base.SetBoundsCore(x, y, l, a, quais); }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int sim = 1; DwmSetWindowAttribute(Handle, 20, ref sim, 4); // bordas escuras
        SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37); // refaz a moldura já sem a faixa de título
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Tv && Visible && WindowState == FormWindowState.Normal && Bounds != Screen.PrimaryScreen.Bounds) NaTela(() => { if (Tv && WindowState == FormWindowState.Normal) Bounds = Screen.PrimaryScreen.Bounds; }); // a resolução mudou
        if (Visible && !Tv && WindowState != FormWindowState.Minimized) { lembrouMaximizada = WindowState == FormWindowState.Maximized; if (pronta) EnviarJanela(); }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        fechada = true;
        base.OnFormClosed(e);
        liberar.Dispose();
        try { web?.Dispose(); } catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x83 && m.WParam != IntPtr.Zero) // WM_NCCALCSIZE: tira só a faixa de cima
        {
            int topo = Marshal.ReadInt32(m.LParam, 4);
            base.WndProc(ref m);
            if (IsZoomed(Handle)) { uint dpi = (uint)DeviceDpi; topo += GetSystemMetricsForDpi(33, dpi) + GetSystemMetricsForDpi(92, dpi); } // maximizada, a borda fica fora da tela
            Marshal.WriteInt32(m.LParam, 4, topo);
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg is 0x47 or 0x05) // WM_WINDOWPOSCHANGED, WM_SIZE
        {
            bool antes = windowsDecide; windowsDecide = true;
            try { base.WndProc(ref m); } finally { windowsDecide = antes; }
            return;
        }
        base.WndProc(ref m);
    }
}
