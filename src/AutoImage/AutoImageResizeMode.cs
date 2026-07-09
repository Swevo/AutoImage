namespace AutoImage;

/// <summary>
/// Controls how <see cref="AutoImageEditor.Resize"/> maps the source image onto the
/// requested target dimensions.
/// </summary>
public enum AutoImageResizeMode
{
    /// <summary>Scales width and height independently to exactly match the target size (may distort aspect ratio).</summary>
    Stretch,

    /// <summary>Scales to fit entirely within the target size, preserving aspect ratio (result may be smaller than the target on one axis).</summary>
    Fit,

    /// <summary>Crops to the target aspect ratio first, then scales to exactly fill the target size (like CSS `background-size: cover`).</summary>
    Cover
}
