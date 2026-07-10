using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace AutoImage.Tests;

public class AutoImageEditorTests
{
    private static byte[] CreateSolidTestImage(int width, int height, SKColor color)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(color);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static byte[] CreateSplitTestImage(int width, int height, SKColor leftColor, SKColor rightColor)
    {
        using var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        canvas.DrawRect(new SKRect(0, 0, width / 2f, height), new SKPaint { Color = leftColor });
        canvas.DrawRect(new SKRect(width / 2f, 0, width, height), new SKPaint { Color = rightColor });

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static SKColor GetPixel(AutoImageEditor editor, int x, int y)
    {
        using var bitmap = SKBitmap.Decode(editor.ToBytes(AutoImageFormat.Png));
        bitmap.Should().NotBeNull();
        return bitmap!.GetPixel(x, y);
    }

    private static string CreateArtifactPath(string fileName)
    {
        var directory = Path.Combine(AppContext.BaseDirectory, "artifacts");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, fileName);
    }

    [Fact]
    public void Load_reads_dimensions_from_source_image()
    {
        var bytes = CreateSolidTestImage(100, 50, SKColors.Red);
        using var stream = new MemoryStream(bytes);

        using var editor = AutoImageEditor.Load(stream);

        editor.Width.Should().Be(100);
        editor.Height.Should().Be(50);
    }

