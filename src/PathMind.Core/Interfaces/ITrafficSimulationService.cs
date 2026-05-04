using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface ITrafficSimulationService
{
    SimulationSnapshot Start(SimulationStartOptions options);

    SimulationSnapshot Stop();

    SimulationSnapshot GetStatus();
}
