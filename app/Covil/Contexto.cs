// O Covil enquanto está rodando: a janela e o ícone perto do relógio.
// O X da janela só esconde (o Covil continua no ícone), a não ser que a pessoa escolha "Fechar de vez" em Ajustes.
using System.Runtime.InteropServices;

namespace Covil;

sealed class Contexto : ApplicationContext
{
    readonly Janela janela;
    readonly NotifyIcon icone;
    bool saindo;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int valor, int tam);

    public Contexto(bool escondido, bool tv = false, string pedido = "")
    {
        janela = new Janela(this);
        janela.FormClosing += (s, e) =>
        {
            // Outro programa pedindo para fechar (a Ilhota, por exemplo) chega como TaskManagerClosing: vale o mesmo que o X
            if (saindo || e.CloseReason == CloseReason.WindowsShutDown) return;
            e.Cancel = true;
            // Depois que o aviso de fechar terminar: falar com o WebView2 no meio dele trava a janela
            janela.BeginInvoke(Ajustes.FecharDeVez ? Sair : janela.Esconder);
        };

        menu = new ContextMenuStrip { ShowImageMargin = false, Renderer = new MenuEscuro(), BackColor = MenuEscuro.Fundo, ForeColor = Color.White, Font = new Font("Segoe UI", 9.5f), Padding = new Padding(5) };
        menu.HandleCreated += (s, e) => { int redondo = 2; DwmSetWindowAttribute(menu.Handle, 33, ref redondo, 4); };
        menu.Opening += (s, e) => { Montar(); e.Cancel = false; };
        menu.Opened += (s, e) => Esticar();
        Montar();

        icone = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath), Text = "Covil", ContextMenuStrip = menu, Visible = true };
        icone.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) janela.Mostrar(); };

        // Com a janela guardada, o Windows (e a Ilhota) mostram o aviso; com ela aberta, a página mostra
        janela.Biblioteca.Pronto += nome =>
        {
            if (janela.Visible) janela.Enviar(new { tipo = "avisar", texto = nome + " está pronto para jogar" });
            else icone.ShowBalloonTip(5000, nome, "Pronto para jogar", ToolTipIcon.None);
        };
        string avisoLeva = "biblioteca"; janela.Biblioteca.Pronto += _ => avisoLeva = "biblioteca";
        janela.Biblioteca.Aviso += (titulo, texto, tela) => { if (janela.Visible) { janela.Enviar(new { tipo = "avisar", texto = titulo, leva = tela }); return; } avisoLeva = tela; icone.ShowBalloonTip(5000, titulo, texto, ToolTipIcon.None); };
        janela.Biblioteca.MostrarTela = (tela, jogo) => janela.Mostrar(tela, jogo);
        icone.BalloonTipClicked += (s, e) => janela.Mostrar(avisoLeva);

        Atualizacao.Comecar(janela.Enviar, () => janela.Visible, Sair);
        if (!escondido) janela.Mostrar(tv ? "tv" : null); if (pedido != "") Atender(pedido);
        barra.Tick += (s, e) => { barra.Stop(); EscreverBarra(); }; janela.Biblioteca.Mudou += () => janela.NaTela(() => { if (!saindo && !barra.Enabled) barra.Start(); }); barra.Start();
    }

    // ---- menu do ícone: feito na hora de abrir, com os jogos de agora ----
    readonly ContextMenuStrip menu;
    void Montar()
    {
        foreach (ToolStripItem v in menu.Items) if (v.Tag is Image im) im.Dispose();
        menu.Items.Clear(); float k = menu.DeviceDpi / 96f; var (aberto, recentes, gratis, baixando) = janela.Biblioteca.ParaMenu();
        void Item(string nome, Action a, string capa = null, string fim = "")
        {
            var i = new ToolStripMenuItem(nome.Replace("&", "&&"), null, (s, e) => a()) { AutoSize = false, Size = new Size((int)(258 * k), (int)((capa == null ? 32 : 46) * k)), ShortcutKeyDisplayString = fim, AccessibleDescription = capa == null ? "" : "jogo" };
            if (!string.IsNullOrEmpty(capa) && File.Exists(capa) && Covil.Lojas.SteamCatalogo.Pequena(capa, (int)(26 * k)) is { Length: > 0 } b) i.Tag = Image.FromStream(new MemoryStream(b));
            menu.Items.Add(i);
        }
        void Risco() => menu.Items.Add(new ToolStripSeparator());
        void Pedir(string acao, string id) => janela.Biblioteca.Pedido(new System.Text.Json.Nodes.JsonObject { ["acao"] = acao, ["id"] = id });
        if (aberto != null) { Item("Parar " + aberto.Nome, () => Pedir("parar", aberto.Id), aberto.Capa); Risco(); }
        else if (recentes.Count > 0) { foreach (var j in recentes) Item(j.Nome, () => Pedir("jogar", j.Id), j.Capa); Risco(); }
        Item("Início", () => janela.Mostrar("inicio")); Item("Biblioteca", () => janela.Mostrar("biblioteca")); Item("Loja", () => janela.Mostrar("loja"));
        Item("Grátis", () => janela.Mostrar("gratis"), null, gratis > 0 ? gratis.ToString() : ""); Item("Downloads", () => janela.Mostrar("downloads"), null, baixando); Risco();
        Item("Modo TV", () => janela.Mostrar("tv")); Item("Ajustes", () => janela.Mostrar("ajustes")); Risco();
        Item("Reiniciar o Covil", Reiniciar); Item("Sair do Covil", Sair);
    }
    // O Windows guarda uma faixa à direita para setas que aqui não existem: as linhas ocupam a largura toda
    void Esticar() { int w = menu.ClientSize.Width - menu.Padding.Horizontal; if (w > 100) foreach (ToolStripItem i in menu.Items) if (i is ToolStripMenuItem && i.Width != w) i.Width = w; }
    public void AbrirMenu() { var t = Screen.PrimaryScreen.WorkingArea; menu.Show(new Point(t.Right - 300, t.Bottom - 20), ToolStripDropDownDirection.AboveRight); }

    // ---- botão direito no ícone da barra de tarefas: a mesma lista, escrita de novo quando algo muda ----
    readonly System.Windows.Forms.Timer barra = new() { Interval = 1200 }; int semJogos;
    void EscreverBarra(bool aberto = true)
    {
        var (jogando, recentes, gratis, baixando) = janela.Biblioteca.ParaMenu(); if (aberto && jogando == null && recentes.Count == 0 && ++semJogos < 8) { barra.Start(); return; } // acabou de abrir: a biblioteca ainda está chegando
        BarraDeTarefas.Linha J(string nome, string acao, Biblioteca.NoMenu j) => new(nome, $"--{acao} \"{j.Id}\"", BarraDeTarefas.IconeDaCapa(j.Id, j.Capa));
        BarraDeTarefas.Linha T(string nome, string pedido, string icone) => new(nome, pedido, BarraDeTarefas.Icone(icone)); if (!aberto) jogando = null;
        var t = new List<BarraDeTarefas.Linha> { T("Início", "--ir inicio", "house"), T("Biblioteca", "--ir biblioteca", "squares-four"), T("Loja", "--ir loja", "storefront"), T(gratis > 0 ? $"Grátis ({gratis})" : "Grátis", "--ir gratis", "gift"), T(baixando != "" ? $"Downloads ({baixando})" : "Downloads", "--ir downloads", "download-simple"), new("", ""), T("Modo TV", "--ir tv", "television-simple"), T("Ajustes", "--ir ajustes", "gear-six") };
        if (aberto) t.AddRange(new[] { new BarraDeTarefas.Linha("", ""), T("Reiniciar o Covil", "--reiniciar", "arrows-clockwise"), T("Sair do Covil", "--sair", "power") });
        BarraDeTarefas.Escrever(jogando != null ? "Jogando agora" : "Jogar", jogando != null ? new() { J("Parar " + jogando.Nome, "parar", jogando) } : recentes.Select(j => J(j.Nome, "jogar", j)).ToList(), t);
    }
    public void Atender(string pedido)
    {
        var p = pedido.Split(' ', 2); string x = p.Length > 1 ? p[1].Trim() : ""; Dados.Log("pedido da barra: " + pedido);
        switch (p[0])
        {
            case "--ir": if (x is "inicio" or "biblioteca" or "loja" or "gratis" or "downloads" or "ajustes" or "tv") janela.Mostrar(x); break;
            case "--reiniciar": Reiniciar(); break;
            case "--sair": Sair(); break;
            case "--jogar" or "--parar": // com o Covil acabando de abrir, espera a biblioteca chegar
                int vezes = 0; var t = new System.Windows.Forms.Timer { Interval = 500 }; bool Foi() { if (!janela.Biblioteca.Conhece(x)) return false; janela.Biblioteca.Pedido(new System.Text.Json.Nodes.JsonObject { ["acao"] = p[0][2..], ["id"] = x }); return true; }
                if (Foi()) { t.Dispose(); break; } t.Tick += (s, e) => { if (saindo || Foi() || ++vezes > 60) { t.Stop(); t.Dispose(); } }; t.Start(); break;
        }
    }

    void Reiniciar()
    {
        Dados.Log("reiniciando");
        reabrir = true; Sair(); // Program.cs abre outra vez depois de soltar a trava de "só um aberto"
    }
    public static bool reabrir;

    public void Sair()
    {
        if (saindo) return;
        saindo = true; barra.Stop(); EscreverBarra(false);
        Dados.Log("saindo"); janela.Biblioteca.Fechar();
        janela.SalvarPosicao();
        icone.Visible = false;
        icone.Dispose();
        janela.Close();
        ExitThread();
    }
}

