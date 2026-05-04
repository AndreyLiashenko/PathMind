using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;

namespace PathMind.ML;

public sealed class OnnxNodeTgnnPredictionService : INodeTgnnPredictionService, IDisposable
{
    private const double DefaultForecastStepSeconds = 300d;
    private const long WarmedForecastTimeStep = 1;

    private readonly IRoadGraph _graph;
    private readonly NodeTgnnModelOptions _options;
    private readonly object _syncRoot = new();
    private readonly Lazy<NodeTgnnMetadata> _metadataBundle;
    private readonly Lazy<ModelBundle> _modelBundle;
    private Dictionary<int, Edge> _edgeById = [];
    private Dictionary<int, int> _nodeIndexById = [];
    private float[] _baseSpeedsByNodeIndex = [];
    private float[] _currentSpeedsByNodeIndex = [];
    private float[,] _speedWindow = new float[0, 0];
    private DateTimeOffset[] _timestampWindow = [];
    private Dictionary<long, double[]> _predictedSpeedCacheByTimeStep = [];
    private string _lastGraphName = string.Empty;
    private DateTimeOffset? _simulationStartUtc;
    private DateTimeOffset? _lastObservationAtUtc;
    private long _lastProcessedTick;
    private int _bufferedTimesteps;
    private bool _isGraphCompatible;
    private float[,] _rolloutSpeedWindow = new float[0, 0];
    private DateTimeOffset[] _rolloutTimestampWindow = [];
    private long _lastCachedTimeStep = -1;
    private double _forecastStepSeconds = DefaultForecastStepSeconds;

    public OnnxNodeTgnnPredictionService(IRoadGraph graph, NodeTgnnModelOptions options)
    {
        _graph = graph;
        _options = options;
        _metadataBundle = new Lazy<NodeTgnnMetadata>(LoadMetadata, LazyThreadSafetyMode.ExecutionAndPublication);
        _modelBundle = new Lazy<ModelBundle>(LoadModel, LazyThreadSafetyMode.ExecutionAndPublication);
        Reset();
    }

    public bool IsModelLoaded
    {
        get
        {
            lock (_syncRoot)
            {
                return HasModelArtifacts && TryGetModelBundleUnsafe(out _);
            }
        }
    }

    public bool IsReady
    {
        get
        {
            lock (_syncRoot)
            {
                return IsModelLoaded &&
                    _isGraphCompatible &&
                    _bufferedTimesteps >= GetConfiguredWindowSizeUnsafe() &&
                    _predictedSpeedCacheByTimeStep.Count > 0;
            }
        }
    }

    public void Reset()
    {
        lock (_syncRoot)
        {
            RebuildGraphStateUnsafe();
            _simulationStartUtc = null;
            _lastObservationAtUtc = null;
            _lastProcessedTick = 0;
            _bufferedTimesteps = 0;
            _lastGraphName = string.Empty;
            ResetPredictionCacheUnsafe();
        }
    }

    public void ApplyTrafficBatch(TrafficObservationBatchMessage batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        if (!HasModelArtifacts)
        {
            return;
        }

        lock (_syncRoot)
        {
            if (batch.TickCount == 0 || batch.TickCount < _lastProcessedTick)
            {
                RebuildGraphStateUnsafe();
                _simulationStartUtc = null;
                _lastObservationAtUtc = null;
                _lastProcessedTick = 0;
                _bufferedTimesteps = 0;
                ResetPredictionCacheUnsafe();
            }

            _lastGraphName = batch.GraphName;

            if (!_isGraphCompatible)
            {
                return;
            }

            if (_simulationStartUtc is null)
            {
                _simulationStartUtc = batch.OccurredAtUtc - TimeSpan.FromSeconds(batch.ElapsedSimulationSeconds);
            }

            ApplyObservationsUnsafe(batch.Observations);

            var syntheticTimestampUtc = _simulationStartUtc.Value.AddSeconds(batch.ElapsedSimulationSeconds);
            AppendSnapshotUnsafe(syntheticTimestampUtc);
            _lastObservationAtUtc = syntheticTimestampUtc;
            _lastProcessedTick = batch.TickCount;
            ResetPredictionCacheUnsafe();

            if (_bufferedTimesteps >= GetConfiguredWindowSizeUnsafe())
            {
                try
                {
                    PopulatePredictionCacheUpToTimeStepUnsafe(WarmedForecastTimeStep);
                }
                catch (Exception) when (!TryGetModelBundleUnsafe(out _))
                {
                    ResetPredictionCacheUnsafe();
                }
            }
        }
    }

