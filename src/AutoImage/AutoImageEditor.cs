using SkiaSharp;

namespace AutoImage;

/// <summary>
/// A thin, fluent wrapper around SkiaSharp for common image editing operations: load,
/// resize (stretch/fit/cover), crop, 90-degree rotation, basic filters, watermarks,
/// and encode/save. AutoImage contains no image codec or resampling logic of its own
/// — every decode, resample, composite, and encode operation is delegated to
/// SkiaSharp (MIT licensed). Arbitrary-angle rotation and advanced multi-layer
/// compositing are explicitly out of scope; use SkiaSharp directly for those.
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
        ApplyColorMatrix(
        [
            0.299f, 0.587f, 0.114f, 0, 0,
            0.299f, 0.587f, 0.114f, 0, 0,
            0.299f, 0.587f, 0.114f, 0, 0,
            0, 0, 0, 1, 0
        ]);
        return this;
    }

    public AutoImageEditor Blur(float sigmaX, float sigmaY)
    {
        ThrowIfDisposed();
        if (sigmaX <= 0) throw new ArgumentOutOfRangeException(nameof(sigmaX), "Sigma X must be greater than zero.");
        if (sigmaY <= 0) throw new ArgumentOutOfRangeException(nameof(sigmaY), "Sigma Y must be greater than zero.");

        using var filter = SKImageFilter.CreateBlur(sigmaX, sigmaY)
            ?? throw new InvalidOperationException("Blur operation failed.");
        ApplyImageFilter(filter);
        return this;
    }

    public AutoImageEditor Sharpen()
    {
        ThrowIfDisposed();

        using var filter = SKImageFilter.CreateMatrixConvolution(
            new SKSizeI(3, 3),
            [0, -1, 0, -1, 5, -1, 0, -1, 0],
            gain: 1f,
            bias: 0f,
            kernelOffset: new SKPointI(1, 1),
            tileMode: SKShaderTileMode.Clamp,
            convolveAlpha: true)
            ?? throw new InvalidOperationException("Sharpen operation failed.");

        ApplyImageFilter(filter);
        return this;
    }

    public AutoImageEditor Brightness(float amount)
    {
        ThrowIfDisposed();
        if (amount < -1f || amount > 1f) throw new ArgumentOutOfRangeException(nameof(amount), "Brightness amount must be between -1 and 1.");

        var offset = amount;
        ApplyColorMatrix(
        [
            1, 0, 0, 0, offset,
            0, 1, 0, 0, offset,
            0, 0, 1, 0, offset,
            0, 0, 0, 1, 0
        ]);
        return this;
    }

    public AutoImageEditor Contrast(float amount)
    {
        ThrowIfDisposed();
        if (amount < -1f || amount > 1f) throw new ArgumentOutOfRangeException(nameof(amount), "Contrast amount must be between -1 and 1.");

        var factor = 1f + amount;
        var offset = 0.5f * (1f - factor);
        ApplyColorMatrix(
        [
            factor, 0, 0, 0, offset,
            0, factor, 0, 0, offset,
            0, 0, factor, 0, offset,
            0, 0, 0, 1, 0
        ]);
        return this;
    }

    public AutoImageEditor Saturate(float amount)
    {
        ThrowIfDisposed();
        if (amount < 0f) throw new ArgumentOutOfRangeException(nameof(amount), "Saturation amount must be zero or greater.");

        var inverse = 1f - amount;
        var red = 0.213f * inverse;
        var green = 0.715f * inverse;
        var blue = 0.072f * inverse;

        ApplyColorMatrix(
        [
            red + amount, green, blue, 0, 0,
            red, green + amount, blue, 0, 0,
            red, green, blue + amount, 0, 0,
            0, 0, 0, 1, 0
        ]);
        return this;
    }

    public AutoImageEditor Watermark(
        string text,
        AutoImageWatermarkPosition position = AutoImageWatermarkPosition.BottomRight,
        float opacity = 0.5f,
        float fontSize = 24f,
        SKColor? color = null,
        float padding = 12f)
    {
        ThrowIfDisposed();
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Watermark text cannot be null, empty, or whitespace.", nameof(text));
        ValidateOpacity(opacity);
        if (fontSize <= 0) throw new ArgumentOutOfRangeException(nameof(fontSize), "Font size must be greater than zero.");
        if (padding < 0) throw new ArgumentOutOfRangeException(nameof(padding), "Padding must be zero or greater.");

        using var paint = new SKPaint
        {
            IsAntialias = true,
            TextSize = fontSize,
            Color = (color ?? SKColors.White).WithAlpha(ToAlpha(opacity))
        };

        var bounds = new SKRect();
        paint.MeasureText(text, ref bounds);

        var result = CloneCurrentBitmap();
        using (var canvas = new SKCanvas(result))
        {
            var (x, y) = ComputeTextOrigin(bounds, position, padding);
            canvas.DrawText(text, x, y, paint);
        }

        ReplaceBitmap(result);
        return this;
    }

    public AutoImageEditor Watermark(
        SKBitmap watermark,
        AutoImageWatermarkPosition position = AutoImageWatermarkPosition.BottomRight,
        float opacity = 0.5f,
        float scale = 1f,
        float padding = 12f)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(watermark);
        ValidateOpacity(opacity);
        if (scale <= 0) throw new ArgumentOutOfRangeException(nameof(scale), "Scale must be greater than zero.");
        if (padding < 0) throw new ArgumentOutOfRangeException(nameof(padding), "Padding must be zero or greater.");

        var overlayWidth = Math.Max(1, (int)Math.Round(watermark.Width * scale));
        var overlayHeight = Math.Max(1, (int)Math.Round(watermark.Height * scale));
        var destination = ComputeOverlayDestination(position, overlayWidth, overlayHeight, padding);

        var result = CloneCurrentBitmap();
        using (var canvas = new SKCanvas(result))
        using (var paint = new SKPaint
        {
            IsAntialias = true,
            FilterQuality = SKFilterQuality.High,
            Color = SKColors.White.WithAlpha(ToAlpha(opacity))
        })
        {
            canvas.DrawBitmap(watermark, destination, paint);
        }

        ReplaceBitmap(result);
        return this;
    }

    public AutoImageEditor WatermarkImage(
        string path,
        AutoImageWatermarkPosition position = AutoImageWatermarkPosition.BottomRight,
        float opacity = 0.5f,
        float scale = 1f,
        float padding = 12f)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(path);

        using var watermark = SKBitmap.Decode(path)
            ?? throw new InvalidDataException("Unable to decode watermark image data — the file is not a supported image format.");
        return Watermark(watermark, position, opacity, scale, padding);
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

    private void ApplyColorMatrix(float[] matrix)
    {
        using var colorFilter = SKColorFilter.CreateColorMatrix(matrix)
            ?? throw new InvalidOperationException("Color filter operation failed.");
        using var paint = new SKPaint { ColorFilter = colorFilter };
        ReplaceBitmap(RenderWithPaint(paint));
    }

    private void ApplyImageFilter(SKImageFilter filter)
    {
        using var paint = new SKPaint
        {
            IsAntialias = true,
            ImageFilter = filter
        };

        ReplaceBitmap(RenderWithPaint(paint));
    }

    private SKBitmap RenderWithPaint(SKPaint paint)
    {
        var result = new SKBitmap(_bitmap.Width, _bitmap.Height, _bitmap.ColorType, _bitmap.AlphaType);
        using var canvas = new SKCanvas(result);
        canvas.DrawBitmap(_bitmap, 0, 0, paint);
        return result;
    }

    private SKBitmap CloneCurrentBitmap()
    {
        var clone = new SKBitmap(_bitmap.Width, _bitmap.Height, _bitmap.ColorType, _bitmap.AlphaType);
        using var canvas = new SKCanvas(clone);
        canvas.DrawBitmap(_bitmap, 0, 0);
        return clone;
    }

    private (float X, float Y) ComputeTextOrigin(SKRect bounds, AutoImageWatermarkPosition position, float padding)
    {
        var x = position switch
        {
            AutoImageWatermarkPosition.TopLeft or AutoImageWatermarkPosition.BottomLeft => padding - bounds.Left,
            AutoImageWatermarkPosition.TopRight or AutoImageWatermarkPosition.BottomRight => _bitmap.Width - padding - bounds.Right,
            AutoImageWatermarkPosition.Center => ((_bitmap.Width - bounds.Width) / 2f) - bounds.Left,
            _ => throw new ArgumentOutOfRangeException(nameof(position))
        };

        var y = position switch
        {
            AutoImageWatermarkPosition.TopLeft or AutoImageWatermarkPosition.TopRight => padding - bounds.Top,
            AutoImageWatermarkPosition.BottomLeft or AutoImageWatermarkPosition.BottomRight => _bitmap.Height - padding - bounds.Bottom,
            AutoImageWatermarkPosition.Center => ((_bitmap.Height - bounds.Height) / 2f) - bounds.Top,
            _ => throw new ArgumentOutOfRangeException(nameof(position))
        };

        return (x, y);
    }

    private SKRect ComputeOverlayDestination(AutoImageWatermarkPosition position, int overlayWidth, int overlayHeight, float padding)
    {
        var x = position switch
        {
            AutoImageWatermarkPosition.TopLeft or AutoImageWatermarkPosition.BottomLeft => padding,
            AutoImageWatermarkPosition.TopRight or AutoImageWatermarkPosition.BottomRight => _bitmap.Width - padding - overlayWidth,
            AutoImageWatermarkPosition.Center => (_bitmap.Width - overlayWidth) / 2f,
            _ => throw new ArgumentOutOfRangeException(nameof(position))
        };

        var y = position switch
        {
            AutoImageWatermarkPosition.TopLeft or AutoImageWatermarkPosition.TopRight => padding,
            AutoImageWatermarkPosition.BottomLeft or AutoImageWatermarkPosition.BottomRight => _bitmap.Height - padding - overlayHeight,
            AutoImageWatermarkPosition.Center => (_bitmap.Height - overlayHeight) / 2f,
            _ => throw new ArgumentOutOfRangeException(nameof(position))
        };

        return new SKRect(x, y, x + overlayWidth, y + overlayHeight);
    }

    private static void ValidateOpacity(float opacity)
    {
        if (opacity < 0f || opacity > 1f) throw new ArgumentOutOfRangeException(nameof(opacity), "Opacity must be between 0 and 1.");
    }

    private static byte ToAlpha(float opacity) => (byte)Math.Round(opacity * byte.MaxValue);

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(AutoImageEditor));
    }
}
