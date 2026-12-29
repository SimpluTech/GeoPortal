using System.Text.Json;

namespace GeoPortal.Application.Geospatial;

public sealed record ValidationSummary(string GeometryType, int Features, int Positions);
public sealed record ValidationFinding(string Status, string Code, string Message);
public sealed record GeoJsonValidationReport(string SchemaVersion, bool Valid, ValidationFinding Structure,
    ValidationFinding Topology, ValidationSummary? Summary, string Limitations);

public interface IGeoJsonStructureReader
{
    // The caller owns the validated document and borrows the input.
    Task<(JsonDocument Document, ValidationSummary Summary)> ReadAsync(Stream input, CancellationToken token);
}

public sealed class GeoJsonValidationService(IGeoJsonStructureReader structure, IGeoJsonTopologyValidator topology)
{
    public const int MaximumBytes = GeoPortal.Domain.ConversionPolicy.MaximumGeoJsonBytes;
    private const string Scope = "GeoPortal checks one Feature or a non-empty FeatureCollection of one supported XY type. " +
        "It does not check relationships between features, attribute accuracy or conversion readiness.";

    public async Task<GeoJsonValidationReport> ValidateAsync(Stream input, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        ValidationSummary? summary = null;
        var passed = new ValidationFinding("passed", "structure_ok", "The document meets the GeoPortal structure rules.");
        try
        {
            var parsed = await structure.ReadAsync(input, token);
            using var document = parsed.Document;
            summary = parsed.Summary;
            token.ThrowIfCancellationRequested();
            topology.Validate(document.RootElement, token);
            token.ThrowIfCancellationRequested();
            return new("1.0", true, passed, new("passed", "topology_ok", "Each geometry passed the 2D topology check."),
                summary, Scope);
        }
        catch (InvalidGeoJsonInputException error) when (error.Code is not ("input_limit" or "empty_input"))
        {
            token.ThrowIfCancellationRequested();
            var message = error.Code switch
            {
                "invalid_json" => "Check UTF-8 encoding, JSON syntax and the maximum nesting depth of 32.",
                "unsupported_root" => "Wrap the geometry in a Feature or FeatureCollection.",
                "invalid_feature" or "invalid_geometry" or "unsupported_geometry" =>
                    "Use a non-empty Point, LineString, Polygon or corresponding Multi geometry.",
                "mixed_geometry" => "Split the collection into files of one geometry type each.",
                "invalid_position" => "Use exactly two ordinates per position. Remove Z or additional values.",
                "invalid_coordinate" => "Use finite longitude from -180 to 180 and latitude from -90 to 90.",
                "invalid_ring" => "Close each ring and include at least three distinct vertices.",
                "invalid_line" or "invalid_cardinality" => "Check line and ring lengths and distinct vertices.",
                "antimeridian_segment" => "Split segments that cross the antimeridian.",
                "unsupported_crs" => "Supply WGS 84 longitude and latitude without a legacy crs member.",
                "duplicate_member" => "Remove duplicate JSON member names.",
                "invalid_properties" => "Give each feature a properties object or null.",
                "invalid_id" => "Use a string or number for the feature ID.",
                "empty_or_invalid_array" => "Check for missing or empty features, coordinates or parts.",
                "property_limit" or "id_limit" => "Reduce each properties object and ID to at most 64 KiB.",
                "feature_limit" or "position_limit" or "geometry_component_limit" =>
                    "Split the file into smaller collections of at most 10,000 features and 250,000 positions.",
                _ => "Check the required Feature, geometry and properties members."
            };
            return new("1.0", false, new("failed", error.Code, message),
                new("skipped", "structure_required", "Correct the structure before checking topology."), null, Scope);
        }
        catch (InvalidGeoJsonTopologyException error)
        {
            token.ThrowIfCancellationRequested();
            var limit = error.Code == "topology_work_limit";
            return new("1.0", false, passed, new(limit ? "limited" : "failed", error.Code,
                limit ? "The topology work limit was reached. Simplify the geometry or split the file." :
                "Check for collapsed lines, self-intersections, misplaced holes or overlapping polygon parts."),
                summary, Scope);
        }
    }
}
