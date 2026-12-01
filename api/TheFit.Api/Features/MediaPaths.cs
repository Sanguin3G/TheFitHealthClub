using TheFit.Api.Features.Admin;

namespace TheFit.Api.Features;

/// <summary>
/// Where photos live. Public: served at /media (gallery, coaches, review photos).
/// Private: next to it, never served statically (problem-report screenshots; the admin reads them through the API).
/// </summary>
public sealed class MediaPaths(string publicRoot)
{
    public string Public { get; } = publicRoot;
    public string Private { get; } = Path.Combine(Path.GetDirectoryName(publicRoot.TrimEnd('/', '\\')) ?? publicRoot, "private-media");

    public const int MaxVisitorPhotos = 3;
    public const long MaxVisitorPhotoBytes = 10 * 1024 * 1024;

    /// <summary>
    /// Saves up to 3 photos a visitor attached. Each is re-encoded (proves it's an image, strips GPS / camera data).
    /// Returns null and an error message for the form when something is off.
    /// </summary>
    public (List<string>? Urls, string? Error) SaveVisitorPhotos(IFormFileCollection files, bool isPrivate)
    {
        var photos = files.Where(f => f.Length > 0).ToList();
        if (photos.Count > MaxVisitorPhotos) return (null, $"Attach at most {MaxVisitorPhotos} photos.");
        if (photos.Any(f => f.Length > MaxVisitorPhotoBytes)) return (null, "Each photo must be under 10 MB.");

        var urls = new List<string>();
        try
        {
            foreach (var f in photos)
            {
                using var stream = f.OpenReadStream();
                urls.Add(isPrivate
                    ? ImageProcessor.Save(stream, Private, "/api/admin/report-files").Url
                    : ImageProcessor.Save(stream, Public).Url);
            }
        }
        catch (InvalidDataException)
        {
            return (null, "One of the files is not a JPG, PNG or WebP photo.");
        }
        return (urls, null);
    }
}
