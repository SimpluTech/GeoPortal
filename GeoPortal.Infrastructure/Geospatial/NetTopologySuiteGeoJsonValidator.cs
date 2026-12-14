using System.Text.Json;
using GeoPortal.Application.Geospatial;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Valid;

namespace GeoPortal.Infrastructure.Geospatial;

/// <summary>Checks structurally accepted geometries in XY without mutating the input.</summary>
public sealed class NetTopologySuiteGeoJsonValidator : IGeoJsonTopologyValidator
{
    public const long MaximumPolygonWork = 4_000_000;
    private static readonly GeometryFactory Factory = new();

    public void Validate(JsonElement document, CancellationToken cancellationToken)
    {
        long remainingWork = MaximumPolygonWork;
        Visit(document, ref remainingWork, cancellationToken);
    }

    private static void Visit(JsonElement element, ref long remainingWork, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (element.ValueKind == JsonValueKind.Null)
            return;

        var kind = element.GetProperty("type").GetString();
        switch (kind)
        {
            case "FeatureCollection":
                foreach (var feature in element.GetProperty("features").EnumerateArray())
                    Visit(feature, ref remainingWork, token);
                return;
            case "Feature":
                Visit(element.GetProperty("geometry"), ref remainingWork, token);
                return;
            case "GeometryCollection":
                foreach (var geometry in element.GetProperty("geometries").EnumerateArray())
                    Visit(geometry, ref remainingWork, token);
                return;
        }

        var coordinates = element.GetProperty("coordinates");
        if (kind is "Polygon" or "MultiPolygon")
        {
            // Charge before creating an NTS geometry. Count all rings together for a MultiPolygon.
            var segments = kind == "Polygon" ? CountSegments(coordinates, token) : 0;
            if (kind == "MultiPolygon")
                foreach (var polygon in coordinates.EnumerateArray())
                    segments += CountSegments(polygon, token);

            remainingWork -= (long)segments * segments;
            if (remainingWork < 0)
                throw new InvalidGeoJsonTopologyException("topology_work_limit");
        }

        var shape = ReadShape(element, token);
        token.ThrowIfCancellationRequested();
        var valid = new IsValidOp(shape).IsValid;
        token.ThrowIfCancellationRequested();
        if (!valid)
            throw new InvalidGeoJsonTopologyException("invalid_topology");
    }

    internal static Geometry ReadShape(JsonElement element, CancellationToken token)
    {
        var coordinates = element.GetProperty("coordinates");
        return element.GetProperty("type").GetString() switch
        {
            "Point" => (Geometry)Point(coordinates),
            "MultiPoint" => Factory.CreateMultiPoint(Map(coordinates, Point, token)),
            "LineString" => Factory.CreateLineString(Map(coordinates, XY, token)),
            "MultiLineString" => Factory.CreateMultiLineString(Map(coordinates,
                part => Factory.CreateLineString(Map(part, XY, token)), token)),
            "Polygon" => Polygon(coordinates, token),
            "MultiPolygon" => Factory.CreateMultiPolygon(Map(coordinates, part => Polygon(part, token), token)),
            _ => throw new InvalidGeoJsonTopologyException("unsupported_topology_geometry")
        };
    }

    private static int CountSegments(JsonElement polygon, CancellationToken token)
    {
        var count = 0;
        foreach (var ring in polygon.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            count += ring.GetArrayLength() - 1;
        }
        return count;
    }

    private static Polygon Polygon(JsonElement coordinates, CancellationToken token)
    {
        var rings = Map(coordinates, ring => Factory.CreateLinearRing(Map(ring, XY, token)), token);
        return rings.Length == 0 ? Factory.CreatePolygon() : Factory.CreatePolygon(rings[0], rings[1..]);
    }

    private static Point Point(JsonElement position) =>
        position.GetArrayLength() == 0 ? Factory.CreatePoint() : Factory.CreatePoint(XY(position));

    private static Coordinate XY(JsonElement position) => new Coordinate(position[0].GetDouble(), position[1].GetDouble());

    private static T[] Map<T>(JsonElement values, Func<JsonElement, T> map, CancellationToken token)
    {
        var result = new T[values.GetArrayLength()];
        var index = 0;
        foreach (var value in values.EnumerateArray())
        {
            token.ThrowIfCancellationRequested();
            result[index++] = map(value);
        }
        return result;
    }
}
