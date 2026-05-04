using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using PathMind.Core.Models;

namespace PathMind.Graph;

public sealed class OsmGraphImportService
{
    private static readonly JsonSerializerOptions JsonSerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private static readonly Regex NumericPattern = new(@"-?\d+(?:[.,]\d+)?", RegexOptions.Compiled);

    private readonly GraphStorageOptions _storageOptions;
    private readonly JsonRoadGraphLoader _loader;

    public OsmGraphImportService(GraphStorageOptions storageOptions, JsonRoadGraphLoader loader)
    {
        _storageOptions = storageOptions;
        _loader = loader;
    }

    public async Task<ImportedGraphAsset> ImportAsync(
        Stream stream,
        string originalFileName,
        GraphImportOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        Directory.CreateDirectory(_storageOptions.RootPath);

        var document = XDocument.Load(stream, LoadOptions.None);
        var importedGraph = ParseDocument(document, originalFileName, options);
        var uniqueName = EnsureUniqueGraphName(importedGraph.Name);
        var persistedGraph = importedGraph with
        {
            Name = uniqueName,
            DisplayName = string.IsNullOrWhiteSpace(importedGraph.DisplayName) ? HumanizeSlug(uniqueName) : importedGraph.DisplayName
        };

        var filePath = Path.Combine(_storageOptions.RootPath, $"{uniqueName}.json");
        await using (var fileStream = File.Create(filePath))
        {
            await JsonSerializer.SerializeAsync(
                fileStream,
                ToGraphFileDocument(persistedGraph),
                JsonSerializerOptions,
                cancellationToken);
        }

        var loadedGraph = _loader.Load(filePath, persistedGraph.Name);
        return new ImportedGraphAsset(filePath, loadedGraph.Metadata);
    }

    public sealed record ImportedGraphAsset(string FilePath, AvailableGraph Metadata);

    private ImportedGraphDocument ParseDocument(XDocument document, string originalFileName, GraphImportOptions options)
    {
        var root = document.Root ?? throw new InvalidOperationException("The uploaded graph file is empty.");
        var sourceName = Path.GetFileNameWithoutExtension(originalFileName);

        return root.Name.LocalName.ToLowerInvariant() switch
        {
            "osm" => ParseOsm(document, sourceName, options),
            "graphml" => ParseGraphMl(document, sourceName, options),
            _ => throw new NotSupportedException("Only .osm/.xml OSM files and .graphml files are supported.")
        };
    }

    private ImportedGraphDocument ParseOsm(XDocument document, string sourceName, GraphImportOptions options)
    {
        var root = document.Root ?? throw new InvalidOperationException("The OSM file is empty.");
        var ns = root.Name.Namespace;
        var nodeLookup = root.Elements(ns + "node")
            .Select(element => new RawNode<long>(
                ParseRequiredLongAttribute(element, "id"),
                ParseRequiredDoubleAttribute(element, "lat"),
                ParseRequiredDoubleAttribute(element, "lon"),
                ParseTags(element, ns).GetValueOrDefault("name")))
            .ToDictionary(node => node.Id);

        var edgeDrafts = new List<RawEdge<long>>();
        var usedNodeIds = new HashSet<long>();

        foreach (var wayElement in root.Elements(ns + "way"))
        {
            var tags = ParseTags(wayElement, ns);
            var roadClass = NormalizeRoadClass(tags.GetValueOrDefault("highway"));
            if (string.IsNullOrWhiteSpace(roadClass))
            {
                continue;
            }

            var nodeRefs = wayElement.Elements(ns + "nd")
                .Select(element => ParseRequiredLongAttribute(element, "ref"))
                .Where(nodeLookup.ContainsKey)
                .ToArray();

            if (nodeRefs.Length < 2)
            {
                continue;
            }

            var speedKph = ParseSpeedKph(tags.GetValueOrDefault("maxspeed")) ?? GetDefaultSpeedKph(roadClass);
            var isOneWay = IsOneWay(tags.GetValueOrDefault("oneway"));

            for (var index = 0; index < nodeRefs.Length - 1; index++)
            {
                var sourceNodeId = nodeRefs[index];
                var targetNodeId = nodeRefs[index + 1];
                if (sourceNodeId == targetNodeId)
                {
                    continue;
                }

                var sourceNode = nodeLookup[sourceNodeId];
                var targetNode = nodeLookup[targetNodeId];
                var lengthMeters = HaversineMeters(sourceNode.Latitude, sourceNode.Longitude, targetNode.Latitude, targetNode.Longitude);

                usedNodeIds.Add(sourceNodeId);
                usedNodeIds.Add(targetNodeId);
                edgeDrafts.Add(new RawEdge<long>(sourceNodeId, targetNodeId, lengthMeters, speedKph, roadClass));

                if (!isOneWay)
                {
                    edgeDrafts.Add(new RawEdge<long>(targetNodeId, sourceNodeId, lengthMeters, speedKph, roadClass));
                }
            }
        }

        return CreateImportedGraph(
            usedNodeIds,
            nodeLookup,
            edgeDrafts,
            options,
            sourceName,
            "OSM XML");
    }

