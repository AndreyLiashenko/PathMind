using PathMind.Core.Models;

namespace PathMind.FuzzyAdaptive;

public sealed class AdaptivePhaseSpaceClusterer
{
    private readonly int _dimension;
    private readonly double[] _featureWeights;
    private readonly double[] _minSigmaVector;
    private readonly double _bhattacharyyaThreshold;
    private readonly int _maxClusters;
    private readonly TimeSpan _pruneAge;
    private readonly int _minBatchSize;
    private readonly List<PhaseCluster> _clusters = [];
    private readonly Random _random = new(42);

    public AdaptivePhaseSpaceClusterer(
        int dimension = 3,
        IReadOnlyList<double>? featureWeights = null,
        IReadOnlyList<double>? minSigmaVector = null,
        double bhattacharyyaThreshold = 0.5d,
        int maxClusters = 8,
        TimeSpan? pruneAge = null,
        int minBatchSize = 6)
    {
        _dimension = dimension;
        _featureWeights = (featureWeights ?? [1d, 1d, 2.5d]).ToArray();
        _minSigmaVector = (minSigmaVector ?? [0.05d, 0.05d, 0.05d]).ToArray();
        _bhattacharyyaThreshold = bhattacharyyaThreshold;
        _maxClusters = maxClusters;
        _pruneAge = pruneAge ?? TimeSpan.FromMinutes(10);
        _minBatchSize = minBatchSize;

        if (_featureWeights.Length != _dimension || _minSigmaVector.Length != _dimension)
        {
            throw new InvalidOperationException("Adaptive clusterer vectors must match the configured feature dimension.");
        }
    }

    public IReadOnlyList<double> FeatureWeights => _featureWeights;

    public void Reset() => _clusters.Clear();

    public void UpdateBatch(IReadOnlyList<FuzzyFeatureVector> observations)
    {
        ArgumentNullException.ThrowIfNull(observations);
        if (observations.Count == 0)
        {
            return;
        }

        var points = observations
            .Select(features => features.AsArray().ToArray())
            .ToArray();

        if (_clusters.Count == 0 && points.Length == 1)
        {
            CreateNewCluster(points[0], _minSigmaVector.ToArray(), 1d);
            return;
        }

        if (points.Length < _minBatchSize)
        {
            IntegrateMicroCluster(CreateMicroCluster(points));
            PruneClusters(force: false);
            return;
        }

        var weightedPoints = points
            .Select(ApplyFeatureWeights)
            .ToArray();

        var bestClusterCount = FindOptimalClusterCount(weightedPoints, maxClusterCount: 5);
        var kMeans = RunKMeans(weightedPoints, bestClusterCount);

        for (var clusterIndex = 0; clusterIndex < bestClusterCount; clusterIndex++)
        {
            var memberIndexes = Enumerable.Range(0, points.Length)
                .Where(index => kMeans.Assignments[index] == clusterIndex)
                .ToArray();
            if (memberIndexes.Length == 0)
            {
                continue;
            }

            var memberPoints = memberIndexes
                .Select(index => points[index])
                .ToArray();
            IntegrateMicroCluster(CreateMicroCluster(memberPoints));
        }

        PruneClusters(force: false);
    }

    public IReadOnlyList<AdaptiveFuzzyRule> ExportRules() =>
        _clusters
            .OrderByDescending(cluster => cluster.Weight)
            .Select((cluster, index) => new AdaptiveFuzzyRule(
                index + 1,
                cluster.Center.ToArray(),
                cluster.Sigma.ToArray(),
                Math.Clamp(cluster.Alpha, 0.01d, 0.99d),
                Math.Round(cluster.Weight, 3)))
            .ToArray();

    private MicroCluster CreateMicroCluster(IReadOnlyList<double[]> points)
    {
        var center = new double[_dimension];
        for (var index = 0; index < _dimension; index++)
        {
            center[index] = points.Average(point => point[index]);
        }

        var sigma = new double[_dimension];
        for (var index = 0; index < _dimension; index++)
        {
            var variance = points.Sum(point => Math.Pow(point[index] - center[index], 2d)) / Math.Max(points.Count, 1);
            sigma[index] = Math.Max(Math.Sqrt(variance), _minSigmaVector[index]);
        }

        return new MicroCluster(center, sigma, points.Count);
    }

