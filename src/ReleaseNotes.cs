using System;
using System.IO;
using System.Text;
using System.Threading;
namespace JiGe {
 internal static class ReleaseNotes {
    internal const string Missing="暂未取得此版本的更新详情，可打开官方发布页查看。";
    internal static string Normalize(string value){if(String.IsNullOrWhiteSpace(value))return null;var s=new StringBuilder();foreach(char c in value){if(c=='\n'||c=='\t'||!Char.IsControl(c))s.Append(c);if(s.Length>=8000)break;}return s.ToString().Trim();}
    internal static string Parse(byte[] data,Version version){if(data==null||data.Length==0||data.Length>16384)return null;try{string s=new UTF8Encoding(false,true).GetString(data).TrimStart('\uFEFF').Replace("\r\n","\n");int lf=s.IndexOf('\n');if(lf<0||s.Substring(0,lf)!="version="+version.ToString())return null;return Normalize(s.Substring(lf+1));}catch(DecoderFallbackException){return null;}}
 }
 internal sealed class UpdateProgressStream:Stream {
    readonly Stream inner;readonly IProgress<long> progress;readonly CancellationToken token;long written;
    internal UpdateProgressStream(Stream output,IProgress<long> p,CancellationToken t){inner=output;progress=p;token=t;}
    public override bool CanRead{get{return false;}}public override bool CanSeek{get{return false;}}public override bool CanWrite{get{return true;}}public override long Length{get{return written;}}public override long Position{get{return written;}set{throw new NotSupportedException();}}
    public override void Flush(){inner.Flush();}public override int Read(byte[] b,int o,int n){throw new NotSupportedException();}public override long Seek(long o,SeekOrigin s){throw new NotSupportedException();}public override void SetLength(long n){throw new NotSupportedException();}
    public override void Write(byte[] b,int o,int n){token.ThrowIfCancellationRequested();inner.Write(b,o,n);written+=n;if(progress!=null)progress.Report(written);}
 }
}