using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class WindowContext {
    internal sealed class Target {
        internal IntPtr Handle;
        internal uint Process;
        internal string Title;
        public override string ToString() { return Title; }
    }
    private delegate bool Visitor(IntPtr h, IntPtr data);
    [DllImport("user32")] static extern bool EnumWindows(Visitor visit, IntPtr data);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder text, int size);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out Rect rect);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    internal static List<Target> List(IntPtr self) {
        var result = new List<Target>();
        EnumWindows(delegate(IntPtr h, IntPtr unused) {
            var title = new StringBuilder(512);
            if (h != self && IsWindowVisible(h) && GetWindowText(h,title,title.Capacity)>0) {
                uint pid; GetWindowThreadProcessId(h,out pid);
                result.Add(new Target { Handle=h, Process=pid, Title=title.ToString() });
            }
            return true;
        },IntPtr.Zero);
        return result;
    }
    internal static byte[] Freeze(Target target) {
        Rect r; uint pid;
        GetWindowThreadProcessId(target.Handle,out pid);
        if(pid!=target.Process || IsIconic(target.Handle) || !GetWindowRect(target.Handle,out r))
            throw new InvalidOperationException("Restaure ou selecione novamente a janela de estudo.");
        int w=r.Right-r.Left, h=r.Bottom-r.Top;
        if(w<1 || h<1 || (long)w*h>32000000) throw new InvalidOperationException("Tamanho de janela incompatível.");
        using(var bitmap=new Bitmap(w,h)) {
            using(var g=Graphics.FromImage(bitmap)) {
                var dc=g.GetHdc();
                try { if(!PrintWindow(target.Handle,dc,2)) throw new InvalidOperationException("A janela recusou a captura."); }
                finally { g.ReleaseHdc(dc); }
            }
            double scale=Math.Min(1,1920.0/Math.Max(w,h));
            using(var small=new Bitmap(bitmap,Math.Max(1,(int)(w*scale)),Math.Max(1,(int)(h*scale))))
            using(var stream=new MemoryStream()) { small.Save(stream,ImageFormat.Png); return stream.ToArray(); }
        }
    }
}
