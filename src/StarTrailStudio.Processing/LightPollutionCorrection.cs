using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

/// <summary>Subtracts a smooth additive RGB background. One reference model is shared by a sequence.</summary>
public sealed class LightPollutionCorrection
{
    private const int GridSize = 12;
    private readonly LinearImage _background = new(GridSize, GridSize);
    private readonly float[] _mask;
    private readonly byte[] _skyMask;
    private readonly int _skyWidth, _skyHeight;
    private readonly double[] _sampleU = new double[GridSize * GridSize], _sampleV = new double[GridSize * GridSize];
    private readonly int _maskWidth, _maskHeight;
    private readonly float _strength;
    private readonly float _target;
    private readonly float _skyGain;

    public LightPollutionCorrection(LinearImage reference, LightPollutionSettings settings, CancellationToken token = default)
    {
        ValidateSettings(settings);
        token.ThrowIfCancellationRequested();
        _skyGain = (float)Math.Pow(2, settings.SkyExposure);
        _strength = (float)(settings.Strength / 100);
        _maskWidth = Math.Min(reference.Width, 960);
        _maskHeight = Math.Max(1, (int)Math.Round(reference.Height * _maskWidth / (double)reference.Width));
        var mask = settings.Mask.IsDefined ? settings.Mask : AutomaticSkyMask.Detect(reference, token);
        if (!settings.Mask.IsDefined)
        {
            mask.Feather = settings.Mask.Feather;
        }
        _mask = Math.Abs(_skyGain - 1) < 1e-7f ? [] : SkyMaskRasterizer.Rasterize(mask, _maskWidth, _maskHeight, token);
        _skyWidth = reference.Width;
        _skyHeight = reference.Height;
        var hardMask = new SkyMask { Polygon = mask.Polygon, Strokes = mask.Strokes, Inverted = mask.Inverted, Feather = 0 };
        _skyMask = SkyMaskRasterizer.Rasterize(hardMask, _skyWidth, _skyHeight, token).Select(value => (byte)(value > .5f ? 1 : 0)).ToArray();
        // Blend sky exposure inward; reduction uses the hard sky coverage.
        for (int i = 0; i < _mask.Length; i++)
        {
            float value = Math.Clamp((_mask[i] - .5f) * 2, 0, 1);
            _mask[i] = value * value * (3 - 2 * value);
        }
        if (_strength <= 0)
        {
            return;
        }
        var valid = EstimateBackground(reference, token);
        if (valid.Count == 0)
        {
            throw new InvalidOperationException("Review the light pollution sky mask / Revisa la máscara de cielo de contaminación lumínica.");
        }
        _target = valid.SelectMany(i => _background.Data.Skip(i * 3).Take(3)).Order().ElementAt(valid.Count * 3 / 10) * .5f;
        ModelBackground(valid, token);
    }

