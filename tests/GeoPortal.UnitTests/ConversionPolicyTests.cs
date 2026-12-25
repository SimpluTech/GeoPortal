using GeoPortal.Domain;
using GeoPortal.Domain.Enums;

namespace GeoPortal.UnitTests;

public sealed class ConversionPolicyTests
{
    [Theory]
    [InlineData("geojson", "dxf", ConversionJobKind.GeoJsonDxfDegreesV1)]
    [InlineData("geojson", "gpkg", ConversionJobKind.SyntheticManifest)]
    [InlineData("gpkg", "dxf", null)]
    [InlineData("dxf", "dxf", null)]
    [InlineData("geojson", "pdf", null)]
    public void Only_supported_normalised_pairs_are_registered(string source, string target, ConversionJobKind? kind) =>
        Assert.Equal(kind, ConversionPolicy.SelectKind(source, target));

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(16777216, true)]
    [InlineData(16777217, false)]
    public void GeoJson_size_is_bounded(long bytes, bool eligible) =>
        Assert.Equal(eligible, ConversionPolicy.SupportsDxfSize(bytes));
}
