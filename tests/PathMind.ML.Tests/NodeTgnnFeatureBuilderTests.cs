using PathMind.ML;

namespace PathMind.ML.Tests;

public sealed class NodeTgnnFeatureBuilderTests
{
    [Fact]
    public void BuildWindowFeatures_ShouldMatchTrainingFeatureContract()
    {
        var rawSpeeds = new float[,]
        {
            { 12f, 30f },
            { 14f, 25f }
        };
        var timestamps = new[]
        {
            new DateTimeOffset(2026, 5, 4, 6, 0, 0, TimeSpan.Zero),   // Monday
            new DateTimeOffset(2026, 5, 4, 6, 5, 0, TimeSpan.Zero)
        };
        var sensorMeans = new[] { 10f, 20f };
        var sensorStds = new[] { 2f, 5f };

        var features = NodeTgnnFeatureBuilder.BuildWindowFeatures(rawSpeeds, timestamps, sensorMeans, sensorStds);

        Assert.Equal(2, features.Dimensions[0]);
        Assert.Equal(2, features.Dimensions[1]);
        Assert.Equal(6, features.Dimensions[2]);

        Assert.Equal(1f, features[0, 0, 0], 3);
        Assert.Equal(2f, features[0, 1, 0], 3);
        Assert.Equal(2f, features[1, 0, 0], 3);
        Assert.Equal(1f, features[1, 1, 0], 3);

        Assert.Equal(0f, features[0, 0, 3], 3);
        Assert.Equal(1f, features[0, 0, 4], 3);

        Assert.Equal(0f, features[0, 0, 5], 3);
        Assert.Equal(1f, features[1, 0, 5], 3);
        Assert.Equal(-1f, features[1, 1, 5], 3);
    }
}
