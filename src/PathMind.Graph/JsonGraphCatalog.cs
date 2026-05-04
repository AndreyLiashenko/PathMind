using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Graph;

public sealed class JsonGraphCatalog : IRoadGraph, IGraphCatalog
{
    private const string ActiveGraphStateFileName = ".active-graph";
    private readonly string _graphsRootPath;
    private readonly string _activeGraphStatePath;
    private readonly JsonRoadGraphLoader _loader;
    private readonly object _syncRoot = new();
    private CsrGraph _currentGraph;
    private string _activeGraphName = string.Empty;

    public JsonGraphCatalog(string graphsRootPath, string? defaultGraphName, JsonRoadGraphLoader loader)
    {
        _graphsRootPath = graphsRootPath;
        _activeGraphStatePath = Path.Combine(_graphsRootPath, ActiveGraphStateFileName);
        _loader = loader;

        if (!Directory.Exists(_graphsRootPath))
        {
            throw new DirectoryNotFoundException(
                $"Graph directory '{_graphsRootPath}' was not found.");
        }

        var availableGraphs = GetAvailableGraphAssets(activeGraphName: null);
        if (availableGraphs.Count == 0)
        {
            throw new InvalidOperationException(
                $"Graph directory '{_graphsRootPath}' does not contain any '*.json' graphs.");
        }

        var persistedGraphName = ReadPersistedActiveGraphName();
        var initialGraphName = !string.IsNullOrWhiteSpace(persistedGraphName)
            ? persistedGraphName
            : !string.IsNullOrWhiteSpace(defaultGraphName)
                ? defaultGraphName
                : availableGraphs[0].Metadata.Name;

        lock (_syncRoot)
        {
            LoadGraphCore(initialGraphName, persistActiveGraph: false);
        }
    }

    public string ActiveGraphName
    {
        get
        {
            lock (_syncRoot)
            {
                return _activeGraphName;
            }
        }
    }

    public IReadOnlyList<Node> Nodes => _currentGraph.Nodes;

    public IReadOnlyList<Edge> Edges => _currentGraph.Edges;

    public IReadOnlyList<AvailableGraph> GetAvailableGraphs() =>
        GetAvailableGraphAssets(ActiveGraphName)
            .Select(asset => asset.Metadata)
            .OrderBy(graph => graph.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public void RefreshActiveGraph()
    {
        lock (_syncRoot)
        {
            var persistedGraphName = ReadPersistedActiveGraphName();
            if (string.IsNullOrWhiteSpace(persistedGraphName)
                || string.Equals(persistedGraphName, _activeGraphName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            LoadGraphCore(persistedGraphName, persistActiveGraph: false);
        }
    }

    public AvailableGraph LoadGraph(string graphName)
    {
        lock (_syncRoot)
        {
            return LoadGraphCore(graphName, persistActiveGraph: true);
        }
    }

    public bool ContainsNode(int nodeId) => _currentGraph.ContainsNode(nodeId);

    public Node GetNode(int nodeId) => _currentGraph.GetNode(nodeId);

    public Edge GetEdgeByIndex(int edgeIndex) => _currentGraph.GetEdgeByIndex(edgeIndex);

    public IReadOnlyList<int> GetOutgoingEdgeIndices(int nodeId) => _currentGraph.GetOutgoingEdgeIndices(nodeId);

    public GraphStats GetStats() => _currentGraph.GetStats();

    private AvailableGraph LoadGraphCore(string graphName, bool persistActiveGraph)
    {
        var assets = GetAvailableGraphAssets(activeGraphName: graphName);
        var matchingGraph = assets.FirstOrDefault(asset =>
            string.Equals(asset.Metadata.Name, graphName, StringComparison.OrdinalIgnoreCase));

        if (matchingGraph is null)
        {
            throw new KeyNotFoundException(
                $"Graph '{graphName}' was not found in '{_graphsRootPath}'.");
        }

        _currentGraph = matchingGraph.Graph;
        _activeGraphName = matchingGraph.Metadata.Name;

        if (persistActiveGraph)
        {
            PersistActiveGraphName(_activeGraphName);
        }

        return matchingGraph.Metadata with { IsActive = true };
    }

    private string? ReadPersistedActiveGraphName()
    {
        try
        {
            if (!File.Exists(_activeGraphStatePath))
            {
                return null;
            }

            var graphName = File.ReadAllText(_activeGraphStatePath).Trim();
            return string.IsNullOrWhiteSpace(graphName) ? null : graphName;
        }
        catch
        {
            return null;
        }
    }

    private void PersistActiveGraphName(string graphName)
    {
        Directory.CreateDirectory(_graphsRootPath);
        File.WriteAllText(_activeGraphStatePath, graphName);
    }

    private List<JsonRoadGraphLoader.LoadedGraphAsset> GetAvailableGraphAssets(string? activeGraphName)
    {
        var files = Directory.EnumerateFiles(_graphsRootPath, "*.json", SearchOption.TopDirectoryOnly)
            .OrderBy(filePath => filePath, StringComparer.OrdinalIgnoreCase);

        var assets = new List<JsonRoadGraphLoader.LoadedGraphAsset>();
        foreach (var filePath in files)
        {
            assets.Add(_loader.Load(filePath, activeGraphName));
        }

        return assets;
    }
}
