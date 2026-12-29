namespace GeoPortal.Application.Dtos.ConversionJobs;

public enum RegistrationError { UploadMissing, FileUnavailable, UnsupportedFormat, InputTooLarge }

public sealed record JobRegistration(ConversionJobResponseDto? Job, RegistrationError? Error = null);