    public bool TryGetPredictedSpeedKph(int nodeId, double arrivalTimeSeconds, out double predictedSpeedKph)
    {
        lock (_syncRoot)
        {
            if (!HasModelArtifacts || !_isGraphCompatible || _bufferedTimesteps < GetConfiguredWindowSizeUnsafe())
            {
                predictedSpeedKph = 0d;
                return false;
            }

            try
            {
                var requestedTimeStep = ResolveRequestedTimeStepUnsafe(arrivalTimeSeconds);
                PopulatePredictionCacheUpToTimeStepUnsafe(requestedTimeStep);

                if (_nodeIndexById.TryGetValue(nodeId, out var nodeIndex) &&
                    _predictedSpeedCacheByTimeStep.TryGetValue(requestedTimeStep, out var cachedPrediction) &&
                    nodeIndex < cachedPrediction.Length)
                {
                    predictedSpeedKph = cachedPrediction[nodeIndex];
                    return true;
                }
            }
            catch (Exception) when (!HasModelArtifacts || !TryGetModelBundleUnsafe(out _))
            {
                predictedSpeedKph = 0d;
                return false;
            }
        }

        predictedSpeedKph = 0d;
        return false;
    }

    public NodeTgnnModelStatus GetStatus()
    {
        lock (_syncRoot)
        {
            var modelLoaded = HasModelArtifacts && TryGetModelBundleUnsafe(out _);
            var metadataLoaded = TryGetMetadataUnsafe(out var metadata);
            var featureNames = metadataLoaded ? metadata.FeatureNames : Array.Empty<string>();
            var expectedGraphName = metadataLoaded ? metadata.GraphName : string.Empty;

            return new NodeTgnnModelStatus(
                modelLoaded,
                _isGraphCompatible,
                IsReady,
                _options.ModelPath,
                _options.MetadataPath,
                expectedGraphName,
                GetConfiguredWindowSizeUnsafe(),
                _bufferedTimesteps,
                _nodeIndexById.Count,
                _lastProcessedTick,
                _lastObservationAtUtc,
                _forecastStepSeconds,
                _predictedSpeedCacheByTimeStep.Count,
                _lastCachedTimeStep,
                featureNames,
                _predictedSpeedCacheByTimeStep.TryGetValue(_lastCachedTimeStep, out var cachedPrediction)
                    ? cachedPrediction.Length
                    : 0);
        }
    }

    public void Dispose()
    {
        if (_modelBundle.IsValueCreated)
        {
            _modelBundle.Value.Session.Dispose();
        }
    }

    private void RebuildGraphStateUnsafe()
    {
        var orderedNodes = _graph.Nodes.OrderBy(node => node.Id).ToArray();
        _edgeById = _graph.Edges.ToDictionary(edge => edge.Id);
        _nodeIndexById = orderedNodes
            .Select((node, index) => new KeyValuePair<int, int>(node.Id, index))
            .ToDictionary();
        _baseSpeedsByNodeIndex = orderedNodes
            .Select(node => (float)ResolveBaseNodeSpeedKph(node.Id))
            .ToArray();
        _currentSpeedsByNodeIndex = (float[])_baseSpeedsByNodeIndex.Clone();

        var configuredWindowSize = GetConfiguredWindowSizeUnsafe();
        _speedWindow = new float[configuredWindowSize, orderedNodes.Length];
        _timestampWindow = new DateTimeOffset[configuredWindowSize];
        for (var t = 0; t < configuredWindowSize; t++)
        {
            for (var nodeIndex = 0; nodeIndex < orderedNodes.Length; nodeIndex++)
            {
                _speedWindow[t, nodeIndex] = _baseSpeedsByNodeIndex[nodeIndex];
            }
        }
        _rolloutSpeedWindow = (float[,])_speedWindow.Clone();
        _rolloutTimestampWindow = new DateTimeOffset[configuredWindowSize];

        if (!TryGetMetadataUnsafe(out var metadata))
        {
            _isGraphCompatible = false;
            return;
        }

        var metadataNodeIds = metadata.NodeIds;
        _isGraphCompatible = string.IsNullOrWhiteSpace(metadata.GraphName) ||
            orderedNodes.Select(node => node.Id).SequenceEqual(metadataNodeIds);
    }

