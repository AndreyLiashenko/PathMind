namespace PathMind.Core.Models;

public sealed record NodeTgnnModelStatus(
    bool IsModelLoaded,
    bool IsGraphCompatible,
    bool IsReady,
    string ModelPath,
    string MetadataPath,
    string ExpectedGraphName,
    int WindowSize,
    int BufferedTimesteps,
    int NodeCount,
    long LastProcessedTick,
    DateTimeOffset? LastObservationAtUtc,
    double ForecastStepSeconds,
    int CachedTimeStepCount,
    long LastCachedTimeStep,
    IReadOnlyList<string> FeatureNames,
    int PredictedNodeCount);
