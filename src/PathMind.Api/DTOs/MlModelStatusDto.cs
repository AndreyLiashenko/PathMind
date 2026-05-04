namespace PathMind.Api.DTOs;

public sealed record MlModelStatusDto(
    bool IsModelLoaded,
    string ModelPath,
    string MetadataPath,
    IReadOnlyList<string> FeatureNames,
    IReadOnlyList<PredictedEdgeStateDto> Edges);
