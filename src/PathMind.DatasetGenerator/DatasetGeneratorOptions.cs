using System.Globalization;

namespace PathMind.DatasetGenerator;

internal sealed record DatasetGeneratorOptions(
    string GraphsPath,
    string? GraphName,
    string OutputPath,
    int ScenarioCount,
    int MinVehicles,
    int MaxVehicles,
    int TickIntervalMs,
    double MinSpeedMultiplier,
    double MaxSpeedMultiplier,
    double MaxSimulationSeconds,
    long? MaxTicks,
    int MasterSeed,
    DateTimeOffset StartTimestampUtc,
    bool ShowHelp)
{
    private static readonly StringComparer KeyComparer = StringComparer.OrdinalIgnoreCase;

    public static DatasetGeneratorOptions Parse(string[] args)
    {
        var values = ParseArguments(args);
        var showHelp = values.ContainsKey("--help") || values.ContainsKey("-h");

        var repositoryRoot = ResolveRepositoryRoot();
        var graphsPath = GetString(values, "--graphs-path")
            ?? Path.Combine(repositoryRoot, "data", "graphs");
        var timestamp = DateTimeOffset.UtcNow;
        var outputPath = GetString(values, "--output")
            ?? Path.Combine(repositoryRoot, "data", "exports", $"dataset-{timestamp:yyyyMMdd-HHmmss}");
        var scenarioCount = GetInt(values, "--scenarios", 120);
        var minVehicles = GetInt(values, "--min-vehicles", 3000);
        var maxVehicles = GetInt(values, "--max-vehicles", 5000);
        var tickIntervalMs = GetInt(values, "--tick-ms", 20);
        var minSpeedMultiplier = GetDouble(values, "--min-speed-multiplier", 60d);
        var maxSpeedMultiplier = GetDouble(values, "--max-speed-multiplier", 120d);
        var maxSimulationSeconds = GetDouble(values, "--max-sim-seconds", 1800d);
        var maxTicks = GetNullableLong(values, "--max-ticks");
        var masterSeed = GetInt(values, "--seed", 20250811);
        var startTimestampUtc = GetDateTimeOffset(values, "--start-utc", new DateTimeOffset(2025, 1, 6, 6, 0, 0, TimeSpan.Zero));
        var graphName = GetString(values, "--graph");

        if (showHelp)
        {
            return new DatasetGeneratorOptions(
                graphsPath,
                graphName,
                outputPath,
                scenarioCount,
                minVehicles,
                maxVehicles,
                tickIntervalMs,
                minSpeedMultiplier,
                maxSpeedMultiplier,
                maxSimulationSeconds,
                maxTicks,
                masterSeed,
                startTimestampUtc,
                true);
        }

        if (scenarioCount < 1)
        {
            throw new ArgumentException("`--scenarios` must be at least 1.");
        }

        if (minVehicles < 1)
        {
            throw new ArgumentException("`--min-vehicles` must be at least 1.");
        }

        if (maxVehicles < minVehicles)
        {
            throw new ArgumentException("`--max-vehicles` must be greater than or equal to `--min-vehicles`.");
        }

        if (tickIntervalMs < 20)
        {
            throw new ArgumentException("`--tick-ms` must be at least 20 because the simulator enforces that minimum.");
        }

        if (minSpeedMultiplier <= 0d || maxSpeedMultiplier <= 0d)
        {
            throw new ArgumentException("Speed multipliers must be greater than 0.");
        }

        if (maxSpeedMultiplier < minSpeedMultiplier)
        {
            throw new ArgumentException("`--max-speed-multiplier` must be greater than or equal to `--min-speed-multiplier`.");
        }

        if (maxSimulationSeconds <= 0d && (!maxTicks.HasValue || maxTicks.Value <= 0))
        {
            throw new ArgumentException("Specify a positive `--max-sim-seconds` or a positive `--max-ticks`.");
        }

        if (maxTicks.HasValue && maxTicks.Value <= 0)
        {
            throw new ArgumentException("`--max-ticks` must be greater than 0 when provided.");
        }

        return new DatasetGeneratorOptions(
            Path.GetFullPath(graphsPath),
            string.IsNullOrWhiteSpace(graphName) ? null : graphName,
            Path.GetFullPath(outputPath),
            scenarioCount,
            minVehicles,
            maxVehicles,
            tickIntervalMs,
            minSpeedMultiplier,
            maxSpeedMultiplier,
            maxSimulationSeconds,
            maxTicks,
            masterSeed,
            startTimestampUtc.ToUniversalTime(),
            false);
    }

    public ScenarioDefinition CreateScenario(Random random, int scenarioIndex)
    {
        var vehicleCount = random.Next(MinVehicles, MaxVehicles + 1);
        var speedMultiplier = MinSpeedMultiplier.Equals(MaxSpeedMultiplier)
            ? MinSpeedMultiplier
            : Math.Round(MinSpeedMultiplier + (random.NextDouble() * (MaxSpeedMultiplier - MinSpeedMultiplier)), 2);
        var scenarioSeed = random.Next(1, int.MaxValue);
        var startOffsetMinutes = random.Next(0, 7 * 24 * 60);
        var startTimestampUtc = StartTimestampUtc.AddMinutes(startOffsetMinutes);

        return new ScenarioDefinition(
            $"scenario-{scenarioIndex:D4}",
            scenarioIndex,
            vehicleCount,
            TickIntervalMs,
            speedMultiplier,
            scenarioSeed,
            MaxSimulationSeconds,
            MaxTicks,
            startTimestampUtc);
    }

    public static string GetUsage()
    {
        return """
Usage:
  dotnet run --project src\PathMind.DatasetGenerator -- [options]

Options:
  --graph <name>                   Graph name to load. Defaults to the first graph in data\graphs.
  --graphs-path <path>             Graph directory. Defaults to data\graphs under the repository root.
  --output <path>                  Output directory. Defaults to data\exports\dataset-<timestamp>.
  --scenarios <count>              Number of scenarios to generate. Default: 120
  --min-vehicles <count>           Minimum vehicles per scenario. Default: 3000
  --max-vehicles <count>           Maximum vehicles per scenario. Default: 5000
  --tick-ms <count>                Simulation tick interval in milliseconds. Default: 20
  --min-speed-multiplier <value>   Minimum speed multiplier. Default: 60
  --max-speed-multiplier <value>   Maximum speed multiplier. Default: 120
  --max-sim-seconds <value>        Stop each scenario after this many simulated seconds. Default: 1800
  --max-ticks <count>              Optional hard tick cap per scenario.
  --seed <count>                   Master random seed. Default: 20250811
  --start-utc <timestamp>          Base UTC timestamp in ISO 8601 form. Default: 2025-01-06T06:00:00Z
  --help                           Show this help text.

Output:
  graph_nodes.csv          Node metadata, fixed order, and baseline node-speed prior.
  graph_edges.csv          Edge metadata for rebuilding adjacency.
  scenario_manifest.csv    One row per generated scenario and its final capture stats.
  node_speed_matrix.csv    One row per tick with node_{{id}} columns for Colab-friendly training input.
  edge_observations.csv    Long-form per-edge observations and fuzzy features for each tick.
""";
    }

    private static Dictionary<string, string?> ParseArguments(string[] args)
    {
        var values = new Dictionary<string, string?>(KeyComparer);
        for (var index = 0; index < args.Length; index++)
        {
            var current = args[index];
            if (!current.StartsWith('-'))
            {
                throw new ArgumentException($"Unexpected value `{current}`.");
            }

            if (current is "--help" or "-h")
            {
                values[current] = null;
                continue;
            }

            if (index + 1 >= args.Length || args[index + 1].StartsWith('-'))
            {
                throw new ArgumentException($"Missing value for `{current}`.");
            }

            values[current] = args[index + 1];
            index++;
        }

        return values;
    }

    private static string? GetString(IReadOnlyDictionary<string, string?> values, string key) =>
        values.TryGetValue(key, out var value) ? value : null;

    private static int GetInt(IReadOnlyDictionary<string, string?> values, string key, int defaultValue)
    {
        if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new ArgumentException($"`{key}` must be an integer.");
    }

    private static long? GetNullableLong(IReadOnlyDictionary<string, string?> values, string key)
    {
        if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new ArgumentException($"`{key}` must be an integer.");
    }

    private static double GetDouble(IReadOnlyDictionary<string, string?> values, string key, double defaultValue)
    {
        if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw new ArgumentException($"`{key}` must be a number.");
    }

    private static DateTimeOffset GetDateTimeOffset(IReadOnlyDictionary<string, string?> values, string key, DateTimeOffset defaultValue)
    {
        if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
        {
            return defaultValue;
        }

        return DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed)
            ? parsed
            : throw new ArgumentException($"`{key}` must be an ISO 8601 timestamp.");
    }

    private static string ResolveRepositoryRoot() =>
        Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
}
