namespace PathMind.Core.Models;

public sealed record MlModelStatus(
    bool IsModelLoaded,
    string ModelPath,
    string MetadataPath,
    IReadOnlyList<string> FeatureNames,
    IReadOnlyList<PredictedEdgeState> Edges);