    private void IntegrateMicroCluster(MicroCluster microCluster)
    {
        if (_clusters.Count == 0)
        {
            CreateNewCluster(microCluster.Center, microCluster.Sigma, microCluster.Weight);
            return;
        }

        var bestCluster = _clusters
            .Select((cluster, index) => new
            {
                Index = index,
                Distance = ComputePooledDistance(cluster.Center, cluster.Sigma, microCluster.Center, microCluster.Sigma)
            })
            .OrderBy(result => result.Distance)
            .First();

        if (TryGetMergedCluster(_clusters[bestCluster.Index], microCluster, out var mergedCluster))
        {
            _clusters[bestCluster.Index] = mergedCluster;
            return;
        }

        CreateNewCluster(microCluster.Center, microCluster.Sigma, microCluster.Weight);
    }

    private bool TryGetMergedCluster(PhaseCluster existingCluster, MicroCluster microCluster, out PhaseCluster mergedCluster)
    {
        var sumVariance = new double[_dimension];
        for (var index = 0; index < _dimension; index++)
        {
            var variance1 = existingCluster.Sigma[index] * existingCluster.Sigma[index];
            var variance2 = microCluster.Sigma[index] * microCluster.Sigma[index];
            sumVariance[index] = variance1 + variance2 + 1e-9d;
        }

        var newCenter = new double[_dimension];
        var newSigma = new double[_dimension];
        double bcScore = 1d;

        for (var index = 0; index < _dimension; index++)
        {
            var variance1 = existingCluster.Sigma[index] * existingCluster.Sigma[index];
            var variance2 = microCluster.Sigma[index] * microCluster.Sigma[index];
            var denominator = sumVariance[index];

            newCenter[index] = ((existingCluster.Center[index] * variance2) + (microCluster.Center[index] * variance1)) / denominator;

            var newVariance = (2d * variance1 * variance2) / denominator;
            newSigma[index] = Math.Max(Math.Sqrt(newVariance), _minSigmaVector[index]);

            var sizeTerm = Math.Sqrt((2d * existingCluster.Sigma[index] * microCluster.Sigma[index]) / denominator);
            var weightedDifference = (existingCluster.Center[index] - microCluster.Center[index]) * _featureWeights[index];
            var distanceTerm = Math.Exp(-(weightedDifference * weightedDifference) / (4d * denominator));
            bcScore *= sizeTerm * distanceTerm;
        }

        if (bcScore <= _bhattacharyyaThreshold)
        {
            mergedCluster = existingCluster;
            return false;
        }

        var instability = _bhattacharyyaThreshold >= 1d
            ? 0d
            : Math.Clamp((1d - bcScore) / (1d - _bhattacharyyaThreshold), 0d, 1d);

        mergedCluster = existingCluster with
        {
            Center = newCenter,
            Sigma = newSigma,
            Alpha = Math.Max(instability, 0.01d),
            Weight = existingCluster.Weight + microCluster.Weight,
            LastSeenUtc = DateTimeOffset.UtcNow,
            MergeCount = existingCluster.MergeCount + 1
        };

        return true;
    }

    private void CreateNewCluster(IReadOnlyList<double> center, IReadOnlyList<double> sigma, double weight)
    {
        if (_clusters.Count >= _maxClusters)
        {
            PruneClusters(force: true);
            if (_clusters.Count >= _maxClusters)
            {
                return;
            }
        }

        _clusters.Add(new PhaseCluster(
            center.ToArray(),
            sigma.Select((value, index) => Math.Max(value, _minSigmaVector[index])).ToArray(),
            weight,
            0.5d,
            DateTimeOffset.UtcNow,
            0));
    }

