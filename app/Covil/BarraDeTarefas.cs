// Botão direito no ícone da barra de tarefas: as mesmas opções do ícone perto do relógio.
// Esse menu é do Windows ("jump list"): ele só aceita uma lista pronta, em que cada linha abre o Covil.exe com um pedido (ver Program.cs).
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Covil;

static class BarraDeTarefas
{
    public sealed record Linha(string Nome, string Pedido, string Icone = ""); // Nome vazio = risco
    static readonly string Icones = Path.Combine(Dados.Pasta, "atalhos"); static string ultima = "";

    // A capa vira um ícone quadrado; é feita uma vez só para cada capa
    public static string IconeDaCapa(string id, string capa)
    {
        try
        {
            if (string.IsNullOrEmpty(capa) || !File.Exists(capa)) return ""; string f = Path.Combine(Icones, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(id + File.GetLastWriteTimeUtc(capa).Ticks)))[..16] + ".ico"); if (File.Exists(f)) return f;
            Directory.CreateDirectory(Icones); const int n = 48; using var m = new MemoryStream(File.ReadAllBytes(capa)); using var i = Image.FromStream(m); using var b = new Bitmap(n, n, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; using var p = new System.Drawing.Drawing2D.GraphicsPath(); const int d = 18; p.AddArc(0, 0, d, d, 180, 90); p.AddArc(n - d, 0, d, d, 270, 90); p.AddArc(n - d, n - d, d, d, 0, 90); p.AddArc(0, n - d, d, d, 90, 90); p.CloseFigure();
                int l = Math.Min(i.Width, i.Height); using var t = new Bitmap(n, n); using (var h = Graphics.FromImage(t)) { h.InterpolationMode = g.InterpolationMode; h.DrawImage(i, new Rectangle(0, 0, n, n), new Rectangle((i.Width - l) / 2, (i.Height - l) / 4, l, l), GraphicsUnit.Pixel); } using var tinta = new TextureBrush(t); g.FillPath(tinta, p);
            }
            using var s = new MemoryStream(); b.Save(s, System.Drawing.Imaging.ImageFormat.Png); using var w = new BinaryWriter(File.Create(f)); // .ico com um PNG dentro
            w.Write((short)0); w.Write((short)1); w.Write((short)1); w.Write((byte)n); w.Write((byte)n); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write((int)s.Length); w.Write(22); w.Write(s.ToArray()); return f;
        }
        catch (Exception e) { Dados.Log("ícone da barra: " + e.Message); return ""; }
    }
    public static string Icone(string nome) { bool claro = false; try { claro = (Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0) as int?) == 1; } catch { } return Path.Combine(Dados.Interface, "atalhos", nome + (claro ? "-escuro" : "-claro") + ".ico"); }

    public static void Escrever(string titulo, List<Linha> jogos, List<Linha> tarefas)
    {
        string agora = titulo + "|" + string.Join("|", jogos.Concat(tarefas)); if (agora == ultima) return;
        try
        {
            var lista = (ICustomDestinationList)new DestinationList(); lista.SetAppID(Program.AppId); var ia = typeof(IObjectArray).GUID; lista.BeginList(out _, ref ia, out var tirados);
            var fora = new HashSet<string>(); if (tirados is IObjectArray r) { r.GetCount(out uint q); for (uint i = 0; i < q; i++) try { var il = typeof(IShellLinkW).GUID; r.GetAt(i, ref il, out var o); var sb = new StringBuilder(1024); ((IShellLinkW)o).GetArguments(sb, sb.Capacity); fora.Add(sb.ToString()); } catch { } } // o que a pessoa tirou da lista não pode voltar na mesma hora
            jogos = jogos.Where(j => !fora.Contains(j.Pedido)).ToList();
            if (jogos.Count > 0) try { lista.AppendCategory(titulo, Juntar(jogos)); } catch { tarefas = jogos.Append(new Linha("", "")).Concat(tarefas).ToList(); } // histórico desligado no Windows: vão junto com as tarefas
            lista.AddUserTasks(Juntar(tarefas)); lista.CommitList(); ultima = agora; Dados.Log("barra de tarefas: " + jogos.Count + " jogos e " + tarefas.Count(t => t.Nome != "") + " opções");
            var uso = jogos.Select(j => j.Icone).ToHashSet(StringComparer.OrdinalIgnoreCase); if (Directory.Exists(Icones)) foreach (var f in Directory.GetFiles(Icones, "*.ico")) if (!uso.Contains(f)) try { File.Delete(f); } catch { } // ícones que o próprio Covil fez
        }
        catch (Exception e) { ultima = agora; Dados.Log("barra de tarefas: " + e.Message); }
    }
    static IObjectArray Juntar(List<Linha> l) { var c = (IObjectCollection)new EnumerableObjectCollection(); foreach (var x in l) c.AddObject(Atalho(x)); return (IObjectArray)c; }
    static object Atalho(Linha x)
    {
        var s = (IShellLinkW)new ShellLink(); var p = (IPropertyStore)s;
        if (x.Nome == "") { var k = new Chave { G = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), N = 6 }; var v = new Valor { Tipo = 11, P = (IntPtr)0xFFFF }; p.SetValue(ref k, ref v); p.Commit(); return s; }
        string exe = Path.Combine(Dados.Programa, "Covil.exe"); s.SetPath(exe); s.SetArguments(x.Pedido); s.SetIconLocation(x.Icone != "" && File.Exists(x.Icone) ? x.Icone : exe, 0);
        var t = new Chave { G = new Guid("F29F85E0-4FF9-1068-AB91-08002B27B3D9"), N = 2 }; var n = new Valor { Tipo = 31, P = Marshal.StringToCoTaskMemUni(x.Nome) }; try { p.SetValue(ref t, ref n); p.Commit(); } finally { Marshal.FreeCoTaskMem(n.P); } return s;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)] struct Chave { public Guid G; public uint N; }
    [StructLayout(LayoutKind.Sequential)] struct Valor { public ushort Tipo, A, B, C; public IntPtr P, Q; }
    [ComImport, Guid("77f10cf0-3db5-4966-b520-b7c54fd35ed6")] class DestinationList { }
    [ComImport, Guid("2d3468c1-36a7-43b6-ac24-d3f02fd9607a")] class EnumerableObjectCollection { }
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, Guid("6332debf-87b5-4670-90c0-5e57b408a49e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICustomDestinationList
    {
        void SetAppID([MarshalAs(UnmanagedType.LPWStr)] string id); void BeginList(out uint vagas, ref Guid i, [MarshalAs(UnmanagedType.Interface)] out object tirados); void AppendCategory([MarshalAs(UnmanagedType.LPWStr)] string nome, IObjectArray l); void AppendKnownCategory(int c);
        void AddUserTasks(IObjectArray l); void CommitList(); void GetRemovedDestinations(ref Guid i, [MarshalAs(UnmanagedType.Interface)] out object l); void DeleteList([MarshalAs(UnmanagedType.LPWStr)] string id); void AbortList();
    }
    [ComImport, Guid("92CA9DCD-5622-4bba-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IObjectArray { void GetCount(out uint n); void GetAt(uint i, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out object o); }
    [ComImport, Guid("5632b1a4-e38a-400a-928a-d4cd63230295"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IObjectCollection { void GetCount(out uint n); void GetAt(uint i, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out object o); void AddObject([MarshalAs(UnmanagedType.Interface)] object o); void AddFromArray(IObjectArray l); void RemoveObjectAt(uint i); void Clear(); }
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr d, uint o); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short h); void SetHotkey(short h); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore { void GetCount(out uint n); void GetAt(uint i, out Chave k); void GetValue(ref Chave k, out Valor v); void SetValue(ref Chave k, ref Valor v); void Commit(); }
}
