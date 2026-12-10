using OutWit.Controller.AI.Vision.Spike.Hostile;
using OutWit.Controller.AI.Vision.Spike.Labels;
using OutWit.Controller.AI.Vision.Spike.Png;

namespace OutWit.Controller.AI.Vision.Spike;

/// <summary>
/// The .NET side of VR-0.
/// <para>
/// VisionProbe png --in &lt;folder of f_*.exr&gt; --out &lt;folder&gt; --report &lt;json&gt; [--repeat N]<br/>
/// VisionProbe rle --exr &lt;name&gt;=&lt;folder&gt; [--exr ...] --synthetic &lt;folder&gt; --out &lt;jsonl&gt; --report &lt;json&gt;<br/>
/// VisionProbe hostile --in &lt;folder with cases.json&gt; --out &lt;json&gt; [--timeout-ms N] [--heap-limit-mb N]<br/>
/// VisionProbe hostile-one &lt;file&gt; &lt;profile&gt; &lt;width&gt; &lt;height&gt;  (the child process of hostile)
/// </para>
/// </summary>
internal static class Program
{
    #region Functions

    public static int Main(string[] args)
    {
        if (args.Length == 0)
        {
            Console.Error.WriteLine("usage: VisionProbe png|rle|hostile|hostile-one ...");
            return 2;
        }

        var rest = args.Skip(1).ToArray();
        return args[0] switch
        {
            "png" => PngProbe.Run(new ProbeArguments(rest)),
            "rle" => RleProbe.Run(new ProbeArguments(rest)),
            "hostile" => HostileProbe.Run(new ProbeArguments(rest)),
            "hostile-one" => HostileProbe.RunOne(rest),
            _ => Unknown(args[0])
        };
    }

    #endregion

    #region Tools

    private static int Unknown(string command)
    {
        Console.Error.WriteLine($"unknown command {command}");
        return 2;
    }

    #endregion
}
