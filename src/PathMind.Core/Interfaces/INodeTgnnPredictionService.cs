using PathMind.Core.Models;
using PathMind.Core.Models.Messaging;

namespace PathMind.Core.Interfaces;

public interface INodeTgnnPredictionService
{
    bool IsModelLoaded { get; }

    bool IsReady { get; }

    void Reset();

    void ApplyTrafficBatch(TrafficObservationBatchMessage batch);

    bool TryGetPredictedSpeedKph(int nodeId, double arrivalTimeSeconds, out double predictedSpeedKph);

    NodeTgnnModelStatus GetStatus();
}
