#if JIGE_CANDIDATE_BUILD
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
namespace JiGe {
 // Only the explicitly isolated candidate entry point can create this fixture.
 internal sealed class UpdatePopupFixture:IReleaseTransport {
    readonly byte[] bytes=new byte[256*1024];
    public string Metadata(Uri u){throw new NotSupportedException();}
    public void Download(Uri u,Stream destination,long limit){for(int i=0;i<bytes.Length;i+=4096){destination.Write(bytes,i,4096);Thread.Sleep(18);}}
    internal static ReleaseUpdatePopup Create(){var fixture=new UpdatePopupFixture();var v=new Version(1,0,4);string digest;using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(fixture.bytes)).Replace("-","");
     var release=new UpdateRelease{Version=v,Name="JiGe-1.0.4-Setup-x64.exe",Asset=new Uri("https://github.com/YT121NS/JiGe/releases/download/v1.0.4/JiGe-1.0.4-Setup-x64.exe"),Digest=digest,Size=fixture.bytes.Length,Notes=ReleaseNotes.Parse(Encoding.UTF8.GetBytes("version=1.0.4\n示例：修复组件显示及交互。\n示例：优化迷你面板响应速度。\n此内容仅用于模拟更新界面，不代表实际发布内容。"),v)};
     return new ReleaseUpdatePopup(release,Program.Version,new ReleaseUpdater(ReleaseUpdater.ReleaseRepository,Program.Version,fixture),false,true,()=>true,()=>false,file=>{});}
 }
}
#endif
