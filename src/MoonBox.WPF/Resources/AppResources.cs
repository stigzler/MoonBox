using System.Drawing;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MoonBox.WPF.Resources;

/// <summary>
/// Image assets shipped as raw embedded files rather than resx entries.
/// A resx <see cref="System.Drawing.Bitmap"/> is stored in a preserialized format that requires
/// System.Resources.Extensions when read, and LaunchBox loads its own copy of that assembly.
/// </summary>
public static class AppResources
{
    private const string Icon32ResourceName = "MoonBox.WPF.Resources.icon-32px.png";

    private static readonly Lazy<Image> LazyIcon32 = new(() => LoadImage(Icon32ResourceName));

    private static readonly Lazy<ImageSource> LazyIcon32Source = new(() => LoadImageSource(Icon32ResourceName));

    internal static Image Icon32 => LazyIcon32.Value;

    /// <summary>
    /// WPF form of <see cref="Icon32"/> for use from XAML. These assets are embedded as raw manifest
    /// resources, which pack URIs cannot resolve, so they have to be handed to the UI as an <see cref="ImageSource"/>.
    /// </summary>
    public static ImageSource Icon32Source => LazyIcon32Source.Value;

    private static Image LoadImage(string resourceName)
    {
        using Stream resource = OpenResource(resourceName);

        var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        buffer.Position = 0;

        // GDI+ keeps reading from the stream for the bitmap's lifetime, so the buffer is intentionally not disposed.
        return new Bitmap(buffer);
    }

    private static ImageSource LoadImageSource(string resourceName)
    {
        using Stream resource = OpenResource(resourceName);

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.StreamSource = resource;
        // OnLoad decodes immediately, so the stream can safely be disposed on leaving this method.
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.EndInit();
        bitmap.Freeze();

        return bitmap;
    }

    private static Stream OpenResource(string resourceName) =>
        typeof(AppResources).Assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource '{resourceName}' was not found.");
}
