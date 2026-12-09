namespace GodotMmd.Core.Animation;

public readonly struct MmdBezier
{
    private readonly double _x1;
    private readonly double _y1;
    private readonly double _x2;
    private readonly double _y2;

    public MmdBezier(byte x1, byte y1, byte x2, byte y2)
    {
        _x1 = Math.Clamp(x1 / 127.0, 0.0, 1.0);
        _y1 = Math.Clamp(y1 / 127.0, 0.0, 1.0);
        _x2 = Math.Clamp(x2 / 127.0, 0.0, 1.0);
        _y2 = Math.Clamp(y2 / 127.0, 0.0, 1.0);
    }

    public float Sample(float progress)
    {
        var x = Math.Clamp((double)progress, 0.0, 1.0);
        if (x is 0.0 or 1.0)
            return (float)x;

        var low = 0.0;
        var high = 1.0;
        var t = x;
        for (var iteration = 0; iteration < 20; iteration++)
        {
            var sampledX = Cubic(t, _x1, _x2);
            if (Math.Abs(sampledX - x) < 1e-7)
                break;
            if (sampledX < x)
                low = t;
            else
                high = t;
            t = (low + high) * 0.5;
        }
        return (float)Cubic(t, _y1, _y2);
    }

    private static double Cubic(double t, double p1, double p2)
    {
        var inverse = 1.0 - t;
        return 3.0 * inverse * inverse * t * p1 + 3.0 * inverse * t * t * p2 + t * t * t;
    }
}