    [Fact]
    public void Resize_stretch_produces_exact_target_dimensions()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(200, 100, SKColors.Blue));
        using var editor = AutoImageEditor.Load(stream);

        editor.Resize(50, 50, AutoImageResizeMode.Stretch);

        editor.Width.Should().Be(50);
        editor.Height.Should().Be(50);
    }

    [Fact]
    public void Resize_fit_preserves_aspect_ratio_within_bounds()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(200, 100, SKColors.Green));
        using var editor = AutoImageEditor.Load(stream);

        editor.Resize(50, 50, AutoImageResizeMode.Fit);

        editor.Width.Should().Be(50);
        editor.Height.Should().Be(25);
    }

    [Fact]
    public void Resize_cover_fills_exact_target_dimensions()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(200, 100, SKColors.Yellow));
        using var editor = AutoImageEditor.Load(stream);

        editor.Resize(60, 60, AutoImageResizeMode.Cover);

        editor.Width.Should().Be(60);
        editor.Height.Should().Be(60);
    }

    [Fact]
    public void Crop_extracts_requested_subregion_dimensions()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(100, 100, SKColors.Purple));
        using var editor = AutoImageEditor.Load(stream);

        editor.Crop(10, 10, 30, 20);

        editor.Width.Should().Be(30);
        editor.Height.Should().Be(20);
    }

    [Fact]
    public void Crop_out_of_bounds_throws()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(50, 50, SKColors.Orange));
        using var editor = AutoImageEditor.Load(stream);

        var act = () => editor.Crop(40, 40, 20, 20);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Rotate90_swaps_width_and_height()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(80, 40, SKColors.Cyan));
        using var editor = AutoImageEditor.Load(stream);

        editor.Rotate90();

        editor.Width.Should().Be(40);
        editor.Height.Should().Be(80);
    }

    [Fact]
    public void Rotate90_four_turns_returns_to_original_dimensions()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(80, 40, SKColors.Magenta));
        using var editor = AutoImageEditor.Load(stream);

        editor.Rotate90(4);

        editor.Width.Should().Be(80);
        editor.Height.Should().Be(40);
    }

    [Fact]
    public void Grayscale_does_not_change_dimensions()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(30, 30, SKColors.Red));
        using var editor = AutoImageEditor.Load(stream);

        editor.Grayscale();

        editor.Width.Should().Be(30);
        editor.Height.Should().Be(30);
    }

    [Fact]
    public void Blur_softens_a_hard_edge_without_changing_dimensions()
    {
        using var stream = new MemoryStream(CreateSplitTestImage(40, 10, SKColors.Black, SKColors.White));
        using var editor = AutoImageEditor.Load(stream);

        editor.Blur(3f, 3f);

        editor.Width.Should().Be(40);
        editor.Height.Should().Be(10);

        var seamPixel = GetPixel(editor, 19, 5);
        seamPixel.Red.Should().BeGreaterThan((byte)0);
        seamPixel.Red.Should().BeLessThan((byte)255);
    }

    [Fact]
    public void Sharpen_changes_pixel_values_on_a_soft_edge()
    {
        using var stream = new MemoryStream(CreateSplitTestImage(40, 10, SKColors.Black, SKColors.White));
        using var editor = AutoImageEditor.Load(stream);
        editor.Blur(3f, 3f);

        var before = GetPixel(editor, 18, 5);

        editor.Sharpen();

        var after = GetPixel(editor, 18, 5);
        after.Red.Should().NotBe(before.Red);
    }

    [Fact]
    public void Brightness_increases_channel_values()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(10, 10, new SKColor(100, 110, 120)));
        using var editor = AutoImageEditor.Load(stream);

        editor.Brightness(0.2f);

        var pixel = GetPixel(editor, 5, 5);
        pixel.Red.Should().BeGreaterThan((byte)100);
        pixel.Green.Should().BeGreaterThan((byte)110);
        pixel.Blue.Should().BeGreaterThan((byte)120);
    }

    [Fact]
    public void Contrast_adjusts_pixel_values()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(10, 10, new SKColor(200, 180, 160)));
        using var editor = AutoImageEditor.Load(stream);

        editor.Contrast(0.5f);

        var pixel = GetPixel(editor, 5, 5);
        pixel.Red.Should().BeGreaterThan((byte)200);
        pixel.Green.Should().BeGreaterThan((byte)180);
        pixel.Blue.Should().BeGreaterThan((byte)160);
    }

    [Fact]
    public void Saturate_zero_reduces_image_to_grayscale()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(10, 10, new SKColor(120, 80, 40)));
        using var editor = AutoImageEditor.Load(stream);

        editor.Saturate(0f);

        var pixel = GetPixel(editor, 5, 5);
        pixel.Red.Should().Be(pixel.Green);
        pixel.Green.Should().Be(pixel.Blue);
    }

    [Fact]
    public void Text_watermark_draws_colored_text_onto_image()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(240, 120, SKColors.Black));
        using var editor = AutoImageEditor.Load(stream);

        editor.Watermark("TEST", AutoImageWatermarkPosition.Center, opacity: 1f, fontSize: 56f, color: SKColors.Lime);

        editor.Width.Should().Be(240);
        editor.Height.Should().Be(120);

        using var bitmap = SKBitmap.Decode(editor.ToBytes(AutoImageFormat.Png));
        bitmap!.Pixels.Should().Contain(pixel => pixel.Green > 200 && pixel.Red < 60 && pixel.Blue < 60);
    }

    [Fact]
    public void Image_watermark_from_bitmap_draws_overlay_at_requested_position()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(40, 40, SKColors.White));
        using var editor = AutoImageEditor.Load(stream);
        using var watermark = new SKBitmap(10, 10);
        using (var canvas = new SKCanvas(watermark))
        {
            canvas.Clear(SKColors.Red);
        }

        editor.Watermark(watermark, AutoImageWatermarkPosition.Center, opacity: 1f, padding: 0f);

        var centerPixel = GetPixel(editor, 20, 20);
        centerPixel.Red.Should().BeGreaterThan((byte)200);
        centerPixel.Green.Should().BeLessThan((byte)60);
        centerPixel.Blue.Should().BeLessThan((byte)60);
    }

    [Fact]
    public void Image_watermark_from_file_draws_overlay()
    {
        var watermarkPath = CreateArtifactPath($"watermark-{Guid.NewGuid():N}.png");

        try
        {
            File.WriteAllBytes(watermarkPath, CreateSolidTestImage(8, 8, SKColors.Blue));

            using var stream = new MemoryStream(CreateSolidTestImage(30, 30, SKColors.White));
            using var editor = AutoImageEditor.Load(stream);

            editor.WatermarkImage(watermarkPath, AutoImageWatermarkPosition.TopLeft, opacity: 1f, padding: 0f);

            var topLeftPixel = GetPixel(editor, 1, 1);
            topLeftPixel.Blue.Should().BeGreaterThan((byte)200);
            topLeftPixel.Red.Should().BeLessThan((byte)60);
            topLeftPixel.Green.Should().BeLessThan((byte)60);
        }
        finally
        {
            if (File.Exists(watermarkPath))
            {
                File.Delete(watermarkPath);
            }
        }
    }

    [Fact]
    public void ToBytes_roundtrips_through_save_and_reload()
    {
        using var stream = new MemoryStream(CreateSolidTestImage(64, 48, SKColors.Teal));
        using var editor = AutoImageEditor.Load(stream);
        editor.Resize(32, 24);

        var pngBytes = editor.ToBytes(AutoImageFormat.Png);

        using var reloaded = AutoImageEditor.Load(new MemoryStream(pngBytes));
        reloaded.Width.Should().Be(32);
        reloaded.Height.Should().Be(24);
    }

    [Fact]
    public void Save_writes_file_that_can_be_reloaded()
    {
        var outputPath = CreateArtifactPath($"saved-{Guid.NewGuid():N}.jpg");

        try
        {
            using var stream = new MemoryStream(CreateSolidTestImage(40, 40, SKColors.Navy));
            using (var editor = AutoImageEditor.Load(stream))
            {
                editor.Save(outputPath, AutoImageFormat.Jpeg, quality: 80);
            }

            File.Exists(outputPath).Should().BeTrue();
            using var reloaded = AutoImageEditor.Load(outputPath);
            reloaded.Width.Should().Be(40);
            reloaded.Height.Should().Be(40);
        }
        finally
        {
            if (File.Exists(outputPath))
            {
                File.Delete(outputPath);
            }
        }
    }

    [Fact]
    public void Dispose_prevents_further_operations()
    {
        var editor = AutoImageEditor.Load(new MemoryStream(CreateSolidTestImage(20, 20, SKColors.Black)));
        editor.Dispose();

        var act = () => editor.Resize(10, 10);

        act.Should().Throw<ObjectDisposedException>();
    }
}
