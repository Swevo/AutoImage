using FluentAssertions;
using SkiaSharp;
using Xunit;

namespace AutoImage.Tests;

public class AutoImageEditorTests
{
    private static byte[] CreateTestImage(int width, int height, SKColor color)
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

    [Fact]
    public void Load_reads_dimensions_from_source_image()
    {
        var bytes = CreateTestImage(100, 50, SKColors.Red);
        using var stream = new MemoryStream(bytes);

        using var editor = AutoImageEditor.Load(stream);

        editor.Width.Should().Be(100);
        editor.Height.Should().Be(50);
    }

    [Fact]
    public void Resize_stretch_produces_exact_target_dimensions()
    {
        using var stream = new MemoryStream(CreateTestImage(200, 100, SKColors.Blue));
        using var editor = AutoImageEditor.Load(stream);

        editor.Resize(50, 50, AutoImageResizeMode.Stretch);

        editor.Width.Should().Be(50);
        editor.Height.Should().Be(50);
    }

    [Fact]
    public void Resize_fit_preserves_aspect_ratio_within_bounds()
    {
        using var stream = new MemoryStream(CreateTestImage(200, 100, SKColors.Green));
        using var editor = AutoImageEditor.Load(stream);

        editor.Resize(50, 50, AutoImageResizeMode.Fit);

        editor.Width.Should().Be(50);
        editor.Height.Should().Be(25);
    }

    [Fact]
    public void Resize_cover_fills_exact_target_dimensions()
    {
        using var stream = new MemoryStream(CreateTestImage(200, 100, SKColors.Yellow));
        using var editor = AutoImageEditor.Load(stream);

        editor.Resize(60, 60, AutoImageResizeMode.Cover);

        editor.Width.Should().Be(60);
        editor.Height.Should().Be(60);
    }

    [Fact]
    public void Crop_extracts_requested_subregion_dimensions()
    {
        using var stream = new MemoryStream(CreateTestImage(100, 100, SKColors.Purple));
        using var editor = AutoImageEditor.Load(stream);

        editor.Crop(10, 10, 30, 20);

        editor.Width.Should().Be(30);
        editor.Height.Should().Be(20);
    }

    [Fact]
    public void Crop_out_of_bounds_throws()
    {
        using var stream = new MemoryStream(CreateTestImage(50, 50, SKColors.Orange));
        using var editor = AutoImageEditor.Load(stream);

        var act = () => editor.Crop(40, 40, 20, 20);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Rotate90_swaps_width_and_height()
    {
        using var stream = new MemoryStream(CreateTestImage(80, 40, SKColors.Cyan));
        using var editor = AutoImageEditor.Load(stream);

        editor.Rotate90();

        editor.Width.Should().Be(40);
        editor.Height.Should().Be(80);
    }

    [Fact]
    public void Rotate90_four_turns_returns_to_original_dimensions()
    {
        using var stream = new MemoryStream(CreateTestImage(80, 40, SKColors.Magenta));
        using var editor = AutoImageEditor.Load(stream);

        editor.Rotate90(4);

        editor.Width.Should().Be(80);
        editor.Height.Should().Be(40);
    }

    [Fact]
    public void Grayscale_does_not_change_dimensions()
    {
        using var stream = new MemoryStream(CreateTestImage(30, 30, SKColors.Red));
        using var editor = AutoImageEditor.Load(stream);

        editor.Grayscale();

        editor.Width.Should().Be(30);
        editor.Height.Should().Be(30);
    }

    [Fact]
    public void ToBytes_roundtrips_through_save_and_reload()
    {
        using var stream = new MemoryStream(CreateTestImage(64, 48, SKColors.Teal));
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
        var tempPath = Path.Combine(Path.GetTempPath(), $"autoimage-test-{Guid.NewGuid():N}.jpg");
        try
        {
            using var stream = new MemoryStream(CreateTestImage(40, 40, SKColors.Navy));
            using (var editor = AutoImageEditor.Load(stream))
            {
                editor.Save(tempPath, AutoImageFormat.Jpeg, quality: 80);
            }

            File.Exists(tempPath).Should().BeTrue();
            using var reloaded = AutoImageEditor.Load(tempPath);
            reloaded.Width.Should().Be(40);
            reloaded.Height.Should().Be(40);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }

    [Fact]
    public void Dispose_prevents_further_operations()
    {
        var editor = AutoImageEditor.Load(new MemoryStream(CreateTestImage(20, 20, SKColors.Black)));
        editor.Dispose();

        var act = () => editor.Resize(10, 10);

        act.Should().Throw<ObjectDisposedException>();
    }
}
