// Stand-in for a Roblox window that draws with Direct3D 11 (flip model), like a real game. Colour moves round the wheel every 3.3 s.
using System; using System.Diagnostics; using System.Drawing; using System.Runtime.InteropServices; using System.Threading; using System.Windows.Forms;
class S : Form {
  [StructLayout(LayoutKind.Sequential)] struct SCD { public int W,H,RN,RD,Fmt,Scan,Scaling,SC,SQ,Usage,Bufs; public IntPtr Hwnd; public int Windowed,Swap,Flags; }
  [DllImport("d3d11.dll")] static extern int D3D11CreateDeviceAndSwapChain(IntPtr ad,int type,IntPtr sw,int flags,IntPtr fl,int nfl,int sdk,ref SCD d,out IntPtr sc,out IntPtr dev,IntPtr gotfl,out IntPtr ctx);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int PresentD(IntPtr t,int sync,int fl);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int GetBufD(IntPtr t,int i,ref Guid g,out IntPtr p);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int RtvD(IntPtr t,IntPtr res,IntPtr desc,out IntPtr p);
  [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate void ClearD(IntPtr t,IntPtr rtv,float[] c);
  static T VT<T>(IntPtr o,int i){ return (T)(object)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o),i*IntPtr.Size),typeof(T)); }
  IntPtr hwnd;
  S() { Text = "Stand-in game"; Size = new Size(816, 638); MinimumSize = Size; SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true); }
  protected override void OnShown(EventArgs e) { base.OnShown(e); hwnd = Handle; new Thread(Render) { IsBackground = true }.Start(); }
  void Render() {
    var d = new SCD { W = 800, H = 600, Fmt = 87, SC = 1, Usage = 0x20, Bufs = 2, Hwnd = hwnd, Windowed = 1, Swap = 4 }; IntPtr sc, dev, ctx, tex, rtv;
    if (D3D11CreateDeviceAndSwapChain(IntPtr.Zero,1,IntPtr.Zero,0x20,IntPtr.Zero,0,7,ref d,out sc,out dev,IntPtr.Zero,out ctx) < 0) Environment.Exit(9);
    var g = new Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c"); VT<GetBufD>(sc,9)(sc,0,ref g,out tex); VT<RtvD>(dev,9)(dev,tex,IntPtr.Zero,out rtv);
    var present = VT<PresentD>(sc,8); var clear = VT<ClearD>(ctx,50); var w = Stopwatch.StartNew();
    while (true) {
      double h = w.ElapsedMilliseconds % 3300 / 550.0; Func<double, float> k = o => (float)Math.Max(0, Math.Min(1, Math.Abs((h + o) % 6 - 3) - 1));
      clear(ctx, rtv, new[] { k(0), k(4), k(2), 1f }); present(sc, 0, 0); Thread.Sleep(16);
    } }
  [STAThread] static void Main(string[] a) { if (a.Length > 0 && a[0] == "hidden") { Application.Run(new ApplicationContext()); return; } Application.Run(new S()); } }
