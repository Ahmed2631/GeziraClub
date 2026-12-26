using QRCoder;

namespace GeziraClubDine.Services;

public interface IQrCodeService
{
    string GeneratePngBase64(string url, int pixelsPerModule = 10);
    byte[] GeneratePngBytes(string url, int pixelsPerModule = 12);
}

public class QrCodeService : IQrCodeService
{
    public string GeneratePngBase64(string url, int pixelsPerModule = 10)
    {
        var bytes = GeneratePngBytes(url, pixelsPerModule);
        return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
    }

    public byte[] GeneratePngBytes(string url, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(data);
        // Branded GSC Royal Blue (#1C5499) modules on crisp white (#FFFFFF)
        return qrCode.GetGraphic(pixelsPerModule, new byte[] { 28, 84, 153 }, new byte[] { 255, 255, 255 });
    }
}