    private void PruneClusters(bool force)
    {
        if (_clusters.Count <= 1)
        {
            return;
        }

        var survivors = _clusters
            .OrderByDescending(cluster => cluster.Weight)
            .Where((cluster, index) =>
            {
                if (force)
                {
                    return index < _maxClusters - 1;
                }

                return DateTimeOffset.UtcNow - cluster.LastSeenUtc < _pruneAge;
            })
            .ToList();

        if (survivors.Count == 0)
        {
            survivors.Add(_clusters.OrderByDescending(cluster => cluster.Weight).First());
        }

        _clusters.Clear();
        _clusters.AddRange(survivors);
    }

    private int FindOptimalClusterCount(IReadOnlyList<double[]> weightedPoints, int maxClusterCount)
    {
        var sampleCount = weightedPoints.Count;
        var limit = Math.Min(maxClusterCount, sampleCount / 10 + 1);
        if (limit < 2)
        {
            return 1;
        }

        var sse = new List<double>(limit);
        for (var clusterCount = 1; clusterCount <= limit; clusterCount++)
        {
            sse.Add(RunKMeans(weightedPoints, clusterCount, maxIterations: 10, runs: 1).Inertia);
        }

        if (sse[0] <= 1e-9d)
        {
            return 1;
        }

        var first = (x: 0d, y: NormalizeValue(sse[0], sse.Min(), sse.Max()));
        var last = (x: 1d, y: NormalizeValue(sse[^1], sse.Min(), sse.Max()));
        var lineDx = last.x - first.x;
        var lineDy = last.y - first.y;
        var lineNormSquared = (lineDx * lineDx) + (lineDy * lineDy);

        var bestIndex = 0;
        var maxDistance = double.MinValue;

        for (var index = 0; index < limit; index++)
        {
            var x = NormalizeValue(index + 1, 1, limit);
            var y = NormalizeValue(sse[index], sse.Min(), sse.Max());
            var px = x - first.x;
            var py = y - first.y;
            var projection = lineNormSquared <= 1e-9d
                ? 0d
                : ((px * lineDx) + (py * lineDy)) / lineNormSquared;
            var projectedX = first.x + (projection * lineDx);
            var projectedY = first.y + (projection * lineDy);
            var distance = Math.Sqrt(Math.Pow(x - projectedX, 2d) + Math.Pow(y - projectedY, 2d));
            if (distance > maxDistance)
            {
                maxDistance = distance;
                bestIndex = index;
            }
        }

        var reductionRatio = (sse[0] - sse[^1]) / Math.Max(sse[0], 1e-9d);
        return reductionRatio < 0.15d ? 1 : bestIndex + 1;
    }

    private KMeansResult RunKMeans(IReadOnlyList<double[]> weightedPoints, int clusterCount, int maxIterations = 20, int runs = 3)
    {
        clusterCount = Math.Clamp(clusterCount, 1, weightedPoints.Count);
        KMeansResult? best = null;
        for (var runIndex = 0; runIndex < runs; runIndex++)
        {
            var centroids = InitializeCentroids(weightedPoints, clusterCount);
            var assignments = new int[weightedPoints.Count];

            for (var iteration = 0; iteration < maxIterations; iteration++)
            {
                var changed = AssignPoints(weightedPoints, centroids, assignments);
                centroids = RecomputeCentroids(weightedPoints, assignments, clusterCount, centroids);
                if (!changed)
                {
                    break;
                }
            }

            var inertia = ComputeInertia(weightedPoints, centroids, assignments);
            var result = new KMeansResult(assignments, centroids, inertia);
            if (best is null || result.Inertia < best.Inertia)
            {
                best = result;
            }
        }

        return best!;
    }

    private double[][] InitializeCentroids(IReadOnlyList<double[]> points, int clusterCount)
    {
        var centroids = new List<double[]>(clusterCount)
        {
            points[_random.Next(points.Count)].ToArray()
        };

        while (centroids.Count < clusterCount)
        {
            var distances = points
                .Select(point => centroids.Min(centroid => SquaredDistance(point, centroid)))
                .ToArray();
            var totalDistance = distances.Sum();
            if (totalDistance <= 1e-9d)
            {
                centroids.Add(points[_random.Next(points.Count)].ToArray());
                continue;
            }

            var threshold = _random.NextDouble() * totalDistance;
            var cumulative = 0d;
            for (var index = 0; index < points.Count; index++)
            {
                cumulative += distances[index];
                if (cumulative >= threshold)
                {
                    centroids.Add(points[index].ToArray());
                    break;
                }
            }
        }

        return centroids.ToArray();
    }

