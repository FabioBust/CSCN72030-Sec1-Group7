using System.IO;

namespace AquaGuard.Core;

public sealed class HabitatCamera(string? root)
{
    public string? FindSnapshot(string habitatId)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(habitatId)
            || Path.GetFileName(habitatId) != habitatId || habitatId is "." or "..")
            return null;

        string path = Path.Combine(root, habitatId, "camera.png");
        return File.Exists(path) ? path : null;
    }
}
