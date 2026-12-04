using GeoPortal.Application.Options;
using GeoPortal.Application.Uploads;
using GeoPortal.Infrastructure.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GeoPortal.UnitTests;

public sealed class UploadPolicyTests
{
    private readonly UploadOptions _options = new() { MaxFileBytes = 16 };

    [Theory]
    [InlineData("parcel.geojson", ".geojson")]
    [InlineData("parcel.GPKG", ".gpkg")]
    [InlineData("parcel.dxf", ".dxf")]
    public void Accepts_supported_names_at_the_exact_byte_limit(string name, string extension) =>
        Assert.Equal(extension, _options.ValidateFile(Guid.NewGuid(), name, 16));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("..")]
    [InlineData("a\u0001.geojson")]
    [InlineData("/tmp/file.geojson")]
    [InlineData("C:\\test.geojson")]
    [InlineData("../test.geojson")]
    [InlineData("folder/test.geojson")]
    [InlineData("folder\\test.geojson")]
    public void Rejects_malformed_or_path_like_names(string name) =>
        Assert.Equal(UploadRejection.Invalid,
            Assert.Throws<UploadValidationException>(() => _options.ValidateFile(Guid.NewGuid(), name, 1)).Reason);

    [Theory]
    [InlineData("test.zip", 1, UploadRejection.UnsupportedExtension)]
    [InlineData("test.geojson", 0, UploadRejection.Invalid)]
    [InlineData("test.geojson", 17, UploadRejection.TooLarge)]
    public void Rejects_invalid_size_or_extension(string name, int size, UploadRejection reason) =>
        Assert.Equal(reason,
            Assert.Throws<UploadValidationException>(() => _options.ValidateFile(Guid.NewGuid(), name, size)).Reason);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MaxValue)]
    public void Rejects_invalid_configured_sizes(long limit) =>
        Assert.Throws<InvalidOperationException>(() => new UploadOptions { MaxFileBytes = limit }.Validate());

    [Fact]
    public void Rejects_empty_or_malformed_extension_configuration()
    {
        Assert.Throws<InvalidOperationException>(() => new UploadOptions { AllowedExtensions = [] }.Validate());
        Assert.Throws<InvalidOperationException>(() => new UploadOptions { AllowedExtensions = ["../geojson"] }.Validate());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("storage/uploads")]
    public void Rejects_missing_or_relative_root(string? root)
    {
        using var services = ConfigureStorage(root);
        Assert.Throws<OptionsValidationException>(() => services.GetRequiredService<IOptions<StorageOptions>>().Value);
    }

    [Fact]
    public void Accepts_absolute_root()
    {
        var root = Path.Combine(Path.GetTempPath(), "geoportal-config-test");
        using var services = ConfigureStorage(root);
        Assert.Equal(root, services.GetRequiredService<IOptions<StorageOptions>>().Value.UploadRootPath);
    }

    private static ServiceProvider ConfigureStorage(string? root) =>
        new ServiceCollection().AddGeoPortalStorage(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:UploadRootPath"] = root }).Build())
            .BuildServiceProvider();
}
