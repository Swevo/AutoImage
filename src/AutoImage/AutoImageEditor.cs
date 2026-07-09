using SkiaSharp;

namespace AutoImage;

/// <summary>
/// A thin, fluent wrapper around SkiaSharp for common image editing operations: load,
/// resize (stretch/fit/cover), crop, 90-degree rotation, grayscale, and encode/save.
/// AutoImage contains no image codec or resampling logic of its own — every decode,
/// resample, composite, and encode operation is delegated to SkiaSharp (MIT licensed).
/// Arbitrary-angle rotation, filters beyond grayscale, and advanced compositing are
/// explicitly out of scope; use SkiaSharp directly for those.
/// </summary>
public sealed class AutoImageEditor : IDisposable
{
    private SKBitmap _bitmap;
    private bool _disposed;

    private AutoImageEditor(SKBitmap bitmap)
    {
        _bitmap = bitmap;
    }

    public int Width => _bitmap.Width;
    public int Height => _bitmap.Height;

    public static AutoImageEditor Load(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static AutoImageEditor Load(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var bitmap = SKBitmap.Decode(stream) ?? throw new InvalidDataException("Unable to decode image data — the stream is not a supported image format.");
        return new AutoImageEditor(bitmap);
    }

    public AutoImageEditor Resize(int width, int height, AutoImageResizeMode mode = AutoImageResizeMode.Stretch)
    {
        ThrowIfDisposed();
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Width must be greater than zero.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Height must be greater than zero.");

        switch (mode)
        {
            case AutoImageResizeMode.Cover:
                CropToAspectRatio(width, height);
                ReplaceBitmap(ResizeExact(_bitmap, width, height));
                break;

            case AutoImageResizeMode.Fit:
                var (fitWidth, fitHeight) = ComputeFitDimensions(width, height);
                ReplaceBitmap(ResizeExact(_bitmap, fitWidth, fitHeight));
                break;

            case AutoImageResizeMode.Stretch:
                ReplaceBitmap(ResizeExact(_bitmap, width, height));
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(mode));
        }

        return this;
    }

    public AutoImageEditor Crop(int x, int y, int width, int height)
    {
        ThrowIfDisposed();
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width), "Width must be greater than zero.");
        if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height), "Height must be greater than zero.");
        if (x < 0 || y < 0 || x + width > _bitmap.Width || y + height > _bitmap.Height)
            throw new ArgumentOutOfRangeException(nameof(x), "Crop rectangle falls outside the image bounds.");

        ReplaceBitmap(CropBitmap(_bitmap, new SKRectI(x, y, x + width, y + height)));
        return this;
    }

    /// <summary>Rotates the image clockwise in 90-degree increments (0, 90, 180, or 270).</summary>
    public AutoImageEditor Rotate90(int quarterTurnsClockwise = 1)
    {
        ThrowIfDisposed();
        var turns = ((quarterTurnsClockwise % 4) + 4) % 4;
        for (var i = 0; i < turns; i++)
        {
            ReplaceBitmap(RotateOnce(_bitmap));
        }
        return this;
    }

    public AutoImageEditor Grayscale()
    {
        ThrowIfDisposed();
        using var paint = new SKPaint
        {
            ColorFilter = SKColorFilter.CreateColorMatrix(
            [
                0.299f, 0.587f, 0.114f, 0, 0,
                0.299f, 0.587f, 0.114f, 0, 0,
                0.299f, 0.587f, 0.114f, 0, 0,
                0, 0, 0, 1, 0
            ])
        };

        var result = new SKBitmap(_bitmap.Width, _bitmap.Height, _bitmap.ColorType, _bitmap.AlphaType);
        using (var canvas = new SKCanvas(result))
        {
            canvas.DrawBitmap(_bitmap, 0, 0, paint);
        }
        ReplaceBitmap(result);
        return this;
    }

    public void Save(string path, AutoImageFormat format = AutoImageFormat.Png, int quality = 90)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(path);
        using var stream = File.Create(path);
        Encode(stream, format, quality);
    }

    public byte[] ToBytes(AutoImageFormat format = AutoImageFormat.Png, int quality = 90)
    {
        ThrowIfDisposed();
        using var stream = new MemoryStream();
        Encode(stream, format, quality);
        return stream.ToArray();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _bitmap.Dispose();
        _disposed = true;
    }

    private void Encode(Stream destination, AutoImageFormat format, int quality)
    {
        if (quality < 1 || quality > 100) throw new ArgumentOutOfRangeException(nameof(quality), "Quality must be between 1 and 100.");

        var skFormat = format switch
        {
            AutoImageFormat.Png => SKEncodedImageFormat.Png,
            AutoImageFormat.Jpeg => SKEncodedImageFormat.Jpeg,
            AutoImageFormat.Webp => SKEncodedImageFormat.Webp,
            AutoImageFormat.Bmp => SKEncodedImageFormat.Bmp,
            AutoImageFormat.Gif => SKEncodedImageFormat.Gif,
            _ => throw new ArgumentOutOfRangeException(nameof(format))
        };

        using var image = SKImage.FromBitmap(_bitmap);
        using var data = image.Encode(skFormat, quality) ?? throw new InvalidOperationException($"Failed to encode image as {format}.");
        data.SaveTo(destination);
    }

    private void ReplaceBitmap(SKBitmap replacement)
    {
        if (ReferenceEquals(replacement, _bitmap)) return;
        _bitmap.Dispose();
        _bitmap = replacement;
    }

    private void CropToAspectRatio(int targetWidth, int targetHeight)
    {
        var targetRatio = (double)targetWidth / targetHeight;
        var sourceRatio = (double)_bitmap.Width / _bitmap.Height;

        int cropWidth = _bitmap.Width, cropHeight = _bitmap.Height;
        if (sourceRatio > targetRatio)
        {
            cropWidth = (int)Math.Round(_bitmap.Height * targetRatio);
        }
        else if (sourceRatio < targetRatio)
        {
            cropHeight = (int)Math.Round(_bitmap.Width / targetRatio);
        }

        var x = (_bitmap.Width - cropWidth) / 2;
        var y = (_bitmap.Height - cropHeight) / 2;
        ReplaceBitmap(CropBitmap(_bitmap, new SKRectI(x, y, x + cropWidth, y + cropHeight)));
    }

    private (int Width, int Height) ComputeFitDimensions(int maxWidth, int maxHeight)
    {
        var scale = Math.Min((double)maxWidth / _bitmap.Width, (double)maxHeight / _bitmap.Height);
        var width = Math.Max(1, (int)Math.Round(_bitmap.Width * scale));
        var height = Math.Max(1, (int)Math.Round(_bitmap.Height * scale));
        return (width, height);
    }

    private static SKBitmap CropBitmap(SKBitmap source, SKRectI rect)
    {
        var cropped = new SKBitmap(rect.Width, rect.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(cropped);
        canvas.DrawBitmap(source, rect, new SKRect(0, 0, rect.Width, rect.Height));
        return cropped;
    }

    private static SKBitmap ResizeExact(SKBitmap source, int width, int height)
    {
        var info = new SKImageInfo(width, height, source.ColorType, source.AlphaType);
        return source.Resize(info, SKFilterQuality.High)
            ?? throw new InvalidOperationException("Resize operation failed.");
    }

    private static SKBitmap RotateOnce(SKBitmap source)
    {
        var rotated = new SKBitmap(source.Height, source.Width, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(rotated);
        canvas.Translate(rotated.Width, 0);
        canvas.RotateDegrees(90);
        canvas.DrawBitmap(source, 0, 0);
        return rotated;
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(AutoImageEditor));
    }
}
