using System.Globalization;
using System.Text;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.DatasetGenerator;

internal sealed class DatasetWriter : IDisposable
{
    private readonly IReadOnlyList<Node> _orderedNodes;
    private readonly IReadOnlyDictionary<int, Edge> _edgeById;
    private readonly StreamWriter _scenarioWriter;
    private readonly StreamWriter _nodeMatrixWriter;
    private readonly StreamWriter _edgeObservationWriter;

    public DatasetWriter(
        string outputPath,
        string graphName,
        IRoadGraph graph,
        IReadOnlyDictionary<int, double> baseNodeSpeedByNodeId)
    {
        Directory.CreateDirectory(outputPath);

        _orderedNodes = graph.Nodes.OrderBy(node => node.Id).ToArray();
        _edgeById = graph.Edges.ToDictionary(edge => edge.Id);
        _scenarioWriter = CreateWriter(Path.Combine(outputPath, "scenario_manifest.csv"));
        _nodeMatrixWriter = CreateWriter(Path.Combine(outputPath, "node_speed_matrix.csv"));
        _edgeObservationWriter = CreateWriter(Path.Combine(outputPath, "edge_observations.csv"));

        WriteGraphNodes(Path.Combine(outputPath, "graph_nodes.csv"), graphName, baseNodeSpeedByNodeId);
        WriteGraphEdges(Path.Combine(outputPath, "graph_edges.csv"), graphName, graph);
        WriteScenarioHeader();
        WriteNodeMatrixHeader();
        WriteEdgeObservationHeader();
    }

    public void WriteScenarioSummary(ScenarioDefinition scenario, SimulationSnapshot snapshot)
    {
        var values = new[]
        {
            scenario.ScenarioId,
            snapshot.GraphName,
            scenario.VehicleCount.ToString(CultureInfo.InvariantCulture),
            scenario.TickIntervalMs.ToString(CultureInfo.InvariantCulture),
            scenario.SpeedMultiplier.ToString("0.##", CultureInfo.InvariantCulture),
            scenario.RandomSeed.ToString(CultureInfo.InvariantCulture),
            scenario.MaxSimulationSeconds.ToString("0.##", CultureInfo.InvariantCulture),
            scenario.MaxTicks?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
            scenario.StartTimestampUtc.ToString("O", CultureInfo.InvariantCulture),
            snapshot.TickCount.ToString(CultureInfo.InvariantCulture),
            snapshot.ElapsedSimulationSeconds.ToString("0.##", CultureInfo.InvariantCulture),
            snapshot.VehicleCount.ToString(CultureInfo.InvariantCulture),
            snapshot.CompletedVehicleCount.ToString(CultureInfo.InvariantCulture)
        };

        _scenarioWriter.WriteLine(ToCsvRow(values));
    }

    public void WriteNodeSpeedRow(
        ScenarioDefinition scenario,
        long tickCount,
        double elapsedSimulationSeconds,
        DateTimeOffset timestampUtc,
        NodeSpeedState nodeSpeedState)
    {
        var values = new List<string>(_orderedNodes.Count + 4)
        {
            scenario.ScenarioId,
            tickCount.ToString(CultureInfo.InvariantCulture),
            elapsedSimulationSeconds.ToString("0.##", CultureInfo.InvariantCulture),
            timestampUtc.ToString("O", CultureInfo.InvariantCulture)
        };

        values.AddRange(_orderedNodes.Select(node => nodeSpeedState.GetCurrentSpeed(node.Id).ToString("0.###", CultureInfo.InvariantCulture)));
        _nodeMatrixWriter.WriteLine(ToCsvRow(values));
    }

    public void WriteEdgeObservations(
        ScenarioDefinition scenario,
        DateTimeOffset timestampUtc,
        IReadOnlyList<TrafficEdgeObservation> observations,
        long tickCount,
        double elapsedSimulationSeconds)
    {
        foreach (var observation in observations)
        {
            if (!_edgeById.TryGetValue(observation.EdgeId, out var edge))
            {
                continue;
            }

            var values = new[]
            {
                scenario.ScenarioId,
                tickCount.ToString(CultureInfo.InvariantCulture),
                elapsedSimulationSeconds.ToString("0.##", CultureInfo.InvariantCulture),
                timestampUtc.ToString("O", CultureInfo.InvariantCulture),
                edge.Id.ToString(CultureInfo.InvariantCulture),
                edge.SourceId.ToString(CultureInfo.InvariantCulture),
                edge.TargetId.ToString(CultureInfo.InvariantCulture),
                observation.ObservedSpeedKph.ToString("0.###", CultureInfo.InvariantCulture),
                observation.Features.SpeedEfficiency.ToString("0.####", CultureInfo.InvariantCulture),
                observation.Features.LoadFactor.ToString("0.####", CultureInfo.InvariantCulture),
                observation.Features.TrafficTrend.ToString("0.####", CultureInfo.InvariantCulture)
            };

            _edgeObservationWriter.WriteLine(ToCsvRow(values));
        }
    }

