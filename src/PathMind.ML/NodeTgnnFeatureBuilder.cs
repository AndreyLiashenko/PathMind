using Microsoft.ML.OnnxRuntime.Tensors;

namespace PathMind.ML;

public static class NodeTgnnFeatureBuilder
{
    public const int FeatureCount = 6;

    public static DenseTensor<float> BuildWindowFeatures(
        float[,] rawSpeeds,
        DateTimeOffset[] timestamps,
        float[] sensorMeans,
        float[] sensorStds)
    {
        ArgumentNullException.ThrowIfNull(timestamps);
        ArgumentNullException.ThrowIfNull(sensorMeans);
        ArgumentNullException.ThrowIfNull(sensorStds);

        var windowSize = rawSpeeds.GetLength(0);
        var nodeCount = rawSpeeds.GetLength(1);

        if (timestamps.Length != windowSize)
        {
            throw new ArgumentException("The TGNN timestamp window length must match the raw speed window.");
        }

        if (sensorMeans.Length != nodeCount || sensorStds.Length != nodeCount)
        {
            throw new ArgumentException("The TGNN normalization vectors must match the node count.");
        }

        var features = new DenseTensor<float>([windowSize, nodeCount, FeatureCount]);
        var speedNorm = new float[windowSize, nodeCount];

        for (var t = 0; t < windowSize; t++)
        {
            for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                var std = Math.Abs(sensorStds[nodeIndex]) < 1e-6f ? 1f : sensorStds[nodeIndex];
                var normalizedSpeed = (rawSpeeds[t, nodeIndex] - sensorMeans[nodeIndex]) / std;
                speedNorm[t, nodeIndex] = normalizedSpeed;
                features[t, nodeIndex, 0] = normalizedSpeed;
            }

            var timestampUtc = timestamps[t].ToUniversalTime();
            var secondsSinceMidnight = (float)timestampUtc.TimeOfDay.TotalSeconds;
            var timeOfDayFraction = secondsSinceMidnight / 86_400f;
            var dayOfWeekIndex = ((int)timestampUtc.DayOfWeek + 6) % 7;
            var dayOfWeekFraction = dayOfWeekIndex / 7f;

            var todSin = MathF.Sin(2f * MathF.PI * timeOfDayFraction);
            var todCos = MathF.Cos(2f * MathF.PI * timeOfDayFraction);
            var dowSin = MathF.Sin(2f * MathF.PI * dayOfWeekFraction);
            var dowCos = MathF.Cos(2f * MathF.PI * dayOfWeekFraction);

            for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                features[t, nodeIndex, 1] = todSin;
                features[t, nodeIndex, 2] = todCos;
                features[t, nodeIndex, 3] = dowSin;
                features[t, nodeIndex, 4] = dowCos;
                features[t, nodeIndex, 5] = t == 0
                    ? 0f
                    : speedNorm[t, nodeIndex] - speedNorm[t - 1, nodeIndex];
            }
        }

        return features;
    }
}
