using System.Security.Cryptography;
using System.Globalization;
using PengSim.BL;
using PengSim.BL.Contracts;
using PengSim.BL.Model;
using PengSim.BL.Model.Distributions;
using PengSim.BL.Model.Environment;
using PengSim.BL.Model.Logger;
using PengSim.BL.Model.Penguins;
using PengSim.BL.Serialization;

internal static class Probe
{
    public static bool LooseApproach { get; set; }
    public static bool Retain { get; set; }
    public static int LooseThreshold { get; set; }
    public static bool GateDemand { get; set; }
    public static bool MinimumPayoff { get; set; }
    public static bool ShelterOutranksStaying { get; set; }
    private sealed class Quiet : ISimulationLoggerFactory
    {
        public ISimulationLogger Create(LoggingKind kind, IReadOnlyList<string> columns) => new NullSimulationLogger();
    }

    public static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args.Length == 1 && args[0] == "balance")
        {
            Console.WriteLine("neighbors,upwind,air_c,wind_ms,loss_w,metabolic_w,still_J5,move_J5,core_err_still_K,core_err_move_K");
            for (int n=0; n<=6; n++)
            foreach (bool shield in new[] { false, true })
            {
                if ((n==0 && shield) || (n==6 && !shield)) continue;
                var b = new BodyState(30,36.9,60000000);
                var site = ThermalBalance.Site(new Weather(150,7.1,-18.6),n,shield);
                var still = ThermalBalance.Forecast(b,site,false,5);
                var move = ThermalBalance.Forecast(b,site,true,5);
                Console.WriteLine($"{n},{shield},{site.AirCelsius:F5},{site.WindMetersPerSecond},{still.First.LossWatts:F5},{still.First.MetabolicWatts:F5},{still.EnergyJoules:F3},{move.EnergyJoules:F3},{still.CoreError},{move.CoreError}");
            }
            return;
        }

        string mode = args[0], distribution = args[1];
        ushort seed = ushort.Parse(args[2]);
        int ticks = int.Parse(args[3]);
        int margin = args.Length > 4 ? int.Parse(args[4]) : 121;
        double temp = args.Length > 5 ? double.Parse(args[5]) : -18.6;
        double wind = args.Length > 6 ? double.Parse(args[6]) : 7.1;
        bool warmAfter120 = args.Length > 7 && args[7] == "switch";
        LooseApproach = mode.StartsWith("loose");
        LooseThreshold = LooseApproach ? int.Parse(mode.Substring(5,1)) : 0;
        Retain = mode.EndsWith("retain");
        GateDemand = mode.Contains("demand");
        MinimumPayoff = mode.EndsWith("payoff");
        var side = checked((ushort)(90+margin));
        var config = new SimulationParameters
        {
            SideA=side,SideB=side,SideC=side, InitialMargin=(ushort)margin, PenguinPopulation=3160, Seed=seed,
            SimulatedSteps=ticks, PenguinDistribution=distribution=="cluster"?PenguinDistribution.Cluster:PenguinDistribution.Uniform,
            PenguinKind=PenguinKind.Thermal, WindDirection=new ConstantFunction(15000),
            WindSpeed=warmAfter120 ? new StepFunction(710,0,121) : new ConstantFunction((int)Math.Round(wind*100)),
            Temperature=warmAfter120 ? new StepFunction(-1860,1000,121) : new ConstantFunction((int)Math.Round(temp*100)),
            ThermalRules=new ThermalRuleSettings(Horizon:5)
        };
        using var engine=new SimulationEngine(new SimulationParametersCodec(new EnvironmentFunctionFactory()),new PenguinFactory(),new PenguinDistributionFactory(),new Quiet());
        engine.CreateSimulation(config,LoggingKind.None,1);
        string fingerprint=NormalizedFingerprint(engine.Iterations[0].Positions,margin);
        bool auditTrajectory = args.Length > 7 && args[7] == "hash";
        using var trajectory = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var coordinateBuffer = new byte[config.PenguinPopulation*4];
        Console.WriteLine("mode,distribution,seed,tick,placement_sha256,moves,dense_birds,dense_components,largest_dense,largest_touching,groups50plus,large_group_birds,largest120_members_retained,centroid_east,centroid_north,mean_spent_J_per_bird,min_wall_distance,core_min,core_max,time_mean_protection_w");
        int moves=0; HashSet<int>? cohort=null; double cumProtection=0;
        var state=new double[engine.Penguins[1].StateColumns.Count];
        for (int step=0;step<=ticks;step++)
        {
            if(step>0) {
                engine.Step();
                var prev=engine.Iterations[^2].Positions; var now=engine.Iterations[^1].Positions;
                for(int i=0;i<now.Count;i++) if(now[i]!=prev[i]) moves++;
                foreach(var bird in engine.Penguins.Values) {bird.WriteState(state); cumProtection+=state[12];}
            }
            if(auditTrajectory) {
                WriteCoordinates(engine.Iterations[^1].Positions,margin,coordinateBuffer);
                trajectory.AppendData(coordinateBuffer);
                if(step==ticks) Console.Error.WriteLine($"{mode},{seed},{ticks},{temp},{wind},{Convert.ToHexString(trajectory.GetHashAndReset())}");
            }
            if(step is not(0 or 15 or 30 or 60 or 120 or 240 or 360 or 720 or 1440) && step!=ticks) continue;
            var frame=engine.Iterations[^1]; var pos=frame.Positions;
            var occ=pos.ToHashSet(); var dense=new HashSet<PenguinPosition>();
            var ids=new Dictionary<PenguinPosition,int>(); var buf=new PenguinPosition[6];
            for(int i=0;i<pos.Count;i++) {
                ids[pos[i]]=i; int n=frame.Map.GetNeighbors(pos[i],buf), real=0;
                for(int j=0;j<n;j++) if(occ.Contains(buf[j])) real++;
                if(real>=3)dense.Add(pos[i]);
            }
            var comps=Components(dense,frame.Map); var contact=Components(occ,frame.Map);
            var start=side-1; var least=pos.Min(p=>start-Math.Max(Math.Max(Math.Abs(p.Q-start),Math.Abs(p.R-start)),Math.Abs(p.Q-p.R)));
            double east=pos.Average(p=>p.Q-start-(p.R-start)*.5),north=pos.Average(p=>(p.R-start)*Math.Sqrt(3)/2);
            if(step==120) cohort=comps.Count==0?new():comps[0].Select(p=>ids[p]).ToHashSet();
            int retained=cohort==null?0:comps.Max(c=>c.Count(p=>cohort.Contains(ids[p])));
            int bigGroups=comps.Count(c=>c.Count>=50), bigBirds=comps.Where(c=>c.Count>=50).Sum(c=>c.Count);
            double reserve=0, minT=double.MaxValue,maxT=double.MinValue;
            foreach(var bird in engine.Penguins.Values) {
                bird.WriteState(state); reserve+=state[2]; minT=Math.Min(minT,state[1]); maxT=Math.Max(maxT,state[1]);
            }
            Console.WriteLine($"{mode},{distribution},{seed},{step},{fingerprint},{moves},{dense.Count},{comps.Count},{comps.FirstOrDefault()?.Count??0},{contact[0].Count},{bigGroups},{bigBirds},{retained},{east:F5},{north:F5},{60000000-reserve/pos.Count:F3},{least},{minT:R},{maxT:R},{(step==0?0:cumProtection/step/pos.Count):F5}");
        }
    }

    static List<List<PenguinPosition>> Components(HashSet<PenguinPosition> cells,IHexMap map) {
        var todo=new HashSet<PenguinPosition>(cells); var result=new List<List<PenguinPosition>>();
        var adj=new PenguinPosition[6];
        foreach(var p in cells) {
            if(!todo.Remove(p)) continue;
            var part=new List<PenguinPosition>{p};
            for(int j=0;j<part.Count;j++) { int n=map.GetNeighbors(part[j],adj); for(int k=0;k<n;k++) if(todo.Remove(adj[k]))part.Add(adj[k]); }
            result.Add(part);
        }
        return result.OrderByDescending(c=>c.Count).ToList();
    }
    static string NormalizedFingerprint(IReadOnlyList<PenguinPosition> positions,int margin)
    {
        var coords=new byte[positions.Count*4];
        WriteCoordinates(positions,margin,coords);
        return Convert.ToHexString(SHA256.HashData(coords));
    }
    static void WriteCoordinates(IReadOnlyList<PenguinPosition> positions,int margin,byte[] coords)
    {
        for (int i=0;i<positions.Count;i++) {
            BitConverter.TryWriteBytes(coords.AsSpan(4*i,2),(ushort)(positions[i].Q-margin));
            BitConverter.TryWriteBytes(coords.AsSpan(4*i+2,2),(ushort)(positions[i].R-margin));
        }
    }
}
