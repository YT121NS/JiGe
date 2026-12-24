using System;
using System.IO;

namespace JiGe {
    // Original D "沉阶", exact waveform authorized in the independent audition.
    // All three low levels share this signal; other levels produce silence.
    internal static class LowBatteryNoticeSound {
        const int Rate=24000;
        static readonly double[] Hz={446,342,246},Start={0,.214,.425},Duration={.198,.198,.470},Strength={1,.79,.50};
        static double Smooth(double f){f=Math.Max(0,Math.Min(1,f));return f*f*(3-2*f);}
        static double Note(int index,double age){
            double n=Duration[index];if(age<=0||age>=n)return 0;
            double f=Hz[index],glide=index==2?.105:.036;
            double phase=2*Math.PI*f*(age-glide*age*age/(2*n));
            double attack=.012,release=index==2?.185:.065;
            double e=Smooth(age/attack)*Smooth((n-age)/release)*Math.Exp(-(index==2?3.3:7.5)*age);
            double body=Math.Sin(phase)+.18*Math.Sin(2.016*phase)*Math.Exp(-17*age)+
                .037*Math.Sin(3.03*phase)*Math.Exp(-28*age)+.07*Math.Sin(.501*phase)*Math.Exp(-17*age);
            double thud=.10*Math.Sin(2*Math.PI*(f*.78)*(age-.5*age*age/n))*Math.Exp(-31*age);
            return Strength[index]*e*(body+thud);
        }
        static double[] Generate(int volume){
            double length=.018+Start[2]+Duration[2]+.037;
            var samples=new double[(int)Math.Ceiling(length*Rate)];double peak=0;
            for(int i=0;i<samples.Length;i++){
                double t=i/(double)Rate-.018,x=0;
                for(int k=0;k<3;k++)x+=Note(k,t-Start[k]);
                samples[i]=x;peak=Math.Max(peak,Math.Abs(x));
            }
            double norm=(peak>0?.34/peak:0)*Math.Pow(Math.Max(0,Math.Min(100,volume))/100.0,1.25);
            for(int i=0;i<samples.Length;i++)samples[i]*=norm;
            return samples;
        }
        internal static MemoryStream CreateWave(int volume,int level){
            var samples=level>=1&&level<=3?Generate(volume):new double[Rate/20];
            var stream=new MemoryStream(44+samples.Length*2);
            using(var w=new BinaryWriter(stream,System.Text.Encoding.ASCII,true)){
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+samples.Length*2);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);w.Write((short)1);
                w.Write(Rate);w.Write(Rate*2);w.Write((short)2);w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(samples.Length*2);
                foreach(var x in samples)w.Write((short)Math.Round(Math.Max(-1,Math.Min(1,x))*32767));
            }stream.Position=0;return stream;
        }
    }
}
