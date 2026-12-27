using System;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Collections.Generic;

namespace Dove4 {
    public class Reading {
        public DateTimeOffset When = DateTimeOffset.Now;
        public int Level = -1;
        public bool? AC;
        // Battery power in mW. Positive values mean charging, negative values mean
        // discharging. Keep missing samples distinct from a measured zero.
        public int? Rate;
        public string Mode {
            get {
                if (!AC.HasValue) return "电源状态未知";
                if (!AC.Value) return "电池供电";
                if (Rate > 0) return "正在充电";
                if (Rate < 0) return "插电放电";
                return "已接电源";
            }
        }
        public string Watts {get {return Rate.HasValue ? (Math.Abs((double)Rate.Value)/1000).ToString("0.00",CultureInfo.InvariantCulture)+" W" : "暂无读数";}}
        public string Csv {get {return String.Join(",", When.ToString("o"), Level<0?"":Level.ToString(), AC.HasValue?(AC.Value?"1":"0"):"", Rate.ToString(), Mode);}}
    }
    public class Alarm {
        public bool Sent;
        public bool Update(Reading x) {
            if(x.AC==false || (x.Level>=0 && x.Level<=77)) Sent=false;
            if(x.AC!=true || x.Level<80 || x.Level>100 || Sent) return false;
            Sent=true;
            return true;
        }
    }
    public static class Power {
        [StructLayout(LayoutKind.Sequential)]
        struct Status {
            public byte AC, Flags, Percent, Saver;
            public uint Left, Full;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Battery {
            public byte Online, Present, Charging, Discharging;
            public uint Reserved;
            public uint Capacity, Remaining;
            public int Rate;
            public uint Time, Low, High;
        }
        [DllImport("kernel32.dll")]
        static extern bool GetSystemPowerStatus(out Status s);
        [DllImport("powrprof.dll")]
        static extern uint CallNtPowerInformation(int info, IntPtr input, uint inputSize, out Battery output, uint outputSize);
        public static Reading Read() {
            var x=new Reading();
            Status s;
            if(GetSystemPowerStatus(out s)) {
                if(s.AC<=1) x.AC=s.AC==1;
                if(s.Percent<=100) x.Level=s.Percent;
            }
            Battery b;
            if(CallNtPowerInformation(5,IntPtr.Zero,0,out b,(uint)Marshal.SizeOf(typeof(Battery)))==0 && b.Present!=0) {
                // The adapter can change state between the two Windows API calls.
                // Discard the rate if the calls disagree about AC power.
                if(x.AC.HasValue && x.AC.Value!=(b.Online!=0)) return x;
                x.AC=b.Online!=0;
                if(x.Level<0 && b.Capacity>0 && b.Capacity!=uint.MaxValue && b.Remaining<=b.Capacity)
                    x.Level=(int)Math.Floor(100.0*b.Remaining/b.Capacity);
                // Ignore unknown, implausible or contradictory data on this 70 Wh laptop.
                if(b.Rate!=-1 && b.Rate>=-250000 && b.Rate<=250000 &&
                    !(b.Rate>0 && (b.Online==0 || b.Discharging!=0)) &&
                    !(b.Rate<0 && b.Charging!=0)) x.Rate=b.Rate;
            }
            return x;
        }
        public static void Test() {
            var a=new Alarm();
            if(Marshal.SizeOf(typeof(Battery))!=32 || Marshal.SizeOf(typeof(Status))!=12) throw new Exception("Layout");
            int[] levels={92,79,80,80,81,79,80,-1,77,81,82,87,92,75,100};
            bool?[] ac={false,true,true,true,true,true,true,true,true,true,false,null,true,true,true};
            var fired=new List<int>();
            for(int i=0;i<levels.Length;i++){
                if(a.Update(new Reading{AC=ac[i],Level=levels[i]})) fired.Add(i);
            }
            if(string.Join(",",fired)!="2,9,12,14") throw new Exception("Alarm");
            if(new Reading{Rate=-5000}.Watts!="5.00 W" || new Reading().Watts!="暂无读数") throw new Exception("Power");
        }
    }
}
