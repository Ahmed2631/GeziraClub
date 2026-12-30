namespace GeziraClubDine.Services;

public sealed record SavedPrivateProof(
    string StoredFileName,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes);

public interface IImageUploadService
{
    Task<string?> SaveImageAsync(IFormFile? file, string folder);
    void DeleteImage(string? imageUrl);
    Task<SavedPrivateProof> SavePrivatePaymentProofAsync(IFormFile? file);
    string? ResolvePrivatePaymentProofPath(string? storedFileName);
    void DeletePrivatePaymentProofFile(string? storedFileName);
}

public class ImageUploadService : IImageUploadService
{
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".jfif", ".png", ".webp", ".gif", ".bmp" };
    private static readonly string[] AllowedProofExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "restaurants",
        "menus",
        "ads"
    };
    private const long MaxBytes = 10 * 1024 * 1024; // 10 MB
    private const long MaxProofBytes = 5 * 1024 * 1024; // 5 MB for transfer screenshots
    private readonly IWebHostEnvironment _env;
    private readonly AppStoragePaths _storage;

    public ImageUploadService(IWebHostEnvironment env, AppStoragePaths storage)
    {
        _env = env;
        _storage = storage;
    }

    private string GetWebRoot() =>
        string.IsNullOrWhiteSpace(_env.WebRootPath)
            ? Path.Combine(_env.ContentRootPath, "wwwroot")
            : _env.WebRootPath;

    public async Task<string?> SaveImageAsync(IFormFile? file, string folder)
    {
        if (file == null || file.Length == 0) return null;
        if (file.Length > MaxBytes)
            throw new InvalidOperationException("The selected image is too large. Please upload an image under 10 MB.");

        var safeFolder = (folder ?? string.Empty).Trim('/', '\\');
        if (!AllowedFolders.Contains(safeFolder))
            throw new InvalidOperationException("Unable to store the uploaded image in this section.");

        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
            throw new InvalidOperationException("Please upload a supported image file (JPG, PNG, WEBP, GIF, or BMP).");

        var detectedExt = await DetectImageExtensionAsync(file);
        if (detectedExt == null)
            throw new InvalidOperationException("The selected file could not be read as a valid image. Please choose a JPG, PNG, WEBP, GIF, or BMP image.");

        // Store uploaded images in the external runtime directory so dotnet watch never restarts/crashes
        var uploadDir = Path.Combine(_storage.UploadsRoot, safeFolder);
        Directory.CreateDirectory(uploadDir);

        var fileName = $"{Guid.NewGuid():N}{detectedExt}";
        var fullPath = Path.Combine(uploadDir, fileName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream);

        return $"/uploads/{safeFolder}/{fileName}";
    }

    public void DeleteImage(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl) ||
            !imageUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            return;

        var relativeUnderUploads = imageUrl["/uploads/".Length..]
            .TrimStart('/')
            .Replace('/', Path.DirectorySeparatorChar);

        TryDeleteUnderRoot(_storage.UploadsRoot, relativeUnderUploads);
        TryDeleteUnderRoot(Path.Combine(GetWebRoot(), "uploads"), relativeUnderUploads);
    }

    public async Task<SavedPrivateProof> SavePrivatePaymentProofAsync(IFormFile? file)
    {
        if (file == null || file.Length == 0)
            throw new InvalidOperationException("Please attach a transfer screenshot image to complete your order.");

        if (file.Length > MaxProofBytes)
            throw new InvalidOperationException("The transfer screenshot is too large. Please upload an image under 5 MB.");

        var ext = Path.GetExtension(file.FileName ?? string.Empty).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext) || !AllowedProofExtensions.Contains(ext))
            throw new InvalidOperationException("Unsupported file type. Please upload a JPG, PNG, or WEBP transfer screenshot.");

        var detectedExt = await DetectImageExtensionAsync(file);
        if (detectedExt is not (".jpg" or ".png" or ".webp"))
            throw new InvalidOperationException("The uploaded file is not a valid JPG, PNG, or WEBP image.");

        var contentType = detectedExt switch
        {
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => "image/jpeg"
        };

        Directory.CreateDirectory(_storage.PaymentProofsRoot);

        var storedFileName = $"{Guid.NewGuid():N}{detectedExt}";
        var fullPath = Path.Combine(_storage.PaymentProofsRoot, storedFileName);

        await using var stream = new FileStream(fullPath, FileMode.Create, FileAccess.Write, FileShare.None);
        await file.CopyToAsync(stream);

        var safeOriginalName = Path.GetFileName(file.FileName ?? storedFileName);
        if (safeOriginalName.Length > 255) safeOriginalName = safeOriginalName[..255];

        return new SavedPrivateProof(storedFileName, safeOriginalName, contentType, file.Length);
    }

    public string? ResolvePrivatePaymentProofPath(string? storedFileName)
    {
        if (string.IsNullOrWhiteSpace(storedFileName))
            return null;

        // Strictly forbid path separators or traversal characters
        var cleanName = Path.GetFileName(storedFileName);
        if (!string.Equals(cleanName, storedFileName, StringComparison.Ordinal) ||
            cleanName.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }

        var fullRoot = Path.GetFullPath(_storage.PaymentProofsRoot);
        var fullPath = Path.GetFullPath(Path.Combine(fullRoot, cleanName));

        if (!fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;

        return File.Exists(fullPath) ? fullPath : null;
    }

    public void DeletePrivatePaymentProofFile(string? storedFileName)
    {
        var path = ResolvePrivatePaymentProofPath(storedFileName);
        if (path != null)
        {
            try { File.Delete(path); }
            catch { /* Ignore cleanup lock errors */ }
        }
    }

    private static void TryDeleteUnderRoot(string rootDir, string relativePath)
    {
        var fullRoot = Path.GetFullPath(rootDir);
        var fullPath = Path.GetFullPath(Path.Combine(fullRoot, relativePath));

        if (!fullPath.StartsWith(fullRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return;

        if (File.Exists(fullPath))
        {
            try { File.Delete(fullPath); }
            catch { /* Ignore transient file lock errors during cleanup */ }
        }
    }

    private static async Task<string?> DetectImageExtensionAsync(IFormFile file)
    {
        var header = new byte[12];
        var totalRead = 0;

        await using var stream = file.OpenReadStream();
        while (totalRead < header.Length)
        {
            var n = await stream.ReadAsync(header.AsMemory(totalRead, header.Length - totalRead));
            if (n == 0) break;
            totalRead += n;
        }

        if (totalRead < 2) return null;

        // JPEG (FF D8 FF)
        if (totalRead >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return ".jpg";

        // PNG (89 50 4E 47 0D 0A 1A 0A)
        if (totalRead >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return ".png";

        // GIF (GIF87a / GIF89a)
        if (totalRead >= 6 &&
            header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38 &&
            (header[4] == 0x37 || header[4] == 0x39) && header[5] == 0x61)
            return ".gif";

        // WEBP (RIFF....WEBP)
        if (totalRead >= 12 &&
            header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
            header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
            return ".webp";

        // BMP (42 4D)
        if (header[0] == 0x42 && header[1] == 0x4D)
            return ".bmp";

        return null;
    }
}
