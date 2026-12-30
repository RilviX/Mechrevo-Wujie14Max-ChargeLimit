using System;
using System.IO;
using System.Reflection;
namespace Dove4 {
    // No input paths, settings, or arbitrary threshold values are accepted.
    internal static class Agent {
        static int ProcessEvent(){
            string mode=Policy.Mode();
            if(mode!="check" && mode!="auto")return 41;
            var r=Power.Read();
            bool live=mode=="auto" && r.AC.HasValue && r.Level>=0 && r.Level<=100;
            bool armed=false;
            int result=live?Firmware.Run(80,delegate{
                if(Policy.Mode()!="auto")return false;
                // Flush the marker before calling the setter. If this process exits
                // before it verifies the new thresholds, the next run must stop.
                using(var f=new FileStream(Policy.Pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    f.WriteByte(1);f.Flush(true);
                }
                armed=true;
                return true;
            }):Firmware.Run(0);
            string tag=mode=="check"?"只读演练":(live?(r.AC==true?"插电检查":"电池检查"):"电源信息不完整");
            bool success=result==(Firmware.Applied+Firmware.At80);
            bool unknown=result==7 || result==12 || (result&~65535)==Firmware.Unconfirmed;
            // An unexpected starting pair can block a write before the agent arms it.
            if(unknown && live && !armed){
                using(var f=new FileStream(Policy.Pending,FileMode.CreateNew,FileAccess.Write))f.WriteByte(1);
            }
            Policy.Record(tag+" · "+r.Level+"% · "+Firmware.Explain(result));
            if(armed && success)File.Delete(Policy.Pending);
            return success || (result&~65535)==Firmware.Read || result==8 ? 0:42;
        }
        public static int Main(string[] args){
            try{
                if(args.Length!=1 || args[0]!="--event" || !Policy.Admin ||
                    !String.Equals(Assembly.GetExecutingAssembly().Location,Policy.Agent,StringComparison.OrdinalIgnoreCase))return 40;
                return Policy.Locked(ProcessEvent);
            }catch{return 43;}
        }
    }
}
