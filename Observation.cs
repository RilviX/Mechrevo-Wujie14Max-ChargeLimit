using System;
namespace Dove4 {
    class Observation {
        DateTimeOffset? last,zero;
        bool chargedBelow;
        public bool Stopped;
        // Require evidence of charging below 80% before timing a stretch at 80% and 0 W.
        // A missing reading or a gap over 45 seconds breaks the observation window.
        public string Update(Reading r) {
            if(r.AC!=true || r.Level<0 || !r.Rate.HasValue || (last.HasValue &&
              (r.When<last.Value || (r.When-last.Value).TotalSeconds>45))) {
                chargedBelow=false;zero=null;Stopped=false;
            }
            last=r.When;
            if(r.AC!=true || r.Level<0 || !r.Rate.HasValue)return "等待插电和有效功率读数";
            if(r.Level<80 && r.Rate>0)chargedBelow=true;
            if(r.Level!=80 || r.Rate!=0){zero=null;Stopped=false;}
            if(r.Level>80) {
                chargedBelow=false;
                return r.Rate>0?"已超过 80% 且仍在充电，请检查":"当前已超过 80%，等待下一轮验证";
            }
            if(r.Level<80)return chargedBelow?"曾在 80% 以下充电，继续观察":"等待从 80% 以下开始充电";
            if(r.Rate>0)return "80% 时仍有充电功率";
            if(r.Rate<0)return "80% 时电池正在放电";
            if(!chargedBelow)return "80% 时为 0 W，缺少此前充电记录";
            if(!zero.HasValue)zero=r.When;
            Stopped=(r.When-zero.Value).TotalSeconds>=120;
            return Stopped?"观察到 80% 停充迹象，连续 2 分钟为 0 W":"已到 80%，正在观察 0 W 能否保持";
        }
        internal static void Test(){
            var o=new Observation();
            var t=DateTimeOffset.Now;
            Action<int,int,bool,int?> feed=(dt,p,a,v)=>o.Update(new Reading{When=t.AddSeconds(dt),Level=p,AC=a,Rate=v});
            for(int i=0;i<=140;i+=20)feed(i,80,true,0);
            if(o.Stopped)throw new Exception("No prior charge");
            feed(160,77,true,10000);
            for(int i=180;i<=280;i+=20)feed(i,80,true,0);
            if(o.Stopped)throw new Exception("Too soon");
            feed(300,80,true,0);
            if(!o.Stopped)throw new Exception("Plateau");
            feed(320,80,true,null);
            if(o.Stopped)throw new Exception("Missing data");
            feed(340,79,true,8000);feed(360,80,true,0);feed(500,80,true,0);
            if(o.Stopped)throw new Exception("Gap");
            feed(520,79,true,8000);feed(540,80,false,0);
            for(int i=560;i<=700;i+=20)feed(i,80,true,0);
            if(o.Stopped)throw new Exception("Unplugged");
            Console.WriteLine("Charge observation tests passed.");
        }
    }
}