    private double ResolveBaseNodeSpeedKph(int nodeId)
    {
        var outgoingSpeeds = _graph.Edges
            .Where(edge => edge.SourceId == nodeId)
            .Select(edge => edge.SpeedKph)
            .ToArray();
        if (outgoingSpeeds.Length > 0)
        {
            return Math.Round(outgoingSpeeds.Average(), 3);
        }

        var incomingSpeeds = _graph.Edges
            .Where(edge => edge.TargetId == nodeId)
            .Select(edge => edge.SpeedKph)
            .ToArray();
        if (incomingSpeeds.Length > 0)
        {
            return Math.Round(incomingSpeeds.Average(), 3);
        }

        return _graph.Edges.Count == 0
            ? 1d
            : Math.Round(_graph.Edges.Average(edge => edge.SpeedKph), 3);
    }

    private void ApplyObservationsUnsafe(IReadOnlyList<TrafficEdgeObservation> observations)
    {
        var aggregatedSpeedsByNodeId = new Dictionary<int, (double Total, int Count)>();
        foreach (var observation in observations)
        {
            if (!_edgeById.TryGetValue(observation.EdgeId, out var edge))
            {
                continue;
            }

            if (aggregatedSpeedsByNodeId.TryGetValue(edge.SourceId, out var current))
            {
                aggregatedSpeedsByNodeId[edge.SourceId] = (current.Total + observation.ObservedSpeedKph, current.Count + 1);
            }
            else
            {
                aggregatedSpeedsByNodeId[edge.SourceId] = (observation.ObservedSpeedKph, 1);
            }
        }

        foreach (var pair in aggregatedSpeedsByNodeId)
        {
            if (_nodeIndexById.TryGetValue(pair.Key, out var nodeIndex))
            {
                _currentSpeedsByNodeIndex[nodeIndex] = (float)Math.Round(pair.Value.Total / pair.Value.Count, 3);
            }
        }
    }

    private void AppendSnapshotUnsafe(DateTimeOffset timestampUtc)
    {
        var windowSize = _speedWindow.GetLength(0);
        var nodeCount = _speedWindow.GetLength(1);
        if (_bufferedTimesteps < windowSize)
        {
            var rowIndex = _bufferedTimesteps;
            for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                _speedWindow[rowIndex, nodeIndex] = _currentSpeedsByNodeIndex[nodeIndex];
            }

            _timestampWindow[rowIndex] = timestampUtc;
            _bufferedTimesteps++;
            return;
        }

        for (var rowIndex = 1; rowIndex < windowSize; rowIndex++)
        {
            for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                _speedWindow[rowIndex - 1, nodeIndex] = _speedWindow[rowIndex, nodeIndex];
            }

