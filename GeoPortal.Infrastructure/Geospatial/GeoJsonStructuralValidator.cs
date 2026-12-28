using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using GeoPortal.Application.Geospatial;

namespace GeoPortal.Infrastructure.Geospatial;

public sealed class GeoJsonValidationException(string code) : IOException(code)
{
    public string Code { get; } = code;
}

public sealed record GeoJsonStructuralSummary(string GeometryType, int Features, int Positions);

/// <summary>Validates structure and writes a restricted interchange. It does not certify topology or conversion readiness.</summary>
public static class GeoJsonStructuralValidator
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public const int MaximumInputBytes = GeoJsonValidationService.MaximumBytes;
    public const int MaximumFeatures = 10_000;
    public const int MaximumPositions = 250_000;
    public const int MaximumPropertyBytes = 64 * 1024;
    public const int MaximumJsonDepth = 32;
    public const int MaximumTopologyComponents = 250_000;

    public static async Task<GeoJsonStructuralSummary> ValidateAndNormaliseAsync(
        Stream input, Stream interchange, CancellationToken cancellationToken = default)
    {
        var source = await ReadInputAsync(input, cancellationToken);
        using var document = Parse(source, cancellationToken);
        try
        {
            var (features, summary) = ValidateFeatures(document.RootElement, false, cancellationToken);
            await NormaliseAsync(features, summary.GeometryType, interchange, cancellationToken);
            return summary;
        }
        catch (InvalidOperationException)
        {
            throw new GeoJsonValidationException("invalid_structure");
        }
    }

    internal static async Task ValidateTopologyAsync(Stream input, Stream interchange,
        IGeoJsonTopologyValidator topology, CancellationToken token)
    {
        var source = await ReadInputAsync(input, token);
        using var document = Parse(source, token);
        var root = document.RootElement;
        try
        {
            var kind = Text(root, "type");
            if (kind is "Feature" or "FeatureCollection")
                ValidateFeatures(root, true, token);
            else
            {
                CheckMembers(root, token);
                var positions = 0;
                var components = 0;
                CheckTopologyGeometry(root, ref positions, ref components, token);
            }
        }
        catch (InvalidOperationException)
        {
            throw new GeoJsonValidationException("invalid_structure");
        }

        token.ThrowIfCancellationRequested();
        topology.Validate(root, token);
        token.ThrowIfCancellationRequested();
        await interchange.WriteAsync(source, token);
    }

    internal static async Task<JsonDocument> ValidateConversionAsync(Stream input, Stream interchange,
        CancellationToken token)
    {
        var source = await ReadInputAsync(input, token);
        var (document, _) = ParseStrict(source, token);
        try
        {
            new NetTopologySuiteGeoJsonValidator().Validate(document.RootElement, token);
            await interchange.WriteAsync(source, token);
            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    internal static async Task<(JsonDocument, GeoJsonStructuralSummary)> ReadStrictAsync(Stream input, CancellationToken token)
    {
        var source = await ReadInputAsync(input, token);
        if (source.IsEmpty)
            throw new GeoJsonValidationException("empty_input");
        return ParseStrict(source, token);
    }

    private static (JsonDocument, GeoJsonStructuralSummary) ParseStrict(ReadOnlyMemory<byte> source, CancellationToken token)
    {
        var document = Parse(source, token);
        try
        {
            try
            {
                var (features, summary) = ValidateFeatures(document.RootElement, false, token);
                // Each strict Multi part is one non-empty child of its feature geometry.
                if (summary.GeometryType.StartsWith("Multi", StringComparison.Ordinal))
                {
                    var components = features.Length;
                    foreach (var feature in features)
                    {
                        token.ThrowIfCancellationRequested();
                        components += feature.GetProperty("geometry").GetProperty("coordinates").GetArrayLength();
                        if (components > MaximumTopologyComponents)
                            throw new GeoJsonValidationException("geometry_component_limit");
                    }
                }
                return (document, summary);
            }
            catch (InvalidOperationException)
            {
                throw new GeoJsonValidationException("invalid_structure");
            }
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    private static async Task<ReadOnlyMemory<byte>> ReadInputAsync(Stream input, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        while (true)
        {
            var read = await input.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length,
                MaximumInputBytes + 1 - (int)buffer.Length)), cancellationToken);
            if (read == 0)
                break;
            if (buffer.Length + read > MaximumInputBytes)
                throw new GeoJsonValidationException("input_limit");
            buffer.Write(chunk.AsSpan(0, read));
        }

        return buffer.GetBuffer().AsMemory(0, (int)buffer.Length);
    }

    private static JsonDocument Parse(ReadOnlyMemory<byte> source, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            StrictUtf8.GetCharCount(source.Span);
            return JsonDocument.Parse(source, new JsonDocumentOptions { MaxDepth = MaximumJsonDepth });
        }
        catch (Exception error) when (error is JsonException or DecoderFallbackException)
        {
            throw new GeoJsonValidationException("invalid_json");
        }
    }

    private static (JsonElement[] Features, GeoJsonStructuralSummary Summary) ValidateFeatures(
        JsonElement root, bool topology, CancellationToken token)
    {
        CheckMembers(root, token);
        var features = Text(root, "type") switch
        {
            "Feature" => new[] { root },
            "FeatureCollection" => Features(root, topology),
            _ => throw new GeoJsonValidationException("unsupported_root")
        };
        string? kind = null;
        var positions = 0;
        var components = 0;
        foreach (var feature in features)
        {
            token.ThrowIfCancellationRequested();
            if (Text(feature, "type") != "Feature" || !feature.TryGetProperty("geometry", out var geometry) ||
                (geometry.ValueKind != JsonValueKind.Object && !(topology && geometry.ValueKind == JsonValueKind.Null)))
                throw new GeoJsonValidationException("invalid_feature");
            if (topology)
            {
                if (geometry.ValueKind != JsonValueKind.Null)
                    CheckTopologyGeometry(geometry, ref positions, ref components, token);
            }
            else
            {
                var actual = Text(geometry, "type");
                if (kind is not null && actual != kind)
                    throw new GeoJsonValidationException("mixed_geometry");
                kind = actual;
                if (!geometry.TryGetProperty("coordinates", out var coordinates))
                    throw new GeoJsonValidationException("invalid_geometry");
                CheckGeometry(actual, coordinates, ref positions, ref components, token);
            }
            if (!feature.TryGetProperty("properties", out var properties) ||
                properties.ValueKind is not (JsonValueKind.Object or JsonValueKind.Null))
                throw new GeoJsonValidationException("invalid_properties");
            if (Encoding.UTF8.GetByteCount(properties.GetRawText()) > MaximumPropertyBytes)
                throw new GeoJsonValidationException("property_limit");
            if (feature.TryGetProperty("id", out var id))
            {
                if (id.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
                    throw new GeoJsonValidationException("invalid_id");
                if (Encoding.UTF8.GetByteCount(id.GetRawText()) > MaximumPropertyBytes)
                    throw new GeoJsonValidationException("id_limit");
            }
        }

        return (features, new(kind ?? "", features.Length, positions));
    }

    private static async Task NormaliseAsync(JsonElement[] features, string kind, Stream output, CancellationToken token)
    {
        var frame = new ArrayBufferWriter<byte>();
        using var writer = new Utf8JsonWriter(frame, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        writer.WriteStartObject();
        writer.WriteString("type", "FeatureCollection");
        writer.WriteStartArray("features");
        foreach (var feature in features)
        {
            token.ThrowIfCancellationRequested();
            writer.WriteStartObject();
            writer.WriteString("type", "Feature");
            writer.WriteStartObject("geometry");
            writer.WriteString("type", kind);
            writer.WritePropertyName("coordinates");
            WriteCoordinates(feature.GetProperty("geometry").GetProperty("coordinates"), writer, token);
            writer.WriteEndObject();
            writer.WriteStartObject("properties");
            writer.WriteString("properties_json", feature.GetProperty("properties").GetRawText());
            if (feature.TryGetProperty("id", out var id))
                writer.WriteString("source_id_json", id.GetRawText());
            writer.WriteEndObject();
            writer.WriteEndObject();
            await WriteFrameAsync();
        }
        writer.WriteEndArray();
        writer.WriteEndObject();
        await WriteFrameAsync();
        await output.FlushAsync(token);

        async Task WriteFrameAsync()
        {
            writer.Flush();
            await output.WriteAsync(frame.WrittenMemory, token);
            frame.Clear();
        }
    }

    private static void WriteCoordinates(JsonElement value, Utf8JsonWriter writer, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (value.ValueKind == JsonValueKind.Number)
        {
            value.WriteTo(writer);
            return;
        }
        writer.WriteStartArray();
        foreach (var item in value.EnumerateArray())
            WriteCoordinates(item, writer, token);
        writer.WriteEndArray();
    }

    private static JsonElement[] Features(JsonElement root, bool allowEmpty)
    {
        var items = Array(root, "features", allowEmpty);
        if (items.GetArrayLength() > MaximumFeatures)
            throw new GeoJsonValidationException("feature_limit");
        return items.EnumerateArray().ToArray();
    }

    private static JsonElement Array(JsonElement value, string? property = null, bool allowEmpty = false)
    {
        if (property is not null && !value.TryGetProperty(property, out value))
            throw new GeoJsonValidationException("invalid_structure");
        if (value.ValueKind != JsonValueKind.Array || (!allowEmpty && value.GetArrayLength() == 0))
            throw new GeoJsonValidationException("empty_or_invalid_array");
        return value;
    }

    private static string Text(JsonElement value, string key) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(key, out var member) &&
        member.ValueKind == JsonValueKind.String
            ? member.GetString()!
            : throw new GeoJsonValidationException("invalid_structure");

    private static void CheckMembers(JsonElement value, CancellationToken token, bool properties = false)
    {
        token.ThrowIfCancellationRequested();
        if (value.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in value.EnumerateObject())
            {
                if (!names.Add(item.Name))
                    throw new GeoJsonValidationException("duplicate_member");
                if (!properties && item.Name == "crs")
                    throw new GeoJsonValidationException("unsupported_crs");
                CheckMembers(item.Value, token, properties || item.Name == "properties");
            }
        }
        else if (value.ValueKind == JsonValueKind.String)
        {
            _ = value.GetString();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in value.EnumerateArray())
                CheckMembers(item, token, properties);
        }
    }

    private static void CheckTopologyGeometry(JsonElement geometry, ref int count, ref int components, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var kind = Text(geometry, "type");
        if (kind == "GeometryCollection")
        {
            CountTopologyComponent(ref components);
            foreach (var child in Array(geometry, "geometries", allowEmpty: true).EnumerateArray())
                CheckTopologyGeometry(child, ref count, ref components, token);
            return;
        }

        if (!geometry.TryGetProperty("coordinates", out var coordinates))
            throw new GeoJsonValidationException("invalid_geometry");
        CheckGeometry(kind, coordinates, ref count, ref components, token, topology: true);
    }

    private static void CountTopologyComponent(ref int components)
    {
        if (++components > MaximumTopologyComponents)
            throw new GeoJsonValidationException("geometry_component_limit");
    }

    private static void CheckGeometry(string kind, JsonElement value, ref int count, ref int components,
        CancellationToken token, bool topology = false, bool allowEmpty = true)
    {
        if (topology)
        {
            CountTopologyComponent(ref components);
            if (allowEmpty && (kind is "Point" or "LineString" or "Polygon" or "MultiPoint" or "MultiLineString" or "MultiPolygon") &&
                Array(value, allowEmpty: true).GetArrayLength() == 0)
                return;
        }
        switch (kind)
        {
            case "Point":
                Position(value, ref count, token, topology);
                break;
            case "LineString":
                Line(value, false, ref count, token, topology);
                break;
            case "Polygon":
                foreach (var ring in Array(value).EnumerateArray())
                    Line(ring, true, ref count, token, topology);
                break;
            case "MultiPoint":
            case "MultiLineString":
            case "MultiPolygon":
                foreach (var part in Array(value).EnumerateArray())
                    CheckGeometry(kind[5..], part, ref count, ref components, token, topology, allowEmpty: false);
                break;
            default:
                throw new GeoJsonValidationException("unsupported_geometry");
        }
    }

    private static void Line(JsonElement value, bool ring, ref int count, CancellationToken token, bool topology)
    {
        var coordinates = Array(value);
        if (coordinates.GetArrayLength() < (ring ? 4 : 2))
            throw new GeoJsonValidationException("invalid_cardinality");
        (double X, double Y) previous = default;
        JsonElement first = default, last = default;
        var unique = new HashSet<(double X, double Y)>();
        var index = 0;
        foreach (var item in coordinates.EnumerateArray())
        {
            var position = Position(item, ref count, token, topology);
            if (index++ == 0)
                first = item;
            else if (!topology && Math.Abs(position.X - previous.X) > 180)
                throw new GeoJsonValidationException("antimeridian_segment");
            if (!topology && unique.Count < (ring ? 3 : 2))
                unique.Add(position);
            previous = position;
            last = item;
        }
        if ((!topology && unique.Count < (ring ? 3 : 2)) || (ring && !JsonElement.DeepEquals(first, last)))
            throw new GeoJsonValidationException(ring ? "invalid_ring" : "invalid_line");
    }

    private static (double X, double Y) Position(JsonElement value, ref int count, CancellationToken token, bool topology)
    {
        token.ThrowIfCancellationRequested();
        var ordinates = Array(value);
        if (ordinates.GetArrayLength() < 2 || (!topology && ordinates.GetArrayLength() != 2))
            throw new GeoJsonValidationException("invalid_position");
        if (++count > MaximumPositions)
            throw new GeoJsonValidationException("position_limit");
        if (topology)
        {
            var index = 0;
            foreach (var ordinate in ordinates.EnumerateArray())
            {
                token.ThrowIfCancellationRequested();
                if (index++ >= 2 && (ordinate.ValueKind != JsonValueKind.Number ||
                    !ordinate.TryGetDouble(out var extra) || !double.IsFinite(extra)))
                    throw new GeoJsonValidationException("invalid_coordinate");
            }
        }
        return (Ordinate(ordinates[0], 180), Ordinate(ordinates[1], 90));
    }

    private static double Ordinate(JsonElement value, int limit)
    {
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var coordinate) ||
            !double.IsFinite(coordinate) || Math.Abs(coordinate) > limit)
            throw new GeoJsonValidationException("invalid_coordinate");
        if (Math.Abs(coordinate) == limit && !IsExactBoundary(value.GetRawText().AsSpan(), limit))
            throw new GeoJsonValidationException("invalid_coordinate");
        return coordinate;
    }

    // When conversion to double rounds to a bound, compare the decimal representation exactly.
    private static bool IsExactBoundary(ReadOnlySpan<char> raw, int limit)
    {
        if (raw[0] == '-')
            raw = raw[1..];
        var exponentAt = raw.IndexOfAny('e', 'E');
        var fraction = exponentAt < 0 ? raw : raw[..exponentAt];
        var exponent = 0;
        if (exponentAt >= 0 && !int.TryParse(raw[(exponentAt + 1)..], out exponent))
            return false;
        var point = fraction.IndexOf('.');
        if (point < 0)
            point = fraction.Length;
        var digits = fraction.ToString().Replace(".", "", StringComparison.Ordinal);
        var significant = digits.AsSpan().TrimStart('0');
        var integralDigits = (long)point + exponent - (digits.Length - significant.Length);
        significant = significant.TrimEnd('0');
        // A value which rounded to this bound can only be just inside, equal, or just outside.
        var bound = limit == 180 ? "18" : "9";
        if (integralDigits != (limit == 180 ? 3 : 2))
            return integralDigits < (limit == 180 ? 3 : 2);
        return significant.SequenceCompareTo(bound) <= 0;
    }
}
