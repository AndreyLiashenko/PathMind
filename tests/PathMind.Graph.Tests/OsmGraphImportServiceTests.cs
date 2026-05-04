using PathMind.Graph;

namespace PathMind.Graph.Tests;

public sealed class OsmGraphImportServiceTests
{
    [Fact]
    public async Task ImportAsync_ShouldConvertOsmXmlIntoCatalogJson()
    {
        const string osmContent = """
            <osm version="0.6">
              <node id="100" lat="50.45010" lon="30.52340" />
              <node id="200" lat="50.45070" lon="30.52400" />
              <node id="300" lat="50.45130" lon="30.52460" />
              <way id="10">
                <nd ref="100" />
                <nd ref="200" />
                <nd ref="300" />
                <tag k="highway" v="residential" />
                <tag k="maxspeed" v="40" />
              </way>
            </osm>
            """;

        var graphsRoot = CreateTemporaryDirectory();
        var service = new OsmGraphImportService(new GraphStorageOptions(graphsRoot), new JsonRoadGraphLoader());

        await using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(osmContent));
        var result = await service.ImportAsync(stream, "kyiv-center.osm", new GraphImportOptions("kyiv-center", "Kyiv Center", null));

        Assert.Equal("kyiv-center", result.Metadata.Name);
        Assert.Equal("Kyiv Center", result.Metadata.DisplayName);
        Assert.Equal(3, result.Metadata.NodeCount);
        Assert.Equal(4, result.Metadata.EdgeCount);
        Assert.True(File.Exists(result.FilePath));
    }

    [Fact]
    public async Task ImportAsync_ShouldConvertGraphMlIntoCatalogJson()
    {
        const string graphMlContent = """
            <graphml xmlns="http://graphml.graphdrawing.org/xmlns">
              <key id="x" for="node" attr.name="x" attr.type="double" />
              <key id="y" for="node" attr.name="y" attr.type="double" />
              <key id="length" for="edge" attr.name="length" attr.type="double" />
              <key id="highway" for="edge" attr.name="highway" attr.type="string" />
              <key id="maxspeed" for="edge" attr.name="maxspeed" attr.type="string" />
              <graph edgedefault="directed">
                <node id="n1">
                  <data key="x">30.52340</data>
                  <data key="y">50.45010</data>
                </node>
                <node id="n2">
                  <data key="x">30.52400</data>
                  <data key="y">50.45070</data>
                </node>
                <edge source="n1" target="n2">
                  <data key="length">85.0</data>
                  <data key="highway">primary</data>
                  <data key="maxspeed">50</data>
                </edge>
              </graph>
            </graphml>
            """;

        var graphsRoot = CreateTemporaryDirectory();
        var service = new OsmGraphImportService(new GraphStorageOptions(graphsRoot), new JsonRoadGraphLoader());

        await using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(graphMlContent));
        var result = await service.ImportAsync(stream, "test.graphml", new GraphImportOptions("graphml-demo", "GraphML Demo", null));

        Assert.Equal("graphml-demo", result.Metadata.Name);
        Assert.Equal(2, result.Metadata.NodeCount);
        Assert.Equal(1, result.Metadata.EdgeCount);
    }

    private static string CreateTemporaryDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "pathmind-graph-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