    public void Dispose()
    {
        _scenarioWriter.Dispose();
        _nodeMatrixWriter.Dispose();
        _edgeObservationWriter.Dispose();
    }

    private void WriteGraphNodes(string filePath, string graphName, IReadOnlyDictionary<int, double> baseNodeSpeedByNodeId)
    {
        using var writer = CreateWriter(filePath);
        writer.WriteLine("graph_name,node_index,node_id,node_column_name,node_name,latitude,longitude,base_speed_kph");

        for (var index = 0; index < _orderedNodes.Count; index++)
        {
            var node = _orderedNodes[index];
            var values = new[]
            {
                graphName,
                index.ToString(CultureInfo.InvariantCulture),
                node.Id.ToString(CultureInfo.InvariantCulture),
                GetNodeColumnName(node.Id),
                node.Name,
                node.Coordinate.Latitude.ToString("0.######", CultureInfo.InvariantCulture),
                node.Coordinate.Longitude.ToString("0.######", CultureInfo.InvariantCulture),
                baseNodeSpeedByNodeId[node.Id].ToString("0.###", CultureInfo.InvariantCulture)
            };

            writer.WriteLine(ToCsvRow(values));
        }
    }

    private void WriteGraphEdges(string filePath, string graphName, IRoadGraph graph)
    {
        using var writer = CreateWriter(filePath);
        writer.WriteLine("graph_name,edge_id,source_id,target_id,source_column_name,target_column_name,length_meters,base_speed_kph,road_class");

        foreach (var edge in graph.Edges.OrderBy(edge => edge.Id))
        {
            var values = new[]
            {
                graphName,
                edge.Id.ToString(CultureInfo.InvariantCulture),
                edge.SourceId.ToString(CultureInfo.InvariantCulture),
                edge.TargetId.ToString(CultureInfo.InvariantCulture),
                GetNodeColumnName(edge.SourceId),
                GetNodeColumnName(edge.TargetId),
                edge.LengthMeters.ToString("0.###", CultureInfo.InvariantCulture),
                edge.SpeedKph.ToString("0.###", CultureInfo.InvariantCulture),
                edge.RoadClass
            };

            writer.WriteLine(ToCsvRow(values));
        }
    }

    private void WriteScenarioHeader()
    {
        _scenarioWriter.WriteLine("scenario_id,graph_name,vehicle_count,tick_interval_ms,speed_multiplier,random_seed,planned_max_simulation_seconds,planned_max_ticks,start_timestamp_utc,captured_ticks,captured_elapsed_simulation_seconds,captured_vehicle_count,completed_vehicle_count");
    }

    private void WriteNodeMatrixHeader()
    {
        var header = new List<string>(_orderedNodes.Count + 4)
        {
            "scenario_id",
            "tick_count",
            "elapsed_simulation_seconds",
            "timestamp_utc"
        };

        header.AddRange(_orderedNodes.Select(node => GetNodeColumnName(node.Id)));
        _nodeMatrixWriter.WriteLine(ToCsvRow(header));
    }

    private void WriteEdgeObservationHeader()
    {
        _edgeObservationWriter.WriteLine("scenario_id,tick_count,elapsed_simulation_seconds,timestamp_utc,edge_id,source_id,target_id,observed_speed_kph,speed_efficiency,load_factor,traffic_trend");
    }

    private static StreamWriter CreateWriter(string filePath) =>
        new(filePath, append: false, Encoding.UTF8)
        {
            AutoFlush = true
        };

    private static string GetNodeColumnName(int nodeId) => $"node_{nodeId}";

    private static string ToCsvRow(IEnumerable<string> values) =>
        string.Join(",", values.Select(EscapeCsv));

    private static string EscapeCsv(string value)
    {
        if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\n') && !value.Contains('\r'))
        {
            return value;
        }

        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
