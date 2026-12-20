// Piecewise linear curve, flat beyond its first and last points. Read only, so safe across threads
public class HeightCurve
{
    private readonly float[] _Inputs;
    private readonly float[] _Outputs;

    // Points must already be sorted by input, as CurvePoint.ValidateCurve leaves them
    public HeightCurve(CurvePoint[] points)
    {
        _Inputs = new float[points.Length];
        _Outputs = new float[points.Length];

        for (int i = 0; i < points.Length; i++)
        {
            _Inputs[i] = points[i].Input;
            _Outputs[i] = points[i].Output;
        }
    }

    public float Evaluate(float input)
    {
        int last = _Inputs.Length - 1;

        if (input <= _Inputs[0])
        {
            return _Outputs[0];
        }

        if (input >= _Inputs[last])
        {
            return _Outputs[last];
        }

        int upper = 1;

        while (_Inputs[upper] < input)
        {
            upper++;
        }

        int lower = upper - 1;
        float span = _Inputs[upper] - _Inputs[lower];

        if (span <= 0f)
        {
            return _Outputs[upper];
        }

        float t = (input - _Inputs[lower]) / span;

        return _Outputs[lower] + ((_Outputs[upper] - _Outputs[lower]) * t);
    }
}
