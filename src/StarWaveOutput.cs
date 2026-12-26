using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
namespace JiGe {
 // The visual timeline follows the position reported by the Windows output device,
 // not the time at which a queued SoundPlayer operation returned.
 internal sealed class StarWaveOutput:IDisposable {
  [StructLayout(LayoutKind.Sequential,Pack=2)]struct Format{internal ushort tag,channels;internal uint hz,bytesPerSec;internal ushort align,bits,extra;}
  [StructLayout(LayoutKind.Sequential)]struct Header{internal IntPtr data;internal uint length,recorded;internal UIntPtr user;internal uint flags,loops;internal IntPtr next;internal UIntPtr reserved;}
  [StructLayout(LayoutKind.Sequential)]struct Time{internal uint type,value,extra;}
  [DllImport("winmm.dll")]static extern uint waveOutOpen(out IntPtr h,uint id,ref Format f,IntPtr cb,IntPtr instance,uint flags);
  [DllImport("winmm.dll")]static extern uint waveOutPrepareHeader(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")]static extern uint waveOutWrite(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")]static extern uint waveOutGetPosition(IntPtr h,ref Time t,uint size);
  [DllImport("winmm.dll")]static extern uint waveOutReset(IntPtr h);
  [DllImport("winmm.dll")]static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr p,uint size);
  [DllImport("winmm.dll")]static extern uint waveOutClose(IntPtr h);
  static readonly uint headerSize=(uint)Marshal.SizeOf(typeof(Header));
  readonly Stopwatch watch=new Stopwatch();IntPtr device,head,bytes;bool prepared;double duration,last,finishedAt=-1,observedAt;internal bool DriverClockObserved{get;private set;} internal bool Playing{get{return ElapsedMilliseconds<duration;}}
  internal static byte[] ReadPcm(string path){using(var r=new BinaryReader(File.OpenRead(path))){if(r.ReadUInt32()!=0x46464952)throw new InvalidDataException();r.ReadUInt32();if(r.ReadUInt32()!=0x45564157)throw new InvalidDataException();bool format=false;while(r.BaseStream.Position+8<=r.BaseStream.Length){uint id=r.ReadUInt32();int n=r.ReadInt32();if(n<0||r.BaseStream.Position+n>r.BaseStream.Length)throw new InvalidDataException();long end=r.BaseStream.Position+n;if(id==0x20746d66){if(n<16||r.ReadUInt16()!=1||r.ReadUInt16()!=1||r.ReadUInt32()!=48000||r.ReadUInt32()!=96000||r.ReadUInt16()!=2||r.ReadUInt16()!=16)throw new InvalidDataException();format=true;}else if(id==0x61746164){if(!format||n<=0||n%2!=0||n>1024*1024)throw new InvalidDataException();return r.ReadBytes(n);}r.BaseStream.Position=Math.Min(r.BaseStream.Length,end+(n&1));}throw new InvalidDataException();}}
  internal StarWaveOutput(byte[] pcm){duration=pcm.Length/96.0;try{var f=new Format{tag=1,channels=1,hz=48000,bytesPerSec=96000,align=2,bits=16};Check(waveOutOpen(out device,0xffffffff,ref f,IntPtr.Zero,IntPtr.Zero,0));bytes=Marshal.AllocHGlobal(pcm.Length);Marshal.Copy(pcm,0,bytes,pcm.Length);head=Marshal.AllocHGlobal((int)headerSize);Marshal.StructureToPtr(new Header{data=bytes,length=(uint)pcm.Length},head,false);Check(waveOutPrepareHeader(device,head,headerSize));prepared=true;Check(waveOutWrite(device,head,headerSize));watch.Start();}catch{Dispose();throw;}}
  static void Check(uint value){if(value!=0)throw new InvalidOperationException("waveOut: "+value);}
  internal double ElapsedMilliseconds{get{double wall=watch.Elapsed.TotalMilliseconds;if(device==IntPtr.Zero)return wall;if(finishedAt>=0)return duration+Math.Max(0,wall-finishedAt);var t=new Time{type=2};uint rc=waveOutGetPosition(device,ref t,(uint)Marshal.SizeOf(typeof(Time)));double p=t.type==2?t.value/48.0:t.type==4?t.value/96.0:t.type==1?(double)t.value:-1d;bool done=(((Header)Marshal.PtrToStructure(head,typeof(Header))).flags&1)!=0;if(done||wall>duration+2000){finishedAt=wall;return duration;}if(rc==0&&p>=0){DriverClockObserved=true;if(p>last){last=p;observedAt=wall;}if(wall-observedAt<1200)return Math.Min(duration-.01,last);}return Math.Min(duration-.01,Math.Max(last,wall-100));}}
  public void Dispose(){if(device!=IntPtr.Zero){waveOutReset(device);if(prepared&&waveOutUnprepareHeader(device,head,headerSize)!=0)return;prepared=false;if(waveOutClose(device)!=0)return;device=IntPtr.Zero;}if(head!=IntPtr.Zero){Marshal.FreeHGlobal(head);head=IntPtr.Zero;}if(bytes!=IntPtr.Zero){Marshal.FreeHGlobal(bytes);bytes=IntPtr.Zero;}}
 }
}