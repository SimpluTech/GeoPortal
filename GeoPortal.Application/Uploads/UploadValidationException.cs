namespace GeoPortal.Application.Uploads;

public enum UploadRejection
{
    Invalid,
    TooLarge,
    UnsupportedExtension
}

public sealed class UploadValidationException(
    string message, UploadRejection reason = UploadRejection.Invalid) : Exception(message)
{
    public UploadRejection Reason { get; } = reason;
}