    private ImportedGraphDocument ParseGraphMl(XDocument document, string sourceName, GraphImportOptions options)
    {
        var root = document.Root ?? throw new InvalidOperationException("The GraphML file is empty.");
        var ns = root.Name.Namespace;
        var graphElement = root.Element(ns + "graph")
            ?? throw new InvalidOperationException("The GraphML file does not contain a <graph> element.");
        var keyLookup = root.Elements(ns + "key")
            .Where(element => !string.IsNullOrWhiteSpace((string?)element.Attribute("id")))
            .ToDictionary(
                element => (string)element.Attribute("id")!,
                element => ((string?)element.Attribute("attr.name"))?.Trim() ?? string.Empty,
                StringComparer.OrdinalIgnoreCase);

        var nodeLookup = graphElement.Elements(ns + "node")
            .Select(element =>
            {
                var data = ParseDataValues(element, ns, keyLookup);
                var latitude = ParseRequiredGraphMlCoordinate(data, "y", "lat", "latitude");
                var longitude = ParseRequiredGraphMlCoordinate(data, "x", "lon", "longitude");
                var id = ((string?)element.Attribute("id"))?.Trim()
                    ?? throw new InvalidOperationException("A GraphML node is missing the required id attribute.");
                var name = FirstNonEmpty(data.GetValueOrDefault("name"), data.GetValueOrDefault("ref"), $"OSM {id}");
                return new RawNode<string>(id, latitude, longitude, name);
            })
            .ToDictionary(node => node.Id, StringComparer.OrdinalIgnoreCase);

        var edgeDrafts = new List<RawEdge<string>>();
        var usedNodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var isDirectedGraph = !string.Equals(
            ((string?)graphElement.Attribute("edgedefault"))?.Trim(),
            "undirected",
            StringComparison.OrdinalIgnoreCase);

        foreach (var edgeElement in graphElement.Elements(ns + "edge"))
        {
            var sourceNodeId = ((string?)edgeElement.Attribute("source"))?.Trim();
            var targetNodeId = ((string?)edgeElement.Attribute("target"))?.Trim();
            if (string.IsNullOrWhiteSpace(sourceNodeId) ||
                string.IsNullOrWhiteSpace(targetNodeId) ||
                !nodeLookup.ContainsKey(sourceNodeId) ||
                !nodeLookup.ContainsKey(targetNodeId))
            {
                continue;
            }

            var data = ParseDataValues(edgeElement, ns, keyLookup);
            var roadClass = NormalizeRoadClass(
                    FirstNonEmptyOrNull(
                        data.GetValueOrDefault("highway"),
                        data.GetValueOrDefault("roadClass"),
                        data.GetValueOrDefault("road_class")))
                ?? "local";

            var lengthMeters =
                ParseDouble(data.GetValueOrDefault("length")) ??
                HaversineMeters(
                    nodeLookup[sourceNodeId].Latitude,
                    nodeLookup[sourceNodeId].Longitude,
                    nodeLookup[targetNodeId].Latitude,
                    nodeLookup[targetNodeId].Longitude);

            var travelTimeSeconds = ParseDouble(data.GetValueOrDefault("travel_time"));
            var speedKph =
                ParseSpeedKph(data.GetValueOrDefault("maxspeed")) ??
                (travelTimeSeconds is > 0d ? (double?)((lengthMeters / travelTimeSeconds.Value) * 3.6d) : null) ??
                GetDefaultSpeedKph(roadClass);

            usedNodeIds.Add(sourceNodeId);
            usedNodeIds.Add(targetNodeId);
            edgeDrafts.Add(new RawEdge<string>(sourceNodeId, targetNodeId, lengthMeters, speedKph, roadClass));

            if (!isDirectedGraph && !IsOneWay(data.GetValueOrDefault("oneway")))
            {
                edgeDrafts.Add(new RawEdge<string>(targetNodeId, sourceNodeId, lengthMeters, speedKph, roadClass));
            }
        }

        return CreateImportedGraph(
            usedNodeIds,
            nodeLookup,
            edgeDrafts,
            options,
            sourceName,
            "GraphML");
    }

