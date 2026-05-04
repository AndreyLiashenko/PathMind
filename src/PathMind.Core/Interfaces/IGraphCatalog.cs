using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IGraphCatalog
{
    string ActiveGraphName { get; }

    IReadOnlyList<AvailableGraph> GetAvailableGraphs();

    void RefreshActiveGraph();

    AvailableGraph LoadGraph(string graphName);
}
