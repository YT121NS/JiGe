using System;using System.Runtime.InteropServices;using System.Diagnostics;
class Launch {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct SI {public int cb;public string reserved,desktop,title;public int x,y,xSize,ySize,xCount,yCount,fill,flags;public short show,reserved2;public IntPtr lpReserved2,hStdInput,hStdOutput,hStdError;}
 [StructLayout(LayoutKind.Sequential)]struct PI {public IntPtr process,thread;public uint processId,threadId;}
 [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateDesktop(string n,IntPtr d,IntPtr m,uint f,uint a,IntPtr s);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool CreateProcess(string app,System.Text.StringBuilder cmd,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string cwd,ref SI si,out PI pi);
 [DllImport("kernel32.dll")]static extern uint WaitForSingleObject(IntPtr p,uint ms);
 [DllImport("kernel32.dll")]static extern bool GetExitCodeProcess(IntPtr p,out int code);
 [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
 [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr h);
 static int Main(string[] a){string n="JiGeCornerProof-"+Process.GetCurrentProcess().Id;var d=CreateDesktop(n,IntPtr.Zero,IntPtr.Zero,0,0x1ff,IntPtr.Zero);if(d==IntPtr.Zero){Console.WriteLine("CreateDesktop failed "+Marshal.GetLastWin32Error());return 1;}
 try{var si=new SI{cb=Marshal.SizeOf(typeof(SI)),desktop="WinSta0\\"+n};PI pi;var cmd=new System.Text.StringBuilder("\""+a[0]+"\" \""+a[1]+"\"");cmd.Append(" "+a[2]);if(!CreateProcess(a[0],cmd,IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,System.IO.Path.GetDirectoryName(a[0]),ref si,out pi)){Console.WriteLine("CreateProcess failed "+Marshal.GetLastWin32Error());return 2;}
 try{if(WaitForSingleObject(pi.process,60000)!=0){Console.WriteLine("private test timeout");return 3;}int exit;GetExitCodeProcess(pi.process,out exit);Console.WriteLine("private test exit "+exit);return exit;}finally{CloseHandle(pi.thread);CloseHandle(pi.process);}
 }finally{CloseDesktop(d);}}
}