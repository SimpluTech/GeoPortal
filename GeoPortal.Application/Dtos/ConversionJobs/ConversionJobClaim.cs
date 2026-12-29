using GeoPortal.Domain.Enums;

namespace GeoPortal.Application.Dtos.ConversionJobs;

public sealed record ConversionJobClaim(
    Guid JobId,
    Guid UploadedFileId,
    string SourceFormat,
    string TargetFormat,
    int AttemptCount,
    Guid LeaseToken,
    DateTime LeaseExpiresAt,
    ConversionJobKind Kind);
