# 프로그램을 눈에 보이지 않는 별도의 바탕화면에서 실행한다. 작업 중인 화면에 창이 뜨거나 포커스를 빼앗지 않는다.
Add-Type -TypeDefinition @'
using System; using System.ComponentModel; using System.Runtime.InteropServices; using System.Text;
public static class HiddenRun {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct SI { public int cb; public string r1, desktop, title; public int x,y,xs,ys,xc,yc,fill,flags; public short show, r2; public IntPtr r3,i,o,e; }
  [StructLayout(LayoutKind.Sequential)] struct PI { public IntPtr proc, thread; public int pid, tid; }
  [DllImport("user32.dll", SetLastError=true, CharSet=CharSet.Unicode)] static extern IntPtr CreateDesktopW(string n, IntPtr d, IntPtr m, int f, uint access, IntPtr sa);
  [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
  [DllImport("kernel32.dll", SetLastError=true, CharSet=CharSet.Unicode)] static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr a, IntPtr b, bool inh, int flags, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, int ms);
  [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint c);
  [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int c);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  /// 끝날 때까지 기다려 종료 코드를 돌려준다. 시간 초과면 멈추고 -999.
  public static int Run(string exe, string args, int ms) {
    IntPtr d = CreateDesktopW("BusSimTest", IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
    if (d == IntPtr.Zero) throw new Win32Exception();
    try {
      var si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = "WinSta0\\BusSimTest"; PI pi;
      if (!CreateProcessW(exe, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, System.IO.Path.GetDirectoryName(exe), ref si, out pi)) throw new Win32Exception();
      int code = -999;
      if (WaitForSingleObject(pi.proc, ms) == 0) GetExitCodeProcess(pi.proc, out code); else TerminateProcess(pi.proc, 1);
      CloseHandle(pi.proc); CloseHandle(pi.thread); return code;
    } finally { CloseDesktop(d); }
  }
}
'@
