namespace PathMind.Api.DTOs;

public sealed record NodeTgnnModelStatusDto(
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