    private ImportedGraphDocument CreateImportedGraph<TKey>(
        IEnumerable<TKey> usedNodeIds,
        IReadOnlyDictionary<TKey, RawNode<TKey>> nodeLookup,
        IReadOnlyList<RawEdge<TKey>> edgeDrafts,
        GraphImportOptions options,
        string sourceName,
        string sourceFormat)
        where TKey : notnull
    {
        if (edgeDrafts.Count == 0)
        {
            throw new InvalidOperationException($"The {sourceFormat} file does not contain any routable road segments.");
        }

        var nodeIds = usedNodeIds
            .Distinct()
            .OrderBy(static value => value?.ToString(), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var nodeIdMap = new Dictionary<TKey, int>(nodeIds.Length);
        var nodes = new List<Node>(nodeIds.Length);
        for (var index = 0; index < nodeIds.Length; index++)
        {
            var rawNode = nodeLookup[nodeIds[index]];
            var mappedNodeId = index + 1;
            nodeIdMap[nodeIds[index]] = mappedNodeId;
            nodes.Add(new Node(
                mappedNodeId,
                new Coordinate(rawNode.Latitude, rawNode.Longitude),
                string.IsNullOrWhiteSpace(rawNode.Name) ? $"OSM {mappedNodeId}" : rawNode.Name));
        }

        var edges = edgeDrafts
            .Select((edge, index) => new Edge(
                index + 1,
                nodeIdMap[edge.SourceId],
                nodeIdMap[edge.TargetId],
                Math.Round(edge.LengthMeters, 3),
                Math.Round(Math.Max(edge.SpeedKph, 5d), 3),
                edge.RoadClass))
            .ToArray();

        var requestedGraphName = FirstNonEmpty(options.GraphName, sourceName, "osm-import");
        var requestedDisplayName = FirstNonEmpty(options.DisplayName, HumanizeSlug(requestedGraphName));
        var description = FirstNonEmpty(
            options.Description,
            $"Imported from {sourceFormat} source '{sourceName}'.");

        return new ImportedGraphDocument(
            Slugify(requestedGraphName),
            requestedDisplayName,
            description,
            nodes,
            edges);
    }

    private string EnsureUniqueGraphName(string baseGraphName)
    {
        var existingNames = Directory.EnumerateFiles(_storageOptions.RootPath, "*.json", SearchOption.TopDirectoryOnly)
            .Select(filePath => _loader.Load(filePath).Metadata.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var candidate = Slugify(baseGraphName);
        if (!existingNames.Contains(candidate) && !File.Exists(Path.Combine(_storageOptions.RootPath, $"{candidate}.json")))
        {
            return candidate;
        }

        for (var suffix = 2; suffix < 10_000; suffix++)
        {
            var uniqueCandidate = $"{candidate}-{suffix}";
            if (!existingNames.Contains(uniqueCandidate) &&
                !File.Exists(Path.Combine(_storageOptions.RootPath, $"{uniqueCandidate}.json")))
            {
                return uniqueCandidate;
            }
        }

        throw new InvalidOperationException("Unable to create a unique graph identifier for the imported dataset.");
    }

    private static Dictionary<string, string> ParseTags(XElement element, XNamespace ns) =>
        element.Elements(ns + "tag")
            .Where(tag => !string.IsNullOrWhiteSpace((string?)tag.Attribute("k")) &&
                          !string.IsNullOrWhiteSpace((string?)tag.Attribute("v")))
            .ToDictionary(
                tag => ((string)tag.Attribute("k")!).Trim(),
                tag => ((string)tag.Attribute("v")!).Trim(),
                StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, string> ParseDataValues(
        XElement element,
        XNamespace ns,
        IReadOnlyDictionary<string, string> keyLookup)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var dataElement in element.Elements(ns + "data"))
        {
            var keyId = ((string?)dataElement.Attribute("key"))?.Trim();
            if (string.IsNullOrWhiteSpace(keyId) || !keyLookup.TryGetValue(keyId, out var attrName) || string.IsNullOrWhiteSpace(attrName))
            {
                continue;
            }

            var value = string.Concat(dataElement.Nodes().OfType<XText>().Select(text => text.Value)).Trim();
            if (string.IsNullOrWhiteSpace(value))
            {
                value = dataElement.Value.Trim();
            }

            if (!string.IsNullOrWhiteSpace(value))
            {
                values[attrName] = value;
            }
        }

        return values;
    }

    private static double ParseRequiredGraphMlCoordinate(Dictionary<string, string> values, params string[] keys)
    {
        foreach (var key in keys)
        {
            var parsed = ParseDouble(values.GetValueOrDefault(key));
            if (parsed is not null)
            {
                return parsed.Value;
            }
        }

        throw new InvalidOperationException("The GraphML file is missing required node coordinates.");
    }

    private static string? NormalizeRoadClass(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim().Trim('[', ']', '{', '}', '"', '\'');
        normalized = normalized.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? normalized;
        normalized = normalized.Trim('[', ']', '{', '}', '"', '\'');
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized.ToLowerInvariant();
    }

    private static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var normalized = Regex.Replace(lower, @"[^a-z0-9]+", "-");
        var slug = normalized.Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "graph" : slug;
    }