// Menu do ícone com a cara da família: escuro, sem bordas do Windows
sealed class MenuEscuro : ToolStripRenderer
{
    public static readonly Color Fundo = Color.FromArgb(22, 22, 22);
    static readonly Color Passando = Color.FromArgb(46, 46, 46), Fraco = Color.FromArgb(160, 160, 160);

    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using var b = new SolidBrush(Fundo); e.Graphics.FillRectangle(b, e.AffectedBounds); }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; float k = g.DpiX / 96f; int h = e.Item.Height;
        using (var f = new SolidBrush(Fundo)) g.FillRectangle(f, new Rectangle(Point.Empty, e.Item.Size));
        if (e.Item.Selected) { using var p = Redondo(new RectangleF(0, 1, e.Item.Width - 1, h - 2), 7 * k); using var b = new SolidBrush(Passando); g.FillPath(b, p); }
        if (e.Item.Tag is not Image && e.Item.AccessibleDescription == "jogo") { using var p = Redondo(new RectangleF(8 * k, (h - 36 * k) / 2, 24 * k, 36 * k), 4 * k); using var b = new SolidBrush(Passando); g.FillPath(b, p); TextRenderer.DrawText(g, (e.Item.Text ?? " ").TrimStart()[..1].ToUpperInvariant(), e.Item.Font, Rectangle.Round(new RectangleF(8 * k, 0, 24 * k, h)), Fraco, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); }
        if (e.Item.Tag is Image i) { float l = 24 * k, a = Math.Min(h - 8 * k, l * i.Height / i.Width); g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; using var p = Redondo(new RectangleF(8 * k, (h - a) / 2, l, a), 4 * k); g.SetClip(p); g.DrawImage(i, 8 * k, (h - a) / 2, l, a); g.ResetClip(); }
    }
    static System.Drawing.Drawing2D.GraphicsPath Redondo(RectangleF r, float d) { var p = new System.Drawing.Drawing2D.GraphicsPath(); d *= 2; p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p; }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using var p = new Pen(Passando); e.Graphics.DrawLine(p, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2); }
    // O nome e, à direita, o número. O Windows chama uma vez para cada: aqui os dois saem de uma vez só
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if (e.Item is not ToolStripMenuItem m) { base.OnRenderItemText(e); return; } if (e.Text != m.Text) return;
        float k = e.Graphics.DpiX / 96f; int x = (int)((m.AccessibleDescription == "jogo" ? 42 : 12) * k), fim = (int)(10 * k); var r = new Rectangle(x, 0, m.Width - x - fim, m.Height); string n = m.ShortcutKeyDisplayString ?? "";
        if (n != "") TextRenderer.DrawText(e.Graphics, n, m.Font, r, Fraco, TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
        if (n != "") r.Width -= (int)(30 * k); TextRenderer.DrawText(e.Graphics, m.Text, m.Font, r, Color.White, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }
}