    public void Apply(LinearImage image, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (_strength <= 0 && Math.Abs(_skyGain - 1) < 1e-7f)
        {
            return;
        }
        ImageParallel.ForRows(image.Width, image.Height, (start, end) =>
        {
            for (int y = start; y < end; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < image.Width; x++)
                {
                    ApplyPixel(image, x, y);
                }
            }
        }, token);
    }

    private static void ValidateSettings(LightPollutionSettings settings)
    {
        if (!double.IsFinite(settings.Strength) || settings.Strength < 0 || settings.Strength > 100)
        {
            throw new ArgumentException("Light pollution intensity must be between 0 and 100 / La intensidad debe estar entre 0 y 100.");
        }
        if (!double.IsFinite(settings.SkyExposure) || Math.Abs(settings.SkyExposure) > 5 ||
            !double.IsFinite(settings.Mask.Feather) || settings.Mask.Feather < 0 || settings.Mask.Feather > .25)
        {
            throw new ArgumentException("Invalid sky gain or transition / Ganancia o transición del cielo no válida.");
        }
    }

    private void ApplyPixel(LinearImage image, int x, int y)
    {
        double u = (x + .5) / image.Width, v = (y + .5) / image.Height;
        if (!IsSky(u, v)) { return; }
        float mask = _mask.Length == 0 ? 0 : MaskAt(u, v);
        for (int c = 0; c < 3; c++)
        {
            float background = InterpolateAt(_background.Data, GridSize, GridSize, u * GridSize - .5, v * GridSize - .5, 3, c);
            // Local background determines reduction, including immediately above the skyline.
            // Feather blends exposure independently, without leaving the horizon glow untreated.
            float subtraction = Math.Max(0, background - _target) * _strength;
            int index = (y * image.Width + x) * 3 + c;
            image.Data[index] = Math.Max(0, image.Data[index] - subtraction) * (1 + mask * (_skyGain - 1));
        }
    }

    private List<int> EstimateBackground(LinearImage reference, CancellationToken token)
    {
        var valid = new List<int>();
        for (int cell = 0; cell < GridSize * GridSize; cell++)
        {
            token.ThrowIfCancellationRequested();
            var samples = SampleCell(reference, cell);
            if (samples.Count < 12)
            {
                continue;
            }
            valid.Add(cell);
            _sampleU[cell] = samples.Average(p => (p % reference.Width + .5) / reference.Width);
            _sampleV[cell] = samples.Average(p => (p / reference.Width + .5) / reference.Height);
            for (int c = 0; c < 3; c++)
            {
                var channel = samples.Select(p => reference.Data[p * 3 + c]).Order().ToArray();
                // Median rejects isolated stars and hot pixels without eroding their signal.
                _background.Data[cell * 3 + c] = channel[channel.Length / 2];
            }
        }
        return valid;
    }

    private List<int> SampleCell(LinearImage reference, int cell)
    {
        var samples = new List<int>();
        for (int sy = 0; sy < 15; sy++)
        {
            for (int sx = 0; sx < 15; sx++)
            {
                double u = (cell % GridSize + (sx + .5) / 15) / GridSize;
                double v = (cell / GridSize + (sy + .5) / 15) / GridSize;
                if (IsSky(u, v))
                {
                    int x = Math.Min(reference.Width - 1, (int)(u * reference.Width));
                    int y = Math.Min(reference.Height - 1, (int)(v * reference.Height));
                    samples.Add(y * reference.Width + x);
                }
            }
        }
        return samples;
    }

    private void ModelBackground(List<int> valid, CancellationToken token)
    {
        var samples = (float[])_background.Data.Clone();
        for (int cell = 0; cell < GridSize * GridSize; cell++)
        {
            token.ThrowIfCancellationRequested();
            double u = (cell % GridSize + .5) / GridSize, v = (cell / GridSize + .5) / GridSize;
            double Distance(int i) => Math.Pow(_sampleU[i] - u, 2) + Math.Pow(_sampleV[i] - v, 2);
            var neighbors = valid.OrderBy(Distance).Take(12).ToArray();
            // Locally weighted planes interpolate median RGB samples and extrapolate to the
            // skyline from their actual positions, without sampling protected foreground.
            var matrix = BuildPlane(neighbors, samples, u, v);
            bool solved = SolvePlane(matrix);
            for (int c = 0; c < 3; c++)
            {
                _background.Data[cell * 3 + c] = solved ? (float)Math.Max(0, matrix[0, c + 3]) : samples[neighbors[0] * 3 + c];
            }
        }
    }

    private double[,] BuildPlane(int[] neighbors, float[] samples, double u, double v)
    {
        var matrix = new double[3, 6];
        foreach (int i in neighbors)
        {
            double[] basis = [1, _sampleU[i] - u, _sampleV[i] - v];
            double weight = 1 / (basis[1] * basis[1] + basis[2] * basis[2] + .001);
            for (int row = 0; row < 3; row++)
            {
                for (int col = 0; col < 3; col++) { matrix[row, col] += weight * basis[row] * basis[col]; }
                for (int c = 0; c < 3; c++) { matrix[row, c + 3] += weight * basis[row] * samples[i * 3 + c]; }
            }
        }
        return matrix;
    }

    private static bool SolvePlane(double[,] matrix)
    {
        for (int col = 0; col < 3; col++)
        {
            int pivot = PlanePivot(matrix, col);
            if (Math.Abs(matrix[pivot, col]) < 1e-10) { return false; }
            for (int j = 0; j < 6; j++) { (matrix[col, j], matrix[pivot, j]) = (matrix[pivot, j], matrix[col, j]); }
            double divisor = matrix[col, col];
            for (int j = col; j < 6; j++) { matrix[col, j] /= divisor; }
            for (int row = 0; row < 3; row++)
            {
                if (row == col) { continue; }
                double factor = matrix[row, col];
                for (int j = col; j < 6; j++) { matrix[row, j] -= factor * matrix[col, j]; }
            }
        }
        return true;
    }

    private static int PlanePivot(double[,] matrix, int col)
    {
        int pivot = col;
        for (int row = col + 1; row < 3; row++)
        {
            if (Math.Abs(matrix[row, col]) > Math.Abs(matrix[pivot, col])) { pivot = row; }
        }
        return pivot;
    }

    private bool IsSky(double u, double v) => _skyMask[Math.Min(_skyHeight - 1, (int)(v * _skyHeight)) * _skyWidth + Math.Min(_skyWidth - 1, (int)(u * _skyWidth))] != 0;

    private float MaskAt(double u, double v) => InterpolateAt(_mask, _maskWidth, _maskHeight, Math.Clamp(u * _maskWidth - .5, 0, _maskWidth - 1), Math.Clamp(v * _maskHeight - .5, 0, _maskHeight - 1), 1, 0);

    private static float InterpolateAt(float[] data, int width, int height, double px, double py, int stride, int channel)
    {
        int x = Math.Clamp((int)px, 0, Math.Max(0, width - 2)), y = Math.Clamp((int)py, 0, Math.Max(0, height - 2));
        int right = Math.Min(x + 1, width - 1), bottom = Math.Min(y + 1, height - 1);
        float fx = (float)(px - x), fy = (float)(py - y);
        float a = data[(y * width + x) * stride + channel], b = data[(y * width + right) * stride + channel];
        float c = data[(bottom * width + x) * stride + channel], d = data[(bottom * width + right) * stride + channel];
        return (a + (b - a) * fx) * (1 - fy) + (c + (d - c) * fx) * fy;
    }
}