    private bool AssignPoints(IReadOnlyList<double[]> points, IReadOnlyList<double[]> centroids, int[] assignments)
    {
        var changed = false;
        for (var pointIndex = 0; pointIndex < points.Count; pointIndex++)
        {
            var bestIndex = 0;
            var bestDistance = double.MaxValue;
            for (var centroidIndex = 0; centroidIndex < centroids.Count; centroidIndex++)
            {
                var distance = SquaredDistance(points[pointIndex], centroids[centroidIndex]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = centroidIndex;
                }
            }

            if (assignments[pointIndex] != bestIndex)
            {
                assignments[pointIndex] = bestIndex;
                changed = true;
            }
        }

        return changed;
    }

    private double[][] RecomputeCentroids(IReadOnlyList<double[]> points, int[] assignments, int clusterCount, IReadOnlyList<double[]> fallbackCentroids)
    {
        var sums = Enumerable.Range(0, clusterCount)
            .Select(_ => new double[_dimension])
            .ToArray();
        var counts = new int[clusterCount];

        for (var pointIndex = 0; pointIndex < points.Count; pointIndex++)
        {
            var assignment = assignments[pointIndex];
            counts[assignment]++;
            for (var dimension = 0; dimension < _dimension; dimension++)
            {
                sums[assignment][dimension] += points[pointIndex][dimension];
            }
        }

        for (var clusterIndex = 0; clusterIndex < clusterCount; clusterIndex++)
        {
            if (counts[clusterIndex] == 0)
            {
                sums[clusterIndex] = fallbackCentroids[clusterIndex].ToArray();
                continue;
            }

            for (var dimension = 0; dimension < _dimension; dimension++)
            {
                sums[clusterIndex][dimension] /= counts[clusterIndex];
            }
        }

        return sums;
    }

    private static double ComputeInertia(IReadOnlyList<double[]> points, IReadOnlyList<double[]> centroids, IReadOnlyList<int> assignments)
    {
        double inertia = 0d;
        for (var pointIndex = 0; pointIndex < points.Count; pointIndex++)
        {
            inertia += SquaredDistance(points[pointIndex], centroids[assignments[pointIndex]]);
        }

        return inertia;
    }

    private double[] ApplyFeatureWeights(IReadOnlyList<double> point)
    {
        var weighted = new double[_dimension];
        for (var index = 0; index < _dimension; index++)
        {
            weighted[index] = point[index] * _featureWeights[index];
        }

        return weighted;
    }

    private double ComputePooledDistance(
        IReadOnlyList<double> leftCenter,
        IReadOnlyList<double> leftSigma,
        IReadOnlyList<double> rightCenter,
        IReadOnlyList<double> rightSigma)
    {
        double distance = 0d;
        for (var index = 0; index < _dimension; index++)
        {
            var diff = (rightCenter[index] - leftCenter[index]) * _featureWeights[index];
            var denominator = Math.Pow(leftSigma[index], 2d) + Math.Pow(rightSigma[index], 2d) + 1e-9d;
            distance += (diff * diff) / denominator;
        }

        return distance;
    }

    private static double NormalizeValue(double value, double min, double max) =>
        max - min <= 1e-9d ? 0d : (value - min) / (max - min);

    private static double SquaredDistance(IReadOnlyList<double> left, IReadOnlyList<double> right)
    {
        double distance = 0d;
        for (var index = 0; index < left.Count; index++)
        {
            var diff = left[index] - right[index];
            distance += diff * diff;
        }

        return distance;
    }

    private sealed record MicroCluster(double[] Center, double[] Sigma, double Weight);

    private sealed record KMeansResult(int[] Assignments, double[][] Centroids, double Inertia);

    private sealed record PhaseCluster(
        double[] Center,
        double[] Sigma,
        double Weight,
        double Alpha,
        DateTimeOffset LastSeenUtc,
        int MergeCount);
}
