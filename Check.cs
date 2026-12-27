using System;
using Dove4;
static class Check {
    public static int Main(string[] args) {
        // --validate-task checks the task definition without registering it.
        // --probe reads firmware with admin rights and returns the result in the exit code.
        // --sample prints one power reading without querying firmware thresholds.
        if(args.Length==1 && args[0]=="--validate-task")return Setup.Validate();
        if(args.Length==1 && args[0]=="--probe")return Firmware.Run(0);
        if(args.Length==1 && args[0]=="--sample"){Console.WriteLine(Power.Read().Csv);return 0;}
        Firmware.Test();
        Observation.Test();
        Power.Test();
        Console.WriteLine("Power and reminder tests passed.");
        var x=Power.Read();
        Console.WriteLine("Time,Percent,AC,Rate_mW,Mode");
        Console.WriteLine(x.Csv);
        return x.Level>=0 && x.AC.HasValue ? 0 : 1;
    }
}
