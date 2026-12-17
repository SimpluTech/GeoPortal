using System.Buffers.Binary;
using NetTopologySuite.IO;

namespace GeoPortal.Infrastructure.Geospatial;

internal static class GeoPackageGeometry
{
    internal const int MaximumBlobBytes = 512 * 1024;
    internal const int MaximumPositions = 250_000;
    internal const int MaximumComponents = 100_000;
    internal static readonly string[] Types =
        ["GEOMETRY", "POINT", "LINESTRING", "POLYGON", "MULTIPOINT", "MULTILINESTRING", "MULTIPOLYGON", "GEOMETRYCOLLECTION"];

    internal static NetTopologySuite.Geometries.Geometry Validate(byte[] bytes, int type, int srs, ref int positions, ref int components,
        CancellationToken token)
    {
        if (bytes.Length < 8 || bytes[0] != 'G' || bytes[1] != 'P' || bytes[2] != 0)
            throw new GeoPackageRejection("invalid_geometry_header");

        var flags = bytes[3];
        var littleEndian = (flags & 1) != 0;
        var envelope = (flags >> 1) & 7;
        var empty = (flags & 16) != 0;
        var offset = envelope == 1 ? 40 : 8;
        if ((flags & 0xe0) != 0 || envelope > 1 || (empty && envelope != 0) ||
            bytes.Length < offset || ReadInt(bytes.AsSpan(4), littleEndian) != srs)
            throw new GeoPackageRejection("invalid_geometry_header");

        var scanner = new WkbFraming(bytes.AsSpan(offset), positions, components, token);
        scanner.Geometry(type, 1);
        if (!scanner.Complete)
            throw new GeoPackageRejection("invalid_geometry_blob");
        positions = scanner.Positions;
        components = scanner.Components;

        // Framing bounds the counts before the established WKB decoder can allocate from them.
        try
        {
            var geometry = new WKBReader { IsStrict = true }.Read(bytes[offset..]);
            if (geometry.IsEmpty != empty)
                throw new GeoPackageRejection("invalid_geometry_header");
            if (envelope == 1)
            {
                var bounds = geometry.EnvelopeInternal;
                if (ReadDouble(bytes.AsSpan(8), littleEndian) != bounds.MinX ||
                    ReadDouble(bytes.AsSpan(16), littleEndian) != bounds.MaxX ||
                    ReadDouble(bytes.AsSpan(24), littleEndian) != bounds.MinY ||
                    ReadDouble(bytes.AsSpan(32), littleEndian) != bounds.MaxY)
                    throw new GeoPackageRejection("invalid_geometry_header");
            }
            token.ThrowIfCancellationRequested();
            return geometry;
        }
        catch (Exception error) when (error is ParseException or ArgumentException or IOException)
        {
            throw new GeoPackageRejection("invalid_geometry_blob");
        }
    }

    private static int ReadInt(ReadOnlySpan<byte> bytes, bool little) =>
        little ? BinaryPrimitives.ReadInt32LittleEndian(bytes) : BinaryPrimitives.ReadInt32BigEndian(bytes);

    private static double ReadDouble(ReadOnlySpan<byte> bytes, bool little) =>
        little ? BinaryPrimitives.ReadDoubleLittleEndian(bytes) : BinaryPrimitives.ReadDoubleBigEndian(bytes);

    private ref struct WkbFraming(ReadOnlySpan<byte> input, int positions, int components, CancellationToken token)
    {
        private ReadOnlySpan<byte> _remaining = input;
        internal int Positions { get; private set; } = positions;
        internal int Components { get; private set; } = components;
        internal bool Complete => _remaining.IsEmpty;

        internal void Geometry(int expected, int depth)
        {
            token.ThrowIfCancellationRequested();
            if (depth > 16 || ++Components > MaximumComponents)
                throw new GeoPackageRejection("geometry_work_limit");

            var order = Take(1)[0];
            if (order > 1)
                throw new GeoPackageRejection("invalid_geometry_blob");
            var little = order == 1;
            var type = ReadInt(Take(4), little);
            if (type is < 1 or > 7 || (expected != 0 && expected != type))
                throw new GeoPackageRejection("invalid_geometry_blob");

            switch (type)
            {
                case 1:
                    Position(little, allowEmpty: true);
                    break;
                case 2:
                    Line(little, ring: false);
                    break;
                case 3:
                    var rings = Count(little, minimumBytes: 4);
                    for (var i = 0; i < rings; i++)
                        Line(little, ring: true);
                    break;
                default:
                    var children = Count(little, minimumBytes: 5);
                    for (var i = 0; i < children; i++)
                        Geometry(type == 7 ? 0 : type - 3, depth + 1);
                    break;
            }
        }

        private void Line(bool little, bool ring)
        {
            var count = Count(little, minimumBytes: 16);
            if (ring ? count < 4 : count == 1)
                throw new GeoPackageRejection("invalid_geometry_blob");
            if (count == 0)
                return;
            var first = Position(little);
            var last = first;
            for (var i = 1; i < count; i++)
                last = Position(little);
            if (ring && first != last)
                throw new GeoPackageRejection("invalid_geometry_blob");
        }

        private (double X, double Y) Position(bool little, bool allowEmpty = false)
        {
            token.ThrowIfCancellationRequested();
            if (++Positions > MaximumPositions)
                throw new GeoPackageRejection("geometry_work_limit");
            var x = ReadDouble(Take(8), little);
            var y = ReadDouble(Take(8), little);
            if ((!double.IsFinite(x) || !double.IsFinite(y)) && !(allowEmpty && double.IsNaN(x) && double.IsNaN(y)))
                throw new GeoPackageRejection("invalid_geometry_blob");
            return (x, y);
        }

        private int Count(bool little, int minimumBytes)
        {
            var count = ReadInt(Take(4), little);
            return count >= 0 && count <= _remaining.Length / minimumBytes
                ? count : throw new GeoPackageRejection("invalid_geometry_blob");
        }

        private ReadOnlySpan<byte> Take(int length)
        {
            if (_remaining.Length < length)
                throw new GeoPackageRejection("invalid_geometry_blob");
            var bytes = _remaining[..length];
            _remaining = _remaining[length..];
            return bytes;
        }
    }
}
