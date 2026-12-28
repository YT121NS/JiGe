// Private only: developer-pinned, data-only resource candidate.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
namespace JiGe {
 internal static class GardenResources {
  const int MaxPackage=16*1024*1024,MaxEntry=2*1024*1024;
  const string ExpectedDigest="2044c8a00318ae30472b2e1db01e93cf182a5d6fc48788e3a2bf14812e08bdad";
  internal static readonly string[] Names={"garden-audio.png","garden-character.png","garden-controller.png","garden-cover.png","garden-keyboard.png","garden-main.png","garden-mouse.png","garden-peek-head.png","garden-peek-paws.png","layer-01-sky.png","layer-02-kitty.png","layer-03-rainbow.png","layer-04-small-cloud.png","layer-05-east-cloud.png","layer-06-gold.png","layer-07-white.png","layer-08-gold.png","layer-09-gold.png","layer-10-white.png","layer-11-meadow.png","theme.ini"};
  sealed class PngSpec {
   internal readonly int W,H;internal readonly string Digest;
   internal PngSpec(int w,int h,string digest){W=w;H=h;Digest=digest;}
  }
  static readonly Dictionary<string,PngSpec> Pngs=new Dictionary<string,PngSpec>(StringComparer.Ordinal){
   {"garden-audio.png",new PngSpec(342,493,"659932d4a796b704aacee34b391d82ad37db9fdad93e8740465252728e93c51f")},
   {"garden-character.png",new PngSpec(402,344,"4bc52b6680121e4de70bf3355eec810ab7349a7e9fca6004ecd4e0fe4e286157")},
   {"garden-controller.png",new PngSpec(342,270,"98639d630f6c12d69b2894b4393b958a6d420e3cf92a432f519bd24d795f87ce")},
   {"garden-cover.png",new PngSpec(835,502,"0b30b4780aa43003a14402bb637f99b4d22d5b271969b5a108add7ed2bad8d16")},
   {"garden-keyboard.png",new PngSpec(342,270,"98639d630f6c12d69b2894b4393b958a6d420e3cf92a432f519bd24d795f87ce")},
   {"garden-main.png",new PngSpec(1536,1024,"7b05ce1288ad767a474369aee41054e8e5b789f53a4b4edcfe90ad3144c94263")},
   {"garden-mouse.png",new PngSpec(342,353,"762b91b914ab38c42bec490d4fba27d36416ac29615fcbb0a4374d6ac09a95d8")},
   {"garden-peek-head.png",new PngSpec(393,226,"6ed0f8c84779bdfb45a2d2c242a8036d169fe0f9047a241ecbee5a82e53fbb56")},
   {"garden-peek-paws.png",new PngSpec(393,288,"c307662a1d65b7178d9f8965e761bc40aeac67b35f206c61d9a89d3dff96a894")},
   {"layer-01-sky.png",new PngSpec(1536,1024,"8163d05b5e26ad39dbb47ebc7229da5b112aed5e380b06be12891a58d32e20ba")},
   {"layer-02-kitty.png",new PngSpec(402,344,"4bc52b6680121e4de70bf3355eec810ab7349a7e9fca6004ecd4e0fe4e286157")},
   {"layer-03-rainbow.png",new PngSpec(400,225,"28126db140c6dba02f26774245e9f4d8eaf80c6e45e7caea9c3520fe8fae862b")},
   {"layer-04-small-cloud.png",new PngSpec(232,160,"66052e5c085173e9b7e922dd22ed6247d3bfa7b4cd34bd077c9799703841414b")},
   {"layer-05-east-cloud.png",new PngSpec(216,156,"749ba634efe6c4b0f79aca4c3cd67e871ad3370677b4965e26a618cf85e6a293")},
   {"layer-06-gold.png",new PngSpec(92,97,"4f84ed13555448409591539d8f651c702084d2b77dadd066301e885443ce3815")},
   {"layer-07-white.png",new PngSpec(82,87,"56ab44f0e81c96d0b68f814ec8fe87e7df6c4e5c8717758293c836cfedf3b8ac")},
   {"layer-08-gold.png",new PngSpec(100,110,"e0455cceb2dad8d65990fee2c01e321466ad89b3b3493770872a6ce53ac714dd")},
   {"layer-09-gold.png",new PngSpec(75,90,"e14f162a86e3e9f202d5bbd24311168197a8c44c494a32a21726a8e7d4a25528")},
   {"layer-10-white.png",new PngSpec(90,110,"b1f26460ba3ea2b3e49fd51d161ddfee4be853f18a160aef6512451ee040ed69")},
   {"layer-11-meadow.png",new PngSpec(1536,358,"83a4991a7a087b6827a309873d95a00a47dfd547608215a529d5a288851e1992")},
  };
  static void Check(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
  internal static string Digest(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  static int UInt32BE(byte[] data,int offset){return (data[offset]<<24)|(data[offset+1]<<16)|(data[offset+2]<<8)|data[offset+3];}
  static bool PngHeader(byte[] raw,PngSpec spec){
    return raw.Length>=33 && raw[0]==137 && raw[1]==80 && raw[2]==78 && raw[3]==71 &&
      raw[4]==13 && raw[5]==10 && raw[6]==26 && raw[7]==10 &&
      UInt32BE(raw,8)==13 && raw[12]==73 && raw[13]==72 && raw[14]==68 && raw[15]==82 &&
      UInt32BE(raw,16)==spec.W && UInt32BE(raw,20)==spec.H;
  }
  internal const string ThemeId="private.kitty-garden";
  internal static readonly string IniDigest="6140a4313041be378c1ac7b8ba0418982ff7d5c59c0b9b25711d2f77589c8c78";
  // Only previously verified immutable bytes are reused. No new disk bytes are ever
  // passed to GDI+ without the pinned digest. Weak storage does not retain inactive skins.
  static readonly object CacheGate=new object();
  static WeakReference saved;static string savedPath;static long savedLength;static DateTime savedTime;
  internal static Dictionary<string,byte[]> ReadStored(string file){
    lock(CacheGate){
      LocalThemes.Regular(file);var info=new FileInfo(file);
      var cached=saved==null?null:saved.Target as Dictionary<string,byte[]>;
      if(cached!=null&&savedPath==file&&savedLength==info.Length&&savedTime==info.LastWriteTimeUtc)return cached;
      using(var stream=File.OpenRead(file)){var result=Read(stream);saved=new WeakReference(result);savedPath=file;savedLength=info.Length;savedTime=info.LastWriteTimeUtc;return result;}
    }
  }
  // Never accept a hash supplied by the incoming archive/manifest.
  internal static Dictionary<string,byte[]> Read(Stream source){
    Check(source!=null&&source.CanRead&&source.CanSeek,"主题包流不可读");
    long length=source.Length; Check(length>0&&length<=MaxPackage,"主题包大小异常");
    source.Position=0;var snapshot=new byte[(int)length];
    int off=0;while(off<snapshot.Length){int n=source.Read(snapshot,off,snapshot.Length-off);Check(n>0,"主题包截断");off+=n;}
    Check(source.ReadByte()==-1&&Digest(snapshot)==ExpectedDigest,"主题包不是受信版本");
    var result=new Dictionary<string,byte[]>(StringComparer.Ordinal);
    using(var ms=new MemoryStream(snapshot,false))using(var zip=new ZipArchive(ms,ZipArchiveMode.Read)){
      Check(zip.Entries.Count==Names.Length,"资源数目不符");
      foreach(var entry in zip.Entries){
        Check(Array.IndexOf(Names,entry.FullName)>=0&&!result.ContainsKey(entry.FullName),"主题包路径或重复项无效");
        Check(entry.Length>0&&entry.Length<=MaxEntry,"资源大小无效");
        using(var stream=entry.Open())using(var br=new BinaryReader(stream)){
          var raw=br.ReadBytes((int)entry.Length);
          Check(raw.Length==entry.Length&&stream.ReadByte()==-1,"主题资源长度不符");
          PngSpec spec;if(Pngs.TryGetValue(entry.FullName,out spec)){
            Check(PngHeader(raw,spec)&&Digest(raw)==spec.Digest,"PNG资源格式、尺寸或摘要不匹配");
          }
          result.Add(entry.FullName,raw);
        }
      }
    }
    Check(result.Count==Names.Length,"资源缺失");return result;
  }
 }
}
