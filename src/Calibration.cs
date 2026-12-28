namespace Dlss5Pilot;

// One file per rendering configuration. Generation output is specific to its provider and multiplier.
internal record FrameSample(double Base,double Rendered,string Generation,double? Output)
{
    internal bool Valid=>Base is >=10 and <=360&&Rendered is >=1 and <=1000&&
        Generation is {Length:>0 and <128}&&(Output is null or >=1 and <=3000);
    internal double Delta=>1000/Rendered-1000/Base;
}

internal record Calibration(string Key,FrameSample[] Samples)
{
    public static string Identity(Game game,Engine engine,Api api,string gpu,int w,int h,string settings)
        =>Local.Id($"{Path.GetFullPath(game.Exe)}|{engine}|{api}|{gpu}|{w}x{h}|{settings}");
    static string FileFor(string key)=>Local.In(Local.State,$"performance/{key}.json");

    public static Calibration Read(string key)
    {
        var file=FileFor(key);
        if(!File.Exists(file))return new(key,[]);
        if(new FileInfo(file).Length>131072)throw new InvalidDataException();
        var profile=JsonSerializer.Deserialize<Calibration>(File.ReadAllText(file));
        if(profile==null||profile.Key!=key||profile.Samples is not {Length:<=64}||
           profile.Samples.Any(x=>x==null||!x.Valid))throw new InvalidDataException();
        return profile;
    }
    public Calibration Save(FrameSample? sample)
    {
        if(sample is {Valid:false})throw new ArgumentException(nameof(sample));
        var next=new Calibration(Key,sample==null?[]:Samples.Append(sample).TakeLast(64).ToArray());
        Local.Save(FileFor(Key),JsonSerializer.Serialize(next,Local.Json));
        return next;
    }
    static double Median(IEnumerable<double> data)
    {
        var values=data.Order().ToArray();
        return (values[(values.Length-1)/2]+values[values.Length/2])/2;
    }
    internal double Baseline=>Median(Samples.Select(s=>s.Base));
    internal double Rendered=>Median(Samples.Select(s=>s.Rendered));
    public double? OutputFor(string generation)
    {
        var rates=Samples.Where(s=>s.Generation==generation&&s.Output.HasValue).Select(s=>s.Output!.Value).ToArray();
        return rates.Length==0?null:Median(rates);
    }
    internal double Delta=>Median(Samples.Select(s=>s.Delta));

    public FrameEstimate Project(double fps,int factor,string generation)
    {
        // Avoid negative frame times for faster-than-baseline upscaling runs.
        double Rate(FrameSample s)=>s.Delta<0?fps*s.Rendered/s.Base:1000/(1000/fps+s.Delta);
        var rates=Samples.Select(Rate).ToArray();
        double average=Median(rates);
        var outputs=Samples.Where(s=>s.Generation==generation&&s.Output.HasValue)
            .Select(s=>Rate(s)*s.Output!.Value/s.Rendered).ToArray();
        return new(average,rates.Min(),rates.Max(),outputs.Length>0?Median(outputs):average*factor);
    }
}