    private static string HumanizeSlug(string value) =>
        string.Join(
            ' ',
            value.Split('-', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => char.ToUpperInvariant(part[0]) + part[1..]));

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim()
        ?? throw new InvalidOperationException("A non-empty value is required.");

    private static string? FirstNonEmptyOrNull(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    private static bool IsOneWay(string? value) =>
        value is not null &&
        (value.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("1", StringComparison.OrdinalIgnoreCase));

    private static double? ParseSpeedKph(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var match = NumericPattern.Match(value);
        if (!match.Success)
        {
            return null;
        }

        if (!double.TryParse(
                match.Value.Replace(',', '.'),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedValue))
        {
            return null;
        }

        return value.Contains("mph", StringComparison.OrdinalIgnoreCase)
            ? parsedValue * 1.609344d
            : parsedValue;
    }

    private static double? ParseDouble(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var match = NumericPattern.Match(value);
        if (!match.Success)
        {
            return null;
        }

        return double.TryParse(
            match.Value.Replace(',', '.'),
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var parsedValue)
            ? parsedValue
            : null;
    }

    private static long ParseRequiredLongAttribute(XElement element, string attributeName)
    {
        var rawValue = ((string?)element.Attribute(attributeName))?.Trim();
        if (!long.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedValue))
        {
            throw new InvalidOperationException($"Missing or invalid '{attributeName}' attribute in OSM element '{element.Name.LocalName}'.");
        }

        return parsedValue;
    }

    private static double ParseRequiredDoubleAttribute(XElement element, string attributeName)
    {
        var rawValue = ((string?)element.Attribute(attributeName))?.Trim();
        if (!double.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedValue))
        {
            throw new InvalidOperationException($"Missing or invalid '{attributeName}' attribute in OSM element '{element.Name.LocalName}'.");
        }

        return parsedValue;
    }

    private static double GetDefaultSpeedKph(string roadClass) =>
        roadClass switch
        {
            "motorway" => 110d,
            "trunk" => 90d,
            "primary" => 70d,
            "secondary" => 60d,
            "tertiary" => 50d,
            "residential" => 30d,
            "service" => 20d,
            "living_street" => 15d,
            _ => 40d
        };

    private static double HaversineMeters(double sourceLatitude, double sourceLongitude, double targetLatitude, double targetLongitude)
    {
        const double earthRadiusMeters = 6_371_000d;
        var latitudeDelta = DegreesToRadians(targetLatitude - sourceLatitude);
        var longitudeDelta = DegreesToRadians(targetLongitude - sourceLongitude);
        var sourceLatitudeRadians = DegreesToRadians(sourceLatitude);
        var targetLatitudeRadians = DegreesToRadians(targetLatitude);

        var a =
            Math.Pow(Math.Sin(latitudeDelta / 2d), 2d) +
            Math.Cos(sourceLatitudeRadians) *
            Math.Cos(targetLatitudeRadians) *
            Math.Pow(Math.Sin(longitudeDelta / 2d), 2d);

        var c = 2d * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1d - a));
        return earthRadiusMeters * c;
    }

    private static double DegreesToRadians(double value) => value * Math.PI / 180d;

    private static object ToGraphFileDocument(ImportedGraphDocument graph) => new
    {
        name = graph.Name,
        displayName = graph.DisplayName,
        description = graph.Description,
        nodes = graph.Nodes.Select(node => new
        {
            id = node.Id,
            name = node.Name,
            latitude = node.Coordinate.Latitude,
            longitude = node.Coordinate.Longitude
        }),
        edges = graph.Edges.Select(edge => new
        {
            id = edge.Id,
            sourceId = edge.SourceId,
            targetId = edge.TargetId,
            lengthMeters = edge.LengthMeters,
            speedKph = edge.SpeedKph,
            roadClass = edge.RoadClass
        })
    };

    private sealed record ImportedGraphDocument(
        string Name,
        string DisplayName,
        string Description,
        IReadOnlyList<Node> Nodes,
        IReadOnlyList<Edge> Edges);

    private sealed record RawNode<TIdentifier>(TIdentifier Id, double Latitude, double Longitude, string? Name)
        where TIdentifier : notnull;

    private sealed record RawEdge<TIdentifier>(
        TIdentifier SourceId,
        TIdentifier TargetId,
        double LengthMeters,
        double SpeedKph,
        string RoadClass)
        where TIdentifier : notnull;
}
