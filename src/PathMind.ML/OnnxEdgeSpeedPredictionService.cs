using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.ML;

public sealed class OnnxEdgeSpeedPredictionService : IEdgeSpeedPredictionService, IDisposable
{
    private readonly IAdaptiveEdgeWeightService _adaptiveEdgeWeightService;
    private readonly MlModelOptions _options;
    private readonly object _syncRoot = new();
    private readonly Dictionary<int, PredictedEdgeState> _predictions = [];
    private readonly Lazy<ModelBundle> _modelBundle;

    public OnnxEdgeSpeedPredictionService(IAdaptiveEdgeWeightService adaptiveEdgeWeightService, MlModelOptions options)
    {
        _adaptiveEdgeWeightService = adaptiveEdgeWeightService;
        _options = options;
        _modelBundle = new Lazy<ModelBundle>(LoadModel, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public bool IsModelLoaded => File.Exists(_options.ModelPath) && File.Exists(_options.MetadataPath);

    public PredictedEdgeState PredictForEdge(Edge edge)
    {
        if (!IsModelLoaded)
        {
            throw new InvalidOperationException("The ONNX edge-speed predictor model is not available.");
        }

        var state = _adaptiveEdgeWeightService.GetEdgeState(edge.Id);
        var featureVector = BuildFeatureVector(edge, state);
        var bundle = _modelBundle.Value;
        var predictedSpeed = Math.Max(RunInference(bundle, featureVector), 1f);
        var prediction = new PredictedEdgeState(
            edge.Id,
            edge.SpeedKph,
            state?.CurrentSpeedKph ?? edge.SpeedKph,
            Math.Round(predictedSpeed, 3),
            Math.Round(edge.LengthMeters / predictedSpeed * 3.6d, 3),
            DateTimeOffset.UtcNow);

        lock (_syncRoot)
        {
            _predictions[edge.Id] = prediction;
            return prediction;
        }
    }

    public MlModelStatus GetStatus(int limit = 25)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var featureNames = IsModelLoaded
            ? _modelBundle.Value.Metadata.FeatureNames
            : Array.Empty<string>();

        lock (_syncRoot)
        {
            var predictions = _predictions.Values
                .OrderByDescending(edge => edge.PredictedAtUtc)
                .Take(limit)
                .ToArray();

            return new MlModelStatus(
                IsModelLoaded,
                _options.ModelPath,
                _options.MetadataPath,
                featureNames,
                predictions);
        }
    }

    public void Dispose()
    {
        if (_modelBundle.IsValueCreated)
        {
            _modelBundle.Value.Session.Dispose();
        }
    }

    private static float[] BuildFeatureVector(Edge edge, AdaptiveEdgeState? adaptiveState) =>
    [
        (float)edge.SpeedKph,
        (float)(adaptiveState?.CurrentSpeedKph ?? edge.SpeedKph),
        (float)(adaptiveState?.Features.SpeedEfficiency ?? 1d),
        (float)(adaptiveState?.Features.LoadFactor ?? 0d),
        (float)(adaptiveState?.Features.TrafficTrend ?? 0d),
        (float)(edge.LengthMeters / 1000d)
    ];

    private static float RunInference(ModelBundle bundle, float[] features)
    {
        var inputTensor = new DenseTensor<float>(features, [1, features.Length]);
        using var results = bundle.Session.Run([
            NamedOnnxValue.CreateFromTensor(bundle.Metadata.InputName, inputTensor)
        ]);

        return results
            .Single(result => result.Name == bundle.Metadata.OutputName)
            .AsEnumerable<float>()
            .First();
    }

    private ModelBundle LoadModel()
    {
        if (!IsModelLoaded)
        {
            throw new InvalidOperationException("The ONNX edge-speed predictor model is not available.");
        }

        var metadata = JsonSerializer.Deserialize<ModelMetadata>(
            File.ReadAllText(_options.MetadataPath),
            new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("The ONNX metadata file could not be parsed.");

        return new ModelBundle(new InferenceSession(_options.ModelPath), metadata);
    }

    private sealed record ModelBundle(InferenceSession Session, ModelMetadata Metadata);

    private sealed class ModelMetadata
    {
        public string InputName { get; init; } = "features";

        public string OutputName { get; init; } = "predicted_speed_kph";

        public string[] FeatureNames { get; init; } = [];
    }
}