            _timestampWindow[rowIndex - 1] = _timestampWindow[rowIndex];
        }

        for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            _speedWindow[windowSize - 1, nodeIndex] = _currentSpeedsByNodeIndex[nodeIndex];
        }

        _timestampWindow[windowSize - 1] = timestampUtc;
    }

    private void ResetPredictionCacheUnsafe()
    {
        _predictedSpeedCacheByTimeStep.Clear();
        _lastCachedTimeStep = -1;
        _forecastStepSeconds = ResolveForecastStepSecondsUnsafe();
        _rolloutSpeedWindow = (float[,])_speedWindow.Clone();
        _rolloutTimestampWindow = (DateTimeOffset[])_timestampWindow.Clone();
    }

    private long ResolveRequestedTimeStepUnsafe(double arrivalTimeSeconds)
    {
        if (arrivalTimeSeconds <= 0d)
        {
            return 0;
        }

        return Math.Max(0L, (long)Math.Floor(arrivalTimeSeconds / _forecastStepSeconds));
    }

    private double ResolveForecastStepSecondsUnsafe()
    {
        var sampleCount = Math.Min(_bufferedTimesteps, _timestampWindow.Length);
        for (var index = sampleCount - 1; index > 0; index--)
        {
            var deltaSeconds = (_timestampWindow[index] - _timestampWindow[index - 1]).TotalSeconds;
            if (deltaSeconds > 0d)
            {
                return Math.Max(DefaultForecastStepSeconds, deltaSeconds);
            }
        }

        return DefaultForecastStepSeconds;
    }

    private void PopulatePredictionCacheUpToTimeStepUnsafe(long requestedTimeStep)
    {
        while (_lastCachedTimeStep < requestedTimeStep)
        {
            var nextTimeStep = _lastCachedTimeStep + 1;
            var predictedSpeeds = RunInferenceForWindowUnsafe(_rolloutSpeedWindow, _rolloutTimestampWindow);
            _predictedSpeedCacheByTimeStep[nextTimeStep] = predictedSpeeds;
            AppendPredictedSnapshotUnsafe(predictedSpeeds, ResolveNextForecastTimestampUnsafe());
            _lastCachedTimeStep = nextTimeStep;
        }
    }

    private DateTimeOffset ResolveNextForecastTimestampUnsafe()
    {
        if (_rolloutTimestampWindow.Length == 0)
        {
            return _lastObservationAtUtc ?? DateTimeOffset.UtcNow;
        }

        var lastTimestampUtc = _rolloutTimestampWindow[^1];
        if (lastTimestampUtc == default)
        {
            return (_lastObservationAtUtc ?? DateTimeOffset.UtcNow).AddSeconds(_forecastStepSeconds);
        }

        return lastTimestampUtc.AddSeconds(_forecastStepSeconds);
    }

    private void AppendPredictedSnapshotUnsafe(IReadOnlyList<double> predictedSpeedsKph, DateTimeOffset timestampUtc)
    {
        var windowSize = _rolloutSpeedWindow.GetLength(0);
        var nodeCount = _rolloutSpeedWindow.GetLength(1);
        for (var rowIndex = 1; rowIndex < windowSize; rowIndex++)
        {
            for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                _rolloutSpeedWindow[rowIndex - 1, nodeIndex] = _rolloutSpeedWindow[rowIndex, nodeIndex];
            }

            _rolloutTimestampWindow[rowIndex - 1] = _rolloutTimestampWindow[rowIndex];
        }

        for (var nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
        {
            _rolloutSpeedWindow[windowSize - 1, nodeIndex] = (float)predictedSpeedsKph[nodeIndex];
        }

        _rolloutTimestampWindow[windowSize - 1] = timestampUtc;
    }

    private double[] RunInferenceForWindowUnsafe(float[,] speedWindow, DateTimeOffset[] timestampWindow)
    {
        if (!TryGetModelBundleUnsafe(out var bundle))
        {
            throw new InvalidOperationException("The node TGNN ONNX model could not be loaded.");
        }

        var windowSize = bundle.Metadata.WindowSize;
        var nodeCount = bundle.Metadata.NodeIds.Length;
        var timestamps = timestampWindow.Take(windowSize).ToArray();
        var features = NodeTgnnFeatureBuilder.BuildWindowFeatures(
            speedWindow,
            timestamps,
            bundle.Metadata.SensorMeans,
            bundle.Metadata.SensorStds);

        var inputData = new float[windowSize * nodeCount * NodeTgnnFeatureBuilder.FeatureCount];
        features.Buffer.Span.CopyTo(inputData.AsSpan());
        var inputTensor = new DenseTensor<float>(
            new Memory<float>(inputData),
            new[] { 1, windowSize, nodeCount, NodeTgnnFeatureBuilder.FeatureCount });

        using var results = bundle.Session.Run(new[]
        {
            NamedOnnxValue.CreateFromTensor(bundle.Metadata.InputName, inputTensor)
        });

        var rawPrediction = results
            .Single(result => result.Name == bundle.Metadata.OutputName)
            .AsEnumerable<float>()
            .Take(nodeCount)
            .ToArray();

        if (rawPrediction.Length != nodeCount)
        {
            throw new InvalidOperationException(
                $"The node TGNN model returned {rawPrediction.Length} values, but {nodeCount} nodes were expected.");
        }

        return bundle.Metadata.NodeIds
            .Select((_, nodeIndex) =>
            {
                var denormalized = rawPrediction[nodeIndex] * bundle.Metadata.SensorStds[nodeIndex] + bundle.Metadata.SensorMeans[nodeIndex];
                var predictedSpeed = Math.Clamp(denormalized, 1f, 200f);
                return Math.Round((double)predictedSpeed, 3);
            })
            .ToArray();
    }

    private int GetConfiguredWindowSizeUnsafe() =>
        TryGetMetadataUnsafe(out var metadata) ? metadata.WindowSize : 12;

    private bool HasModelArtifacts =>
        File.Exists(_options.ModelPath) && File.Exists(_options.MetadataPath);

    private bool TryGetMetadataUnsafe(out NodeTgnnMetadata metadata)
    {
        if (!HasModelArtifacts)
        {
            metadata = new NodeTgnnMetadata();
            return false;
        }

        try
        {
            metadata = _metadataBundle.Value;
            return true;
        }
        catch
        {
            metadata = new NodeTgnnMetadata();
            return false;
        }
    }

    private bool TryGetModelBundleUnsafe(out ModelBundle? modelBundle)
    {
        if (!HasModelArtifacts)
        {
            modelBundle = null;
            return false;
        }

        try
        {
            modelBundle = _modelBundle.Value;
            return true;
        }
        catch
        {
            modelBundle = null;
            return false;
        }
    }

    private NodeTgnnMetadata LoadMetadata()
    {
        if (!HasModelArtifacts)
        {
            throw new InvalidOperationException("The node TGNN metadata file is not available.");
        }

        var metadata = JsonSerializer.Deserialize<NodeTgnnMetadata>(
            File.ReadAllText(_options.MetadataPath),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("The node TGNN metadata file could not be parsed.");

        if (metadata.NodeIds.Length == 0)
        {
            throw new InvalidOperationException("The node TGNN metadata does not contain node identifiers.");
        }

        if (metadata.SensorMeans.Length != metadata.NodeIds.Length || metadata.SensorStds.Length != metadata.NodeIds.Length)
        {
            throw new InvalidOperationException("The node TGNN normalization vectors must match the node count.");
        }

        return metadata;
    }

    private ModelBundle LoadModel()
    {
        if (!HasModelArtifacts)
        {
            throw new InvalidOperationException("The node TGNN ONNX model is not available.");
        }

        var metadata = _metadataBundle.Value;
        return new ModelBundle(new InferenceSession(_options.ModelPath), metadata);
    }

    private sealed record ModelBundle(InferenceSession Session, NodeTgnnMetadata Metadata);

    private sealed class NodeTgnnMetadata
    {
        public string GraphName { get; init; } = string.Empty;

        public string InputName { get; init; } = "node_features";

        public string OutputName { get; init; } = "predicted_speed_norm";

        public int WindowSize { get; init; } = 12;

        public int Horizon { get; init; } = 1;

        public string[] FeatureNames { get; init; } = [];

        public int[] NodeIds { get; init; } = [];

        public string[] NodeColumns { get; init; } = [];

        public float[] SensorMeans { get; init; } = [];

        public float[] SensorStds { get; init; } = [];
    }
}
