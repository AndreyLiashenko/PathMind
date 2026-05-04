using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IAdaptiveRuleTrainer
{
    void IngestObservations(IReadOnlyList<TrafficEdgeObservation> observations);

    void Reset();
}
