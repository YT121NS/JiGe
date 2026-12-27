using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace JiGe {
    internal sealed class HistoryPlotWindow {
        internal readonly DateTime Start,End;
        internal readonly bool Focused;
        internal HistoryPlotWindow(DateTime start,DateTime end,bool focused) {Start=start;End=end;Focused=focused;}
        internal double Ratio(DateTime utc) {return Math.Max(0,Math.Min(1,(utc-Start).TotalSeconds/Math.Max(1,(End-Start).TotalSeconds)));}
        internal DateTime At(double ratio) {return Start.AddTicks((long)((End-Start).Ticks*Math.Max(0,Math.Min(1,ratio))));}
    }
    internal static class HistoryPlot {
        // Filtering, stored samples, gap flags and statistics are not changed.
        // The viewport simply uses the actual observed time span when a broad
        // range otherwise collapses recent records to a few pixels.
        internal static HistoryPlotWindow Window(IEnumerable<UiBatterySample> samples,DateTime start,DateTime end,bool full=false) {
            if(end<=start)end=start.AddSeconds(1);
            var times=samples.Select(s=>s.TimeUtc).ToArray();
            if(full||times.Length==0)return new HistoryPlotWindow(start,end,false);
            var first=times.Min();var last=times.Max();
            double duration=Math.Max(1,(end-start).TotalSeconds),span=Math.Max(0,(last-first).TotalSeconds);
            if(span>=duration*.35 || duration<=600)return new HistoryPlotWindow(start,end,false);
            double padding=Math.Max(60,span*.08);
            if(span+padding*2<600)padding=(600-span)/2;
            DateTime focusStart=first.AddSeconds(-padding),focusEnd=last.AddSeconds(padding);
            if(focusStart<start)focusStart=start;
            if(focusEnd>end)focusEnd=end;
            if(focusEnd<=focusStart)return new HistoryPlotWindow(start,end,false);
            return new HistoryPlotWindow(focusStart,focusEnd,true);
        }
        // Decimate each confirmed continuous run separately. Crossing a gap
        // during global downsampling previously dropped both visible line
        // sections, giving a misleading dots-only chart on long periods.
        internal static UiBatterySample[][] Runs(IEnumerable<UiBatterySample> samples,int maxPoints=1200) {
            var source=samples.OrderBy(s=>s.TimeUtc).ToArray();
            var segments=new List<Tuple<int,int>>();
            for(int i=0;i<source.Length;) {
                int first=i++;
                while(i<source.Length && !source[i].GapBefore &&
                    source[i].DeviceKey==source[i-1].DeviceKey &&
                    source[i].TimeUtc>source[i-1].TimeUtc &&
                    source[i].TimeUtc-source[i-1].TimeUtc<=TimeSpan.FromMinutes(8))i++;
                segments.Add(Tuple.Create(first,i-first));
            }
            // At most 600 representative disconnected runs, evenly spread
            // across the range. Never bridge the intervening missing periods.
            if(segments.Count>600)segments=Enumerable.Range(0,600)
                .Select(i=>segments[(int)((long)i*(segments.Count-1)/599)]).ToList();
            var count=Math.Max(1,segments.Sum(x=>x.Item2));
            return segments.Select(segment=>{
                var run=new UiBatterySample[segment.Item2];Array.Copy(source,segment.Item1,run,0,run.Length);
                int budget=Math.Max(4,(int)Math.Ceiling((double)maxPoints*run.Length/count));
                return run.Length<=budget?run:BatteryHistory.ChartPoints(run,budget).ToArray();
            }).ToArray();
        }
        static readonly long BucketTicks=TimeSpan.FromMinutes(10).Ticks;
        static readonly TimeSpan RawGap=TimeSpan.FromMinutes(8);
        static bool SamePlotState(UiBatterySample a,UiBatterySample b) {
            return a.Charging==b.Charging&&a.Full==b.Full&&ColorFor(a)==ColorFor(b);
        }
        // Partition raw observations before aggregation; the 8-minute limit
        // applies to raw acquisitions, not to spacing of aggregated points.
        // Keep actual bucket-last readings, endpoints, and both sides of state
        // changes. No synthetic observations and no connections across gaps.
        internal static UiBatterySample[][] TenMinuteRuns(IEnumerable<UiBatterySample> samples) {
            var result=new List<UiBatterySample[]>();
            foreach(var device in samples.Where(s=>s!=null&&s.Percent>=0&&s.Percent<=100).GroupBy(s=>s.DeviceKey)) {
                var source=device.OrderBy(s=>s.TimeUtc).ToArray();
                for(int i=0;i<source.Length;) {
                    int first=i++;
                    while(i<source.Length&&!source[i].GapBefore&&source[i].TimeUtc>source[i-1].TimeUtc&&
                          source[i].TimeUtc-source[i-1].TimeUtc<=RawGap)i++;
                    int end=i;
                    var selected=new List<UiBatterySample>();
                    for(int j=first;j<end;j++) {
                        bool endpoint=j==first||j==end-1;
                        bool bucketEnd=j==end-1||source[j].TimeUtc.Ticks/BucketTicks!=source[j+1].TimeUtc.Ticks/BucketTicks;
                        bool stateChange=(j>first&&!SamePlotState(source[j-1],source[j]))||
                            (j+1<end&&!SamePlotState(source[j],source[j+1]));
                        if(endpoint||bucketEnd||stateChange)selected.Add(source[j]);
                    }
                    result.Add(selected.ToArray());
                }
            }
            return result.ToArray();
        }
        // Pixel thinning applies only to painting long ranges. Keep real
        // extremal readings and transitions; leave all 10-minute observations
        // available to tooltip lookup. Never combine separate runs.
        internal static UiBatterySample[] PixelRun(UiBatterySample[] run,HistoryPlotWindow window,int width) {
            if(run.Length<=Math.Max(2,width))return run;
            var keep=new bool[run.Length];
            Func<UiBatterySample,int> pixel=s=>(int)Math.Floor(window.Ratio(s.TimeUtc)*Math.Max(1,width));
            for(int i=0;i<run.Length;) {
                int first=i++,px=pixel(run[first]),min=first,max=first;
                while(i<run.Length&&pixel(run[i])==px) {
                    if(run[i].Percent<run[min].Percent)min=i;
                    if(run[i].Percent>run[max].Percent)max=i;
                    if(!SamePlotState(run[i-1],run[i])){keep[i-1]=true;keep[i]=true;}
                    i++;
                }
                keep[first]=keep[i-1]=keep[min]=keep[max]=true;
            }
            return run.Where((sample,i)=>keep[i]).ToArray();
        }
        // Allocate name slots in a dedicated right-side annotation lane.
        // Sort by actual terminal y, then series index; walk forward and back
        // so even coincident end points have stable, non-overlapping labels.
        internal static Rectangle[] DirectLabelSlots(float[] desired,Rectangle lane,int height,int gap) {
            var result=new Rectangle[desired.Length];
            if(desired.Length==0)return result;
            var order=Enumerable.Range(0,desired.Length).OrderBy(i=>desired[i]).ThenBy(i=>i).ToArray();
            gap=Math.Max(0,Math.Min(gap,(lane.Height-desired.Length*height)/Math.Max(1,desired.Length-1)));
            height=Math.Max(1,Math.Min(height,(lane.Height-(desired.Length-1)*gap)/desired.Length));
            int step=height+gap,maxTop=lane.Bottom-height;
            var positions=new int[order.Length];
            for(int k=0;k<order.Length;k++){
                int y=Math.Max(lane.Top,Math.Min(maxTop,(int)Math.Round(desired[order[k]]-height/2f)));
                positions[k]=k==0?y:Math.Max(y,positions[k-1]+step);
            }
            positions[positions.Length-1]=Math.Min(maxTop,positions[positions.Length-1]);
            for(int k=positions.Length-2;k>=0;k--)positions[k]=Math.Min(positions[k],positions[k+1]-step);
            for(int k=0;k<order.Length;k++)result[order[k]]=new Rectangle(lane.Left,positions[k],lane.Width,height);
            return result;
        }
        // Preserve the distinguishing suffix (including duplicate-name #n)
        // rather than truncating all long labels to an identical prefix.
        internal static string DirectLabelText(string name,Font font,int width) {
            if(String.IsNullOrEmpty(name))return "";
            if(TextRenderer.MeasureText(name,font).Width<=width)return name;
            for(int count=name.Length-1;count>=1;count--){
                int left=(count+1)/2,right=count-left;
                if(left<name.Length&&Char.IsHighSurrogate(name[left-1]))left--;
                if(right>0&&Char.IsLowSurrogate(name[name.Length-right]))right--;
                string candidate=name.Substring(0,left)+"…"+name.Substring(name.Length-right);
                if(TextRenderer.MeasureText(candidate,font).Width<=width)return candidate;
            }
            return "…";
        }
        internal static string TickText(DateTime utc,HistoryPlotWindow window) {
            return utc.ToLocalTime().ToString((window.End-window.Start).TotalHours>72?"MM-dd":
                window.Start.ToLocalTime().Date!=window.End.ToLocalTime().Date?"MM-dd HH:mm":"HH:mm");
        }
        internal static UiBatterySample Nearest(IList<UiBatterySample> sorted,DateTime target) {
            int low=0,high=sorted.Count-1;
            while(low<high) {
                int mid=low+(high-low)/2;
                if(sorted[mid].TimeUtc<target) low=mid+1; else high=mid;
            }
            if(low>0 && Math.Abs((sorted[low-1].TimeUtc-target).Ticks)<=Math.Abs((sorted[low].TimeUtc-target).Ticks)) low--;
            return sorted[low];
        }
        internal static Color ColorFor(UiBatterySample sample) {
            if(sample.Charging==true) return Color.FromArgb(37,99,189);
            if(sample.Percent<=20) return Color.FromArgb(188,43,73);
            return sample.Charging==false?Color.FromArgb(11,115,78):Color.FromArgb(89,101,120);
        }
        internal static string StateFor(UiBatterySample sample) {
            return sample.Full?"已确认充满":sample.Charging==true?"充电中":sample.Charging==false?"未充电":"充电状态未知";
        }
        static readonly float[][] Patterns={
            null, new[]{4f,2f}, new[]{2.5f,2.2f},new[]{4f,2f,1f,2f},
            new[]{4f,2f,1f,2f,1f,2f},new[]{8f,2f},new[]{3f,1.5f},new[]{6f,4f}
        };
        internal static void SetPattern(Pen pen,int index) {
            var p=Patterns[index%Patterns.Length]; if(p!=null) pen.DashPattern=p;
        }
    }
    internal sealed partial class ControlPanelWindow {
        string historySelection="";
        int historyPeriod=7, versionClicks, historyLoadVersion;
        DateTime versionFirstClick, historyLoadedAt, historyExpires=DateTime.MaxValue;
        bool historyLoading, historyFullTime;
        List<string[]> directory;
        List<UiBatterySample> historyCache;
        string historyChartSignature;
        Panel historyTools;
        PanelChoice historyDeviceChoice,historyPeriodChoice;
        Button historyExport;
        string[] historyKeys=new string[0];
        UiBatterySample[] historyFiltered=new UiBatterySample[0];
        static readonly int[] historyPeriods={1,7,30,90};
        void RefreshHistoryResult() {
            var scroll=list.AutoScrollPosition;
            PanelBatch(delegate {
                list.AutoScrollPosition=Point.Empty;
                RemovePanelCardsExcept(historyTools);
                RenderHistory();
                Arrange();
                list.AutoScrollPosition=new Point(-scroll.X,-scroll.Y);
            });
        }

        internal List<UiBatterySample> HistoryTestSamples=null;
        void ReloadHistory(DateTime now) {
            if(testMode || historyLoading || !IsHandleCreated ||
                (historyCache!=null && now-historyLoadedAt<TimeSpan.FromSeconds(15))) return;
            historyLoading=true;
            int generation=++historyLoadVersion, days=prefs.HistoryDays;
            System.Threading.Tasks.Task.Run(()=>{
                var read=BatteryHistory.Read(now,days);
                try {
                    if(!IsDisposed && IsHandleCreated) BeginInvoke(new Action(()=>{
                        if(generation!=historyLoadVersion || IsDisposed) return;
                        bool changed=now>historyExpires || historyCache==null || historyCache.Count!=read.Count ||
                            (read.Count>0 && (historyCache[0].TimeUtc!=read[0].TimeUtc ||
                             historyCache[historyCache.Count-1].TimeUtc!=read[read.Count-1].TimeUtc));
                        historyLoading=false; historyCache=read; historyLoadedAt=DateTime.UtcNow;
                        if(page==4 && changed) RefreshHistoryResult();
                    }));
                } catch(InvalidOperationException) {}
            });
        }

        static string HistoryDuration(TimeSpan value) {
            if(value<TimeSpan.FromMinutes(1)) return "不到 1 分钟";
            return FormatTime(value);
        }

        void RenderHistory() {
            hint.Text="只显示本机确认过的历史电量，不将旧记录冒充实时读数。";
            var now=DateTime.UtcNow;
            ReloadHistory(now);
            var samples=(testMode?HistoryTestSamples:historyCache)??new List<UiBatterySample>();
            historyExpires=now.ToLocalTime().Date.AddDays(1).ToUniversalTime();
            var retained=samples.Where(s=>s.TimeUtc>=now.AddDays(-prefs.HistoryDays) && s.TimeUtc<=now.AddSeconds(5)).ToArray();
            var groups=retained.GroupBy(row=>row.DeviceKey).Select(g=>new {
                Key=g.Key,Name=g.OrderByDescending(s=>s.TimeUtc).First().Name,Last=g.Max(s=>s.TimeUtc)
            }).OrderBy(g=>g.Name).ThenBy(g=>g.Key,StringComparer.Ordinal).Take(100).ToArray();
            var duplicateNames=groups.GroupBy(g=>g.Name).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
            var labels=new Dictionary<string,string>(StringComparer.Ordinal);
            var labelCounts=new Dictionary<string,int>(StringComparer.Ordinal);
            foreach(var d in groups) {
                int found; labelCounts.TryGetValue(d.Name,out found); labelCounts[d.Name]=++found;
                labels[d.Key]=duplicateNames[d.Name]>1?d.Name+" #"+found:d.Name;
            }
            int chosen=Array.FindIndex(groups,g=>g.Key==historySelection)+1;
            DateTime start=historyPeriod==1?now.ToLocalTime().Date.ToUniversalTime():now.AddDays(-historyPeriod);
            var interval=retained.Where(s=>s.TimeUtc>=start && (chosen<=0 || s.DeviceKey==historySelection)).ToArray();
            var active=interval.GroupBy(s=>s.DeviceKey).OrderByDescending(g=>g.Max(r=>r.TimeUtc)).ThenBy(g=>g.Key,StringComparer.Ordinal).ToArray();
            var raw=active.Take(8).Select(g=>g.OrderBy(r=>r.TimeUtc).ToArray()).ToArray();
            var plotGroups=raw.Select(g=>HistoryPlot.TenMinuteRuns(g)).ToArray();
            var plotObservations=plotGroups.Select(runs=>runs.SelectMany(run=>run).OrderBy(s=>s.TimeUtc).ToArray()).ToArray();
            var plotWindow=HistoryPlot.Window(interval,start,now,historyFullTime);
            historyKeys=new[]{""}.Concat(groups.Select(g=>g.Key)).ToArray();
            var labelsForChoice=new[]{"全部设备 / 比较"}.Concat(groups.Select(g=>labels[g.Key])).ToArray();
            var periodsForChoice=new[]{"今天","近 7 天","近 30 天","近 90 天"};
            historyFiltered=interval;
            if(historyTools==null || historyTools.IsDisposed) {
                historyTools=Card(0,63);
                historyDeviceChoice=Choice(historyTools,labelsForChoice,chosen,i=>{
                    historySelection=historyKeys[i]; historyFullTime=false; RefreshHistoryResult();
                },14,16,172);
                historyPeriodChoice=Choice(historyTools,periodsForChoice,Array.IndexOf(historyPeriods,historyPeriod),i=>{
                    historyPeriod=historyPeriods[i]; historyFullTime=false; RefreshHistoryResult();
                },197,16,105);
                historyExport=Button("导出 CSV",false); PlaceRight(historyTools,historyExport,16,92);
                historyExport.Click+=delegate {
                    using(var pick=new SaveFileDialog {FileName="几格电量历史.csv",Filter="CSV 表格|*.csv"}) {
                        if(pick.ShowDialog(this)!=DialogResult.OK) return;
                        try{BatteryHistory.ExportCsv(pick.FileName,historyFiltered);message.Text="已导出当前筛选范围。";}
                        catch(IOException){message.Text="无法写入文件。";}catch(UnauthorizedAccessException){message.Text="没有写入权限。";}
                    }
                };
            } else {
                historyDeviceChoice.ReplaceChoices(labelsForChoice,chosen);
                historyPeriodChoice.ReplaceChoices(periodsForChoice,Array.IndexOf(historyPeriods,historyPeriod));
            }
            historyExport.Enabled=interval.Length>0 && !testMode;
            bool directLabels=chosen<=0&&plotObservations.Any(stream=>stream.Length>0);
            int chartGrowth=directLabels?Math.Max(0,plotObservations.Count(stream=>stream.Length>0)*24-156):0;
            var panel=Card(76,369+chartGrowth);
            Place(panel,Label("电量趋势 · 时间与百分比",cardTitle),18,5,275,31);
            var canFocus=HistoryPlot.Window(interval,start,now).Focused;
            var scope=Button(historyFullTime?"聚焦记录":"完整时间",false);
            PlaceRight(panel,scope,6,102);scope.Visible=canFocus;
            scope.AccessibleName="切换电量趋势时间范围";
            scope.Click+=delegate {historyFullTime=!historyFullTime;RefreshHistoryResult();};
            bool hasRuns=plotGroups.Any(group=>group.Any(run=>run.Length>1));
            string chartNote=plotWindow.Focused?"显示有效记录附近的时间":historyFullTime?"完整筛选时段":"所选时段";
            if(interval.Length>1 && !hasRuns)chartNote+=" · 只有独立读数，不能推断变化";
            var status=Label("绿 放电/未充电　蓝 充电　红 低电　灰 状态未知",small,true);
            Place(panel,status,18,44,465,22);
            var scopeNote=Label(!hasRuns&&interval.Length>1?"独立读数，不能推断变化 · 10 分钟取末次有效值":"10 分钟取末次有效值 · 状态变化保留 · 断开 = 缺测",small,true);
            Place(panel,scopeNote,18,68,465,20);
            tips.SetToolTip(status,status.Text);
            tips.SetToolTip(scopeNote,chartNote+"。实际时间与数值保留；原始观测间隔超过8分钟或已断开时拆分，不填补缺口。");
            var chart=new SmoothPanel {BackColor=surface,AccessibleName="电量历史趋势图"};
            Place(panel,chart,12,96,460,193+chartGrowth); chart.Width=Math.Max(P(180),panel.Width-P(24));
            var comparison=Label("",small,true); Place(panel,comparison,18,290+chartGrowth,460,23);
            var current=interval.OrderByDescending(x=>x.TimeUtc).FirstOrDefault();
            string latest=current==null?"该时段没有记录": "最近一条： "+(labels.ContainsKey(current.DeviceKey)?labels[current.DeviceKey]:current.Name)+"  "+current.Percent+"%  ·  "+HistoryPlot.StateFor(current);
            var lastReading=Label(latest,cardTitle); Place(panel,lastReading,18,317+chartGrowth,460,23);
            string source=current==null?"数据源：本机电量历史": "实际记录："+current.TimeUtc.ToLocalTime().ToString("MM-dd HH:mm:ss")+"  ·  本机历史（非实时刷新）";
            var lastSource=Label(source,small,true); Place(panel,lastSource,18,341+chartGrowth,460,20);
            if(chosen<=0 && raw.Length>0) {
                string[] style={"实线","虚线","短虚线","点划线","双点划线","长虚线","紧凑虚线","宽虚线"};
                string names=String.Join("  ·  ",raw.Select((a,i)=>style[i]+" "+(labels.ContainsKey(a[0].DeviceKey)?labels[a[0].DeviceKey]:a[0].Name)).ToArray());
                comparison.Text=(active.Length>8?"最新 8 台 · ":"")+"设备名引线仅标注末次实际读数，不表示后续电量。";
                tips.SetToolTip(comparison,names+"。右侧名称的灰色点线只用于指认末次实际读数。");
                chart.AccessibleDescription=names;
            } else if(chosen>0) {comparison.Text="曲线只连接连续观测；悬停可看实际时间与电量。";}
            panel.Resize+=delegate {
                chart.Width=Math.Max(P(180),panel.Width-P(24));
                comparison.Width=Math.Max(P(160),panel.Width-P(36));status.Width=Math.Max(P(200),panel.Width-P(36));
                scopeNote.Width=lastReading.Width=lastSource.Width=Math.Max(P(160),panel.Width-P(36));
            };
            comparison.Width=Math.Max(P(160),panel.Width-P(36));status.Width=Math.Max(P(200),panel.Width-P(36));
            scopeNote.Width=lastReading.Width=lastSource.Width=Math.Max(P(160),panel.Width-P(36));
            tips.SetToolTip(lastReading,latest); tips.SetToolTip(lastSource,source);
            Func<UiBatterySample,string> seriesName=s=>labels.ContainsKey(s.DeviceKey)?labels[s.DeviceKey]:s.Name;
            var seriesEnds=plotObservations.Select((stream,index)=>new{Sample=stream.LastOrDefault(),Index=index})
                .Where(entry=>entry.Sample!=null).ToArray();
            Func<int> annotationWidth=()=>{
                if(!directLabels)return 0;
                int measured=seriesEnds.Select(entry=>TextRenderer.MeasureText(seriesName(entry.Sample),small).Width).DefaultIfEmpty(P(80)).Max();
                int desired=Math.Max(P(112),Math.Min(P(200),measured+P(44)));
                return Math.Min(desired,Math.Max(P(112),(chart.Width-P(59))/3));
            };
            Func<Rectangle> bounds=()=>new Rectangle(P(45),P(10),Math.Max(P(40),chart.Width-P(59)-annotationWidth()),Math.Max(P(28),chart.Height-P(34)));
            var labelHits=new List<Tuple<Rectangle,UiBatterySample>>();
            Func<UiBatterySample,PointF> point=s=>{
                var a=bounds();
                double ratio=plotWindow.Ratio(s.TimeUtc);
                return new PointF(a.Left+(float)Math.Max(0,Math.Min(1,ratio))*a.Width,a.Bottom-s.Percent*a.Height/100f);
            };
            string signature=historySelection+":"+historyPeriod+":"+historyFullTime+":"+interval.Length+":"+(interval.Length==0?0:interval.Max(r=>r.TimeUtc.Ticks));
            bool animate=!testMode && Visible && interval.Length>0 && SystemInformation.IsMenuAnimationEnabled &&
                !SystemInformation.HighContrast && historyChartSignature!=signature;
            historyChartSignature=signature;
            var motion=System.Diagnostics.Stopwatch.StartNew();
            chart.Paint+=delegate(object sender,PaintEventArgs e) {
                var g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;labelHits.Clear();
                if(plotGroups.Length==0) {
                    TextRenderer.DrawText(g,historyLoading?"正在读取本地电量历史…":"当前时段还没有确认的电量样本。",
                        normal,chart.ClientRectangle,muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter); return;
                }
                var a=bounds();
                // Shade only known gaps for a single device. Parallel streams can have different gaps.
                if(plotGroups.Length==1) {
                    var runs=plotGroups[0];
                    using(var fill=new SolidBrush(dark?Color.FromArgb(25,210,220,230):Color.FromArgb(16,50,75,100)))
                    for(int n=1;n<runs.Length;n++) {
                        float left=point(runs[n-1].Last()).X,right=point(runs[n].First()).X;
                        if(right-left>P(4))g.FillRectangle(fill,left,a.Top,right-left,a.Height);
                    }
                }
                using(var pen=new Pen(border)) foreach(int q in new[]{0,25,50,75,100}) {
                    int y=a.Bottom-q*a.Height/100;
                    g.DrawLine(pen,a.Left,y,a.Right,y);
                    TextRenderer.DrawText(g,q+"%",small,new Rectangle(0,y-P(10),P(41),P(20)),muted,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
                }
                string startText=HistoryPlot.TickText(plotWindow.Start,plotWindow);
                string endText=HistoryPlot.TickText(plotWindow.End,plotWindow);
                if(Math.Abs((now-plotWindow.End).TotalSeconds)<=15)endText="现在 "+endText;
                int labelWidth=Math.Min(a.Width/2,Math.Max(P(56),Math.Max(TextRenderer.MeasureText(startText,small).Width,TextRenderer.MeasureText(endText,small).Width)+P(5)));
                TextRenderer.DrawText(g,startText,small,new Rectangle(a.Left,a.Bottom+P(4),labelWidth,P(22)),muted,TextFormatFlags.Left);
                int sections=a.Width>=labelWidth*5?4:a.Width>=labelWidth*3?2:1;
                for(int k=1;k<sections;k++) {
                    int x=a.Left+a.Width*k/sections;
                    using(var tickPen=new Pen(Color.FromArgb(120,border))) {tickPen.DashStyle=DashStyle.Dot;g.DrawLine(tickPen,x,a.Top,x,a.Bottom);}
                    TextRenderer.DrawText(g,HistoryPlot.TickText(plotWindow.At((double)k/sections),plotWindow),small,
                        new Rectangle(x-labelWidth/2,a.Bottom+P(4),labelWidth,P(22)),muted,TextFormatFlags.HorizontalCenter);
                }
                TextRenderer.DrawText(g,endText,small,new Rectangle(a.Right-labelWidth,a.Bottom+P(4),labelWidth,P(22)),muted,TextFormatFlags.Right);
                double t=animate?Math.Min(1,motion.Elapsed.TotalMilliseconds/350):1;
                if(t<=0) return;
                var previous=g.Save();
                try {
                    float visible=(float)(1-Math.Pow(1-t,3));
                    g.SetClip(new RectangleF(a.Left-3,a.Top-3,a.Width*visible+6,a.Height+6));
                    for(int i=0;i<plotGroups.Length;i++) foreach(var aggregate in plotGroups[i]) {
                        var row=HistoryPlot.PixelRun(aggregate,plotWindow,a.Width);
                        int j=1;
                        // Draw continuous state-colored lines first, then only
                        // necessary markers. A dense stream is not a scatterplot.
                        while(j<row.Length) {
                            if(row[j].GapBefore) {j++;continue;}
                            int first=j-1;
                            Color color=HistoryPlot.ColorFor(row[j]);
                            do {j++;} while(j<row.Length && !row[j].GapBefore && HistoryPlot.ColorFor(row[j])==color);
                            using(var pen=new Pen(color,Math.Max(2f,P(2)))) {
                                pen.StartCap=pen.EndCap=LineCap.Round; pen.LineJoin=LineJoin.Round; HistoryPlot.SetPattern(pen,i);
                                g.DrawLines(pen,Enumerable.Range(first,j-first).Select(index=>point(row[index])).ToArray());
                            }
                        }
                        float lastMarker=Single.NegativeInfinity;
                        for(int k=0;k<row.Length;k++) {
                            var sample=row[k];var pt=point(sample);
                            bool endpoint=k==0||k==row.Length-1;
                            bool transition=k>0&&(row[k-1].Charging!=sample.Charging||row[k-1].Full!=sample.Full||
                                HistoryPlot.ColorFor(row[k-1])!=HistoryPlot.ColorFor(sample));
                            if(!endpoint && pt.X-lastMarker<P(transition?6:14))continue;
                            float radius=row.Length==1?P(3):Math.Max(1.4f,P(2));
                            using(var brush=new SolidBrush(HistoryPlot.ColorFor(sample)))
                                g.FillEllipse(brush,pt.X-radius,pt.Y-radius,2*radius,2*radius);
                            lastMarker=pt.X;
                        }
                    }
                } finally { g.Restore(previous); }
                if(directLabels&&t>=.98&&seriesEnds.Length>0) {
                    // The x-axis ends at a.Right. Labels occupy a separate
                    // annotation margin, so their leaders cannot extend data.
                    var lane=new Rectangle(a.Right+P(16),a.Top,Math.Max(1,chart.Width-a.Right-P(20)),a.Height);
                    var anchors=seriesEnds.Select(end=>point(end.Sample)).ToArray();
                    int nameHeight=Math.Max(P(20),TextRenderer.MeasureText("设备",small).Height);
                    var slots=HistoryPlot.DirectLabelSlots(anchors.Select(p=>p.Y).ToArray(),lane,nameHeight,P(2));
                    using(var guide=new Pen(Color.FromArgb(dark?75:76,muted),Math.Max(1f,scale*.8f))) {
                        guide.DashStyle=DashStyle.Dot;
                        g.DrawLine(guide,a.Right+P(6),a.Top,a.Right+P(6),a.Bottom);
                        for(int n=0;n<seriesEnds.Length;n++) {
                            var end=seriesEnds[n];var anchor=anchors[n];var box=slots[n];
                            float cy=box.Top+box.Height/2f;
                            // Neutral dotted leaders are annotations, not time
                            // series segments. Start at the exact real endpoint.
                            var elbow=new PointF(a.Right+P(7),cy);
                            g.DrawLines(guide,new[]{anchor,elbow,new PointF(box.Left+P(1),cy)});
                            using(var dot=new SolidBrush(HistoryPlot.ColorFor(end.Sample)))
                                g.FillEllipse(dot,anchor.X-P(2),anchor.Y-P(2),P(4),P(4));
                            using(var samplePen=new Pen(HistoryPlot.ColorFor(end.Sample),Math.Max(2f,P(2)))) {
                                HistoryPlot.SetPattern(samplePen,end.Index);
                                g.DrawLine(samplePen,box.Left+P(1),cy,box.Left+P(19),cy);
                            }
                            var textBox=new Rectangle(box.Left+P(24),box.Top,Math.Max(1,box.Width-P(24)),box.Height);
                            string caption=HistoryPlot.DirectLabelText(seriesName(end.Sample),small,textBox.Width);
                            TextRenderer.DrawText(g,caption,small,textBox,ink,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
                            labelHits.Add(Tuple.Create(box,end.Sample));
                        }
                    }
                }
            };
            string lastTip=null;
            chart.MouseMove+=delegate(object sender,MouseEventArgs e) {
                var hit=labelHits.FirstOrDefault(item=>item.Item1.Contains(e.Location));
                if(hit!=null) {
                    var sample=hit.Item2;
                    string labelTip=seriesName(sample)+" · "+sample.Percent+"%\n"+sample.TimeUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz")+" · "+HistoryPlot.StateFor(sample);
                    if(labelTip!=lastTip){lastTip=labelTip;tips.SetToolTip(chart,labelTip);}return;
                }
                var a=bounds(); if(a.Width<=0 || e.X<a.Left-P(10) || e.X>a.Right+P(10)) { tips.Hide(chart); lastTip=null; return; }
                var target=plotWindow.At((e.X-a.Left)/(double)a.Width);
                UiBatterySample nearest=null; double best=Math.Pow(P(28),2);
                foreach(var stream in plotObservations) {
                    if(stream.Length==0)continue;
                    var candidate=HistoryPlot.Nearest(stream,target);
                    var c=point(candidate);
                    double dx=c.X-e.X,dy=c.Y-e.Y,d=dx*dx+dy*dy;
                    if(d<best) { best=d; nearest=candidate; }
                }
                string name=nearest==null?"":labels.ContainsKey(nearest.DeviceKey)?labels[nearest.DeviceKey]:nearest.Name;
                string tip=nearest==null?"":name+" · "+nearest.Percent+"%\n"+nearest.TimeUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz")+
                    " · "+HistoryPlot.StateFor(nearest);
                if(tip!=lastTip) { lastTip=tip; tips.SetToolTip(chart,tip); }
            };
            chart.MouseLeave+=delegate { lastTip=null; tips.Hide(chart); };

            int offset=459+chartGrowth;
            Action animateStats=null;
            if(chosen>0 && retained.Any(s=>s.DeviceKey==historySelection)) {
                var allSelected=retained.Where(s=>s.DeviceKey==historySelection).ToArray();
                var stats=BatteryHistory.Summarize(allSelected,now);
                var expires=allSelected.Max(r=>r.TimeUtc)+DischargeEstimate.FreshFor;
                if(stats.EstimateHasRecentSample && expires<historyExpires)historyExpires=expires;
                var selectedRange=BatteryHistory.Summarize(interval,now);
                var summary=Card(offset,169);
                CardText(summary,"设备统计","连接时长按所选时段统计。续航按近 7 天有效放电速度估算。");
                var roll=Label("",small);Place(summary,roll,18,65,480,22);
                string full=stats.LastFullUtc.HasValue?HistoryDuration(now-stats.LastFullUtc.Value):"未确认";
                var fullLine=Label("距上次充满："+full,small);Place(summary,fullLine,18,88,480,22);
                string estimate=stats.EstimateReason;
                if(stats.EstimatedRemaining.HasValue) {
                    double hours=stats.EstimatedRemaining.Value.TotalHours;
                    string range=hours<2
                        ? Math.Max(0,(int)Math.Floor(60*stats.EstimateMinimum))+"–"+(int)Math.Ceiling(60*stats.EstimateMaximum)+" 分钟"
                        : (int)Math.Floor(stats.EstimateMinimum)+"–"+(int)Math.Ceiling(stats.EstimateMaximum)+" 小时";
                    estimate="约 "+range+"   ·   可信度"+stats.Confidence;
                }
                var state=Label("剩余续航估算   "+estimate,bold);
                Place(summary,state,18,112,480,24);
                var help=Label("有效放电 "+(stats.EstimateIntervals==0?"0 分钟":HistoryDuration(stats.EstimateObserved))+"   ·   下降 "+stats.EstimateDrop+" 个百分点   ·   "+stats.EstimateIntervals+" 段",small,true);
                Place(summary,help,18,137,480,22);
                Action fitLines=()=>{roll.Width=fullLine.Width=state.Width=help.Width=Math.Max(P(180),summary.Width-P(36));};
                summary.Resize+=delegate{fitLines();};fitLines();
                string explain="只统计相邻且未充电的有效读数，跳过断连、休眠和异常跳变。连接时长不代表实际使用时长。";
                if(stats.EstimatedRemaining.HasValue)
                    explain+="\n按当前耗电趋势约 "+stats.EstimatedRemaining.Value.TotalHours.ToString("0.0")+" 小时。范围供参考，随使用方式变化。";
                tips.SetToolTip(state,explain);tips.SetToolTip(help,explain);
                animateStats=delegate {
                    roll.Text="今日耗电："+stats.TodayUsed+"%   |   累计连接时长："+FormatTime(selectedRange.Online);
                };
                animateStats();
                offset+=181;
                foreach(var charge in stats.Charges.Where(c=>c.StartedUtc>=start).Reverse().Take(5)) {
                    var card=Card(offset,77);
                    string finish=charge.EndedUtc.HasValue
                        ? "结束 "+charge.EndedUtc.Value.ToLocalTime().ToString("MM-dd HH:mm")+" · "+HistoryDuration(charge.Duration.Value)
                        : "未确认结束";
                    CardText(card,"已确认的充电记录", "开始 "+charge.StartedUtc.ToLocalTime().ToString("MM-dd HH:mm")+" · "+finish);
                    offset+=89;
                }
            } else {
                CardText(Card(offset,76),"按设备查看统计","选择单台设备后查看耗电、充电时间和续航估算。");
                offset+=88;
            }
            if(animate) {
                var timer=new Timer {Interval=20};
                timer.Tick+=delegate {
                    if(chart.IsDisposed) {timer.Stop(); return;}
                    chart.Invalidate(); if(animateStats!=null) animateStats();
                    if(motion.ElapsedMilliseconds>=440) timer.Stop();
                };
                chart.Disposed+=delegate {timer.Dispose();};
                timer.Start();
            }
            if(!testMode) {
                var updater=new Timer {Interval=20000};
                updater.Tick+=delegate { if(Visible && page==4) ReloadHistory(DateTime.UtcNow); };
                chart.Disposed+=delegate {updater.Dispose();};
                updater.Start();
            }
            var data=Card(offset,105); CardText(data,"本地保存周期","默认保留 90 天；清除历史不会改动设备设置。");
            int requested=prefs.HistoryDays;
            var apply=Button("应用",false); Place(data,apply,98,62,64,33); apply.Enabled=false;
            var retention=Number(data,prefs.HistoryDays,7,90,n=>{requested=n;apply.Enabled=n!=prefs.HistoryDays && !testMode;},18,63,67);
            tips.SetToolTip(retention,"保存天数");
            apply.Click+=delegate {
                if(testMode || requested==prefs.HistoryDays) return;
                if(requested<prefs.HistoryDays && MessageBox.Show(this,"缩短保留期会清除更早的电量记录，确定应用？",Text,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes) return;
                int before=prefs.HistoryDays; prefs.HistoryDays=requested;
                if(!prefs.Save()) {prefs.HistoryDays=before; Result(false); return;}
                BatteryHistory.SetRetention(requested);
                ++historyLoadVersion; historyLoading=false;
                historyLoadedAt=DateTime.MinValue; PaintPage();
            };
            var clear=Button("清除历史",false); PlaceRight(data,clear,62,96);
            clear.Enabled=!testMode;
            clear.Click+=delegate {
                if(testMode || MessageBox.Show(this,"永久清除几格的本地电量历史？此操作不可撤销。",Text,
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes) return;
                if(BatteryHistory.Clear()) {
                    ++historyLoadVersion; historyLoading=false;
                    historyCache=new List<UiBatterySample>(); historyLoadedAt=DateTime.UtcNow;
                    PaintPage();
                } else Result(false);
            };
        }
        static string FormatTime(TimeSpan value) {
            if(value<TimeSpan.Zero) return "未知";
            if(value.TotalHours<1) return Math.Max(0,(int)value.TotalMinutes)+" 分钟";
            return ((int)value.TotalHours)+" 小时 "+value.Minutes+" 分钟";
        }

        void RenderAbout() {
            hint.Text="本地运行 · 不要求登录 · 不自动上传设备资料。";
            var brandCard=Card(0,120);
            Image logo=CreateBrandImage(Icon,P(64));
            if(logo!=null) {
                var mark=new PictureBox {Image=logo,SizeMode=PictureBoxSizeMode.Zoom,AccessibleName="几格正式标志"};
                Place(brandCard,mark,24,26,64,64);
                mark.Disposed+=delegate {logo.Dispose();};
                AddAboutLogoMotion(mark);
            }
            var title=Label("几格",heading);
            Place(brandCard,title,108,12,220,43); tips.SetToolTip(title,"版本 "+Program.Version);
            title.Click+=delegate {
                if((DateTime.UtcNow-versionFirstClick).TotalSeconds>12){versionFirstClick=DateTime.UtcNow;versionClicks=0;}
                if(++versionClicks>=7){versionClicks=0;RunDiagnostics();}
            };
            Place(brandCard,Label("随时知道，还剩几格。",normal,true),109,55,270,26);
            Place(brandCard,Label("当前版本 "+Program.Version,small,true),109,82,270,24);
            var update=Card(132,154); BuildUpdateCard(update);
            var actions=Card(298,156); CardText(actions,"帮助与诊断","诊断报告只在你手动导出时保存。");
            var adapt=Button("设备适配",false); Place(actions,adapt,18,68,91,31); adapt.Click+=delegate {AddDevice();};
            var report=Button("诊断与报告",false); Place(actions,report,124,68,105,31); report.Click+=delegate {RunDiagnostics();};
            var licenses=Button("开源许可证",false); Place(actions,licenses,244,68,95,31);
            licenses.Click+=delegate {
                var path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"backend","THIRD_PARTY_NOTICES.md");
                if(File.Exists(path)) Launch(path,null); else message.Text="便携包没有附带开源许可说明。";
            };
            var tutorial=Button("重新查看新手教程",false);Place(actions,tutorial,18,108,164,32);tutorial.Click+=delegate{ShowTutorialReview();};
            Place(actions,Label("回看不会修改现有设置。",small,true),194,108,220,32);
            AddAboutReleaseAndFeedback(RenderCompatibilityDirectory(466));
        }
        static List<string[]> ReadDirectory() {
            var results=new List<string[]>();
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"设备兼容目录.csv");
            try {
                var info=new FileInfo(path);
                if(info.Exists && info.Length<=2*1024*1024) {
                    foreach(var line in File.ReadLines(path,Encoding.UTF8).Skip(1).Take(2600)) {
                        var cells=new List<string>(); var buffer=new StringBuilder(); bool quoted=false;
                        for(int i=0;i<line.Length;i++) {
                            char c=line[i];
                            if(c=='"') {
                                if(quoted && i+1<line.Length && line[i+1]=='"'){buffer.Append('"');i++;}
                                else quoted=!quoted;
                            } else if(c==',' && !quoted){cells.Add(buffer.ToString());buffer.Clear();}
                            else buffer.Append(c);
                        }
                        cells.Add(buffer.ToString());
                        if(!quoted && cells.Count>=5) results.Add(new[]{cells[0],cells[2],cells[3],cells[4]});
                    }
                }
                if(results.Count==0) {
                    path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"backend","engine","upstream-devices.md");
                    var doc=new FileInfo(path);
                    if(doc.Exists && doc.Length<=2*1024*1024) foreach(string line in File.ReadLines(path,Encoding.UTF8).Where(l=>l.StartsWith("| [")).Take(2000)) {
                        var cells=line.Trim('|').Split('|').Select(c=>c.Trim()).ToArray();
                        int end=cells[0].IndexOf(']');
                        if(cells.Length>=3 && end>1) results.Add(new[]{cells[0].Substring(1,end-1),cells[1],"上游记录："+cells[2]});
                    }
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return results;
        }
    }
}




