namespace AutoImage;

/// <summary>
/// Output encoding formats supported by <see cref="AutoImageEditor"/>. Encoding for every
/// format is performed entirely by SkiaSharp; AutoImage contains no codec logic of its own.
/// </summary>
public enum AutoImageFormat
{
    Png,
    Jpeg,
    Webp,
    Bmp,
    Gif
}
