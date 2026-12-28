using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;

namespace JiGe {
    internal sealed class WidgetSettings {
        static readonly string FilePath=Path.Combine(ApplicationPaths.DataDirectory,"widget.ini");
        internal Point? Position;
        internal const int DefaultScale=80, DefaultOpacity=100;
        internal int Scale=DefaultScale, Opacity=DefaultOpacity, Anchor=2;
        internal bool Locked, KeyboardFirst;

        // New-install default is 80% independent of display resolution; saved explicit values remain untouched.
        internal static int DefaultScaleForPixels(int width,int height) {
            return DefaultScale;
        }
        internal static int PrimaryDefaultScale() {
            return DefaultScale;
        }
        internal static WidgetSettings Load() {
            return Load(FilePath,PrimaryDefaultScale());
        }
        internal static WidgetSettings Load(string file,int defaultScale) {
            var settings=new WidgetSettings{Scale=defaultScale};
            try {
                var values=new Dictionary<string,int>();
                foreach (var line in File.ReadAllLines(file)) {
                    var pair=line.Split('=');
                    int value;
                    if (pair.Length==2 && Int32.TryParse(pair[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out value))
                        values[pair[0]]=value;
                }
                int x,y,scale,opacity,locked,order,anchor;
                if (values.TryGetValue("x",out x) && values.TryGetValue("y",out y) &&
                    Math.Abs((long)x)<100000 && Math.Abs((long)y)<100000) settings.Position=new Point(x,y);
                if (values.TryGetValue("scale",out scale) && scale>=50 && scale<=200) settings.Scale=scale;
                if (values.TryGetValue("opacity",out opacity) && opacity>=45 && opacity<=100) settings.Opacity=opacity;
                if (values.TryGetValue("anchor",out anchor) && anchor>=0 && anchor<=2) settings.Anchor=anchor;
                if (values.TryGetValue("locked",out locked)) settings.Locked=locked==1;
                if (values.TryGetValue("keyboardFirst",out order)) settings.KeyboardFirst=order==1;
            } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        internal void Save() {
            if (!Position.HasValue) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                string[] lines={
                    "x="+Position.Value.X, "y="+Position.Value.Y, "anchor="+Anchor, "scale="+Scale, "opacity="+Opacity,
                    "locked="+(Locked?1:0), "keyboardFirst="+(KeyboardFirst?1:0)
                };
                string temp=FilePath+".tmp";
                File.WriteAllLines(temp,lines);
                if (File.Exists(FilePath)) File.Replace(temp,FilePath,null);
                else File.Move(temp,FilePath);
            } catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
