using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IEdgeSpeedPredictionService
{
    bool IsModelLoaded { get; }

    PredictedEdgeState PredictForEdge(Edge edge);

    MlModelStatus GetStatus(int limit = 25);
}
