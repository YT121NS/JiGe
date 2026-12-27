using System;
using System.Collections.Generic;
using System.Linq;

namespace JiGe {
    // Time here is observed battery-powered connection time, not time since the first sample.
    // Never join two runs over a gap. Keep the good intervals on both sides of that gap.
    internal sealed class DischargeEstimate {
        struct Interval {
            internal DateTime Start,End;
            internal double Hours;
            internal int Drop;
        }
        internal static readonly TimeSpan FreshFor=TimeSpan.FromMinutes(12);
        readonly DateTime now, cutoff;
        readonly List<Interval> segments=new List<Interval>();
        int lastIndex=-1, floor, runs;
        bool suspect;
        internal DischargeEstimate(DateTime utc){now=utc;cutoff=utc.AddDays(-7);}
        internal void Observe(UiBatterySample[] rows,int index){
            var p=rows[index-1];var r=rows[index];
            if(p.TimeUtc<cutoff)return;
            if(lastIndex!=index-1){floor=p.Percent;suspect=false;runs++;}
            lastIndex=index;
            // An upward calibration tick must not be counted as fresh consumption on its return.
            // A larger jump starts a new baseline, but cannot erase earlier valid runs.
            if(r.Percent>p.Percent){
                if(r.Percent-floor>2)floor=r.Percent;
                suspect=true;return;
            }
            if(r.Percent>floor)return;
            int drop=floor-r.Percent;
            floor=r.Percent;
            suspect=false;
            if(index+1<rows.Length && drop>0){
                var next=rows[index+1];
                if(!next.GapBefore && next.Charging==false && next.TimeUtc>r.TimeUtc &&
                    next.TimeUtc-r.TimeUtc<=TimeSpan.FromMinutes(8) && next.Percent>=p.Percent){
                    floor=p.Percent;return;
                }
            }
            segments.Add(new Interval{Start=p.TimeUtc,End=r.TimeUtc,Hours=(r.TimeUtc-p.TimeUtc).TotalHours,Drop=drop});
        }
        internal void Finish(BatteryHistoryStats stats,UiBatterySample last,DateTime today,int indexOfLastSample){
            stats.EstimateHasRecentSample=now-last.TimeUtc<=FreshFor;
            stats.EstimateCharging=last.Charging;
            // Accept coarse gauges only when the same step recurs. An isolated large jump
            // is not evidence of a high discharge rate, or of a coarse device.
            var drops=segments.Where(s=>s.Drop>0).Select(s=>s.Drop).ToArray();
            int step=1;
            if(drops.Length>=3){
                var common=drops.GroupBy(x=>x).OrderByDescending(g=>g.Count()).First();
                if(common.Key>=2&&common.Key<=25&&common.Count()>=3&&common.Count()*5>=drops.Length*4)
                    step=common.Key;
            }
            stats.EstimateStep=step;
            double hours=0,first=-1,final=-1;int decline=0;
            foreach(var x in segments){
                if(x.Drop>3&&x.Drop!=step)continue;
                hours+=x.Hours;decline+=x.Drop;stats.EstimateIntervals++;
                if(x.Drop>0){
                    stats.EstimateEvents++;
                    if(first<0) first=hours;
                    final=hours;
                }
                if(x.Start>=today)stats.TodayUsed+=x.Drop;
            }
            stats.EstimateDrop=decline;
            stats.EstimateObserved=TimeSpan.FromHours(hours);
            if(!stats.EstimateHasRecentSample){stats.EstimateReason="等待设备重新上报电量";return;}
            if(last.Charging!=false){
                stats.EstimateReason=last.Charging==true?"充电中，拔线后恢复估算":"等待确认充电状态";return;
            }
            if(last.Percent==0){stats.EstimateReason="电量已耗尽";return;}
            if(lastIndex<0||(lastIndex==indexOfLastSample&&suspect)||(segments.Count>0&&segments.Last().Drop>3&&segments.Last().Drop!=step&&segments.Last().End==last.TimeUtc)){
                stats.EstimateReason="等待下一条稳定的放电记录";return;
            }
            if(hours<1||stats.EstimateIntervals<8){
                stats.EstimateReason="至少需要 1 小时、8 段有效放电记录";return;
            }
            if(stats.EstimateEvents<3 && !(stats.EstimateEvents==2 && hours>=4 && step==1)){
                stats.EstimateReason=decline==0?"电量还没有稳定下降":"再观察几次电量下降后可估算";return;
            }
            // Several drops just after reconnecting can be the gauge settling.
            // Count the evidence, but wait for a second part of the run before extrapolating.
            if(final-first<Math.Min(.5,hours*.35) || (runs>3 && hours<2)){
                stats.EstimateReason="放电记录较集中，等待更多稳定读数";return;
            }
            // Use a trailing window of observed hours. Only blend recent data if it
            // contains several drops. A flat final interval must not imply unlimited life.
            double rate=decline/hours,recentHours=0,volatility=0;
            int recentDrop=0,recentEvents=0;
            for(int i=segments.Count-1;i>=0&&recentHours<Math.Max(2,hours*.30);i--){
                var x=segments[i];if(x.Drop>3&&x.Drop!=step)continue;
                recentHours+=x.Hours;recentDrop+=x.Drop;if(x.Drop>0)recentEvents++;
            }
            // In a sufficiently long history, soften the influence of isolated bursts.
            // Use equally long blocks of observed time, independent of wall-clock gaps.
            int blocks=Math.Min(12,(int)(hours/2));
            if(blocks>=3 && step==1){
                double elapsed=0;
                var bins=new int[blocks];
                foreach(var x in segments){
                    if(x.Drop>3)continue;
                    elapsed+=x.Hours;
                    bins[Math.Min(blocks-1,(int)(elapsed*blocks/hours))]+=x.Drop;
                }
                Array.Sort(bins);
                double median=(bins[blocks/2]+bins[(blocks-1)/2])*.5;
                volatility=bins.Average(v=>Math.Abs(v-median))/Math.Max(1,median);
                if(median>0){
                    double cap=Math.Max(median+2,median*2);
                    double trimmed=bins.Sum(v=>Math.Min(cap,v))/hours;
                    rate=(rate+trimmed)*.5;
                }
            }
            double recentRate=recentDrop/recentHours;
            double spread=Math.Max(volatility,Math.Abs(recentRate/rate-1));
            if(recentEvents>=3&&recentHours<hours*.85)
                rate=.75*rate+.25*Math.Max(rate*.5,Math.Min(rate*2,recentRate));
            stats.EstimateRate=rate;
            bool stable=hours>=8 && stats.EstimateEvents>=20 && spread<.35 && step<=2;
            bool preliminary=hours<2 || stats.EstimateEvents<6 || spread>.65 || step>2;
            stats.Confidence=stable?"较高":preliminary?"较低":"中等";
            // This is a sensitivity band, not a statistical confidence interval.
            double margin=Math.Min(.75,Math.Max(stable?.12:preliminary?.35:.22,
                Math.Max(spread*.5,Math.Max(step/(double)decline,step/(double)last.Percent))));
            double remaining=last.Percent/rate;
            if(remaining>720){stats.EstimateReason="耗电较慢，预计超过 30 天，继续观察";return;}
            stats.EstimatedRemaining=TimeSpan.FromHours(remaining);
            stats.EstimateMinimum=remaining*(1-margin);
            stats.EstimateMaximum=remaining*(1+margin);
            stats.EstimateReason="";
        }
    }
}
