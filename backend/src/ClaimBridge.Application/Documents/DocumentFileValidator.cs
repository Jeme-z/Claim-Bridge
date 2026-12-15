using ClaimBridge.Domain.Common;

namespace ClaimBridge.Application.Documents;

public static class DocumentFileValidator
{
    public const long MaxFileSizeBytes = 10 * 1024 * 1024; // 10 MB

    private static readonly IReadOnlyDictionary<string, string[]> AllowedExtensions =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [".pdf"] = ["application/pdf"],
            [".png"] = ["image/png"],
            [".jpg"] = ["image/jpeg"],
            [".jpeg"] = ["image/jpeg"],
            [".webp"] = ["image/webp"]
        };

    public static string SanitizeFileName(string fileName)
    {
        var baseName = Path.GetFileName(fileName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(baseName))
        {
            throw new BusinessRuleException("Uploaded file must include a valid file name.", "invalid_file_name");
        }
        return baseName.Length <= 255 ? baseName : baseName[..255];
    }

    public static void ValidateMetadataAndSignature(
        string fileName,
        string contentType,
        long fileSizeBytes,
        ReadOnlySpan<byte> headerBytes)
    {
        if (fileSizeBytes <= 0 || fileSizeBytes > MaxFileSizeBytes)
        {
            throw new BusinessRuleException(
                $"File size must be between 1 byte and {MaxFileSizeBytes / (1024 * 1024)} MB.",
                "invalid_file_size");
        }

        var ext = Path.GetExtension(fileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.TryGetValue(ext, out var validMimeTypes))
        {
            throw new BusinessRuleException(
                "Unsupported file type. Allowed formats: PDF, PNG, JPG, JPEG, WEBP.",
                "unsupported_file_type");
        }

        var normalizedMime = (contentType ?? string.Empty).Split(';')[0].Trim();
        if (!validMimeTypes.Contains(normalizedMime, StringComparer.OrdinalIgnoreCase))
        {
            throw new BusinessRuleException(
                $"Content-Type '{normalizedMime}' does not match file extension '{ext}'.",
                "mime_extension_mismatch");
        }

        if (!MatchesMagicBytes(ext, headerBytes))
        {
            throw new BusinessRuleException(
                "File content signature does not match the declared file format.",
                "invalid_file_signature");
        }
    }

    private static bool MatchesMagicBytes(string extension, ReadOnlySpan<byte> header)
    {
        return extension.ToLowerInvariant() switch
        {
            // %PDF-
            ".pdf" => header.Length >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46,
            // 89 50 4E 47 0D 0A 1A 0A
            ".png" => header.Length >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
            // FF D8 FF
            ".jpg" or ".jpeg" => header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            // RIFF....WEBP
            ".webp" => header.Length >= 12 &&
                       header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                       header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50,
            _ => false
        };
    }
}
