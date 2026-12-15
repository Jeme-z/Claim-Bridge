using ClaimBridge.Application.Documents;
using ClaimBridge.Domain.Common;

namespace ClaimBridge.UnitTests.Documents;

public sealed class DocumentFileValidatorTests
{
    [Fact]
    public void ValidateMetadataAndSignature_ValidPdfAndPng_ShouldPass()
    {
        var pdfHeader = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 };
        var pngHeader = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        Assert.Null(Record.Exception(() =>
            DocumentFileValidator.ValidateMetadataAndSignature("bill.pdf", "application/pdf", 1024, pdfHeader)));
        Assert.Null(Record.Exception(() =>
            DocumentFileValidator.ValidateMetadataAndSignature("scan.png", "image/png", 2048, pngHeader)));
    }

    [Fact]
    public void ValidateMetadataAndSignature_SpoofedExecutableAsPdf_ShouldThrowBusinessRuleException()
    {
        var exeHeader = new byte[] { 0x4D, 0x5A, 0x90, 0x00 }; // MZ header

        var ex = Assert.Throws<BusinessRuleException>(() =>
            DocumentFileValidator.ValidateMetadataAndSignature("invoice.pdf", "application/pdf", 512, exeHeader));

        Assert.Equal("invalid_file_signature", ex.ErrorCode);
    }

    [Fact]
    public void ValidateMetadataAndSignature_UnsupportedExtensionAndOversized_ShouldFail()
    {
        var htmlBytes = "%PDF"u8.ToArray();
        var extEx = Assert.Throws<BusinessRuleException>(() =>
            DocumentFileValidator.ValidateMetadataAndSignature("payload.html", "text/html", 100, htmlBytes));
        Assert.Equal("unsupported_file_type", extEx.ErrorCode);

        var sizeEx = Assert.Throws<BusinessRuleException>(() =>
            DocumentFileValidator.ValidateMetadataAndSignature(
                "huge.pdf",
                "application/pdf",
                DocumentFileValidator.MaxFileSizeBytes + 1,
                htmlBytes));
        Assert.Equal("invalid_file_size", sizeEx.ErrorCode);
    }

    [Fact]
    public void SanitizeFileName_ShouldStripTraversalPaths()
    {
        var clean = DocumentFileValidator.SanitizeFileName("../../etc/passwd.pdf");
        Assert.Equal("passwd.pdf", clean);
    }
}
