# AutoImage

[![NuGet](https://img.shields.io/nuget/v/Swevo.AutoImage.svg)](https://www.nuget.org/packages/Swevo.AutoImage/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Swevo.AutoImage.svg)](https://www.nuget.org/packages/Swevo.AutoImage/)
[![CI](https://github.com/Swevo/AutoImage/actions/workflows/build.yml/badge.svg)](https://github.com/Swevo/AutoImage/actions/workflows/build.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![.NET 10 Ready](https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet)](#)

**Free, MIT-licensed fluent image processing for .NET.** No revenue threshold, no
commercial license — ever.

## Why AutoImage?

[ImageSharp](https://sixlabors.com/products/imagesharp/) is licensed under the
**Six Labors Split License**: free for individuals, open source projects, and
companies under **$1M annual revenue** — everyone else needs a paid commercial
license, with no exemption for public-sector or non-profit organizations above that
threshold. AutoImage wraps [SkiaSharp](https://github.com/mono/SkiaSharp) (MIT
licensed, Google's Skia graphics engine) behind a small, fluent, ImageSharp-like API
for the operations most apps actually need, fully free for everyone regardless of
revenue.

## What AutoImage actually is

AutoImage is a **thin fluent wrapper**. It contains no image codec, resampling, or
compositing logic of its own — every decode, resize, crop, and encode is performed
by SkiaSharp. AutoImage only provides a small, chainable surface over it:

- `Load` a file path or stream
- `Resize` with `Stretch`, `Fit` (letterbox, preserves aspect ratio), or `Cover`
  (crop-to-fill, like CSS `background-size: cover`)
- `Crop` to an explicit rectangle
- `Rotate90` in 90-degree increments
- Basic filters: `Grayscale`, `Blur`, `Sharpen`, `Brightness`, `Contrast`, `Saturate`
- Text and image watermarks
- `Save` to a file or `ToBytes` in memory, encoding to Png, Jpeg, Webp, Bmp, or Gif

## What AutoImage explicitly does NOT do

Arbitrary-angle rotation and advanced multi-layer compositing are **not
implemented**. These are exactly the areas where a thin wrapper stops adding
value over using SkiaSharp directly — if you need them, use `SkiaSharp` (or
`SKCanvas`/`SKPaint`) directly; AutoImage's `AutoImageEditor` does not hide
access to anything, but also doesn't attempt to wrap every SkiaSharp API.

## Install

```bash
dotnet add package Swevo.AutoImage
```

**Linux/macOS:** SkiaSharp's managed package alone only ships Windows native binaries.
On Linux or macOS, also add the matching native asset package for your platform
(e.g. `dotnet add package SkiaSharp.NativeAssets.Linux`, or `SkiaSharp.NativeAssets.macOS`),
or use a base image that already provides `libSkiaSharp`.

## Quick start

```csharp
using AutoImage;

using var editor = AutoImageEditor.Load("input.jpg");

editor
    .Resize(800, 600, AutoImageResizeMode.Cover)
    .Brightness(0.1f)
    .Saturate(1.2f)
    .Watermark("© Swevo", AutoImageWatermarkPosition.BottomRight, opacity: 0.6f, fontSize: 28f)
    .Save("output.png", AutoImageFormat.Png);
```

Working in memory (e.g. inside an API endpoint):

```csharp
using var editor = AutoImageEditor.Load(uploadedFileStream);
editor.Resize(320, 320, AutoImageResizeMode.Fit);

byte[] thumbnail = editor.ToBytes(AutoImageFormat.Webp, quality: 80);
```

Rotating and cropping:

```csharp
using var editor = AutoImageEditor.Load("photo.jpg");

editor
    .Rotate90()                 // 90 degrees clockwise
    .Crop(x: 0, y: 0, width: 500, height: 500);
```

Applying filters:

```csharp
using var editor = AutoImageEditor.Load("portrait.jpg");

editor
    .Blur(1.5f, 1.5f)
    .Sharpen()
    .Contrast(0.15f)
    .Save("portrait-enhanced.jpg", AutoImageFormat.Jpeg, quality: 90);
```

Adding watermarks:

```csharp
using AutoImage;
using SkiaSharp;

using var editor = AutoImageEditor.Load("photo.jpg");
using var logo = SKBitmap.Decode("logo.png");

editor
    .Watermark("Draft", AutoImageWatermarkPosition.TopLeft, opacity: 0.35f, fontSize: 48f, color: SKColors.White)
    .Watermark(logo, AutoImageWatermarkPosition.BottomRight, opacity: 0.85f, scale: 0.5f)
    .Save("watermarked.png", AutoImageFormat.Png);
```

Or load the watermark image from a file path:

```csharp
using var editor = AutoImageEditor.Load("photo.jpg");

editor
    .WatermarkImage("logo.png", AutoImageWatermarkPosition.BottomRight, opacity: 0.85f, scale: 0.5f)
    .Save("watermarked.png", AutoImageFormat.Png);
```

## Resize modes

| Mode      | Behavior                                                                 |
|-----------|---------------------------------------------------------------------------|
| `Stretch` | Scales width/height independently to exactly match the target size (may distort aspect ratio). |
| `Fit`     | Scales to fit entirely within the target size, preserving aspect ratio (result may be smaller than the target on one axis). |
| `Cover`   | Crops to the target aspect ratio first, then scales to exactly fill the target size. |

## Related Swevo packages

- [FluentPdf](https://github.com/Swevo/FluentPdf) — free QuestPDF alternative
- [FluentExcel](https://github.com/Swevo/FluentExcel) — free EPPlus alternative
- [AutoAuth](https://github.com/Swevo/AutoAuth) — free Duende IdentityServer alternative

## Related Packages

| Package | Downloads | Description |
|---|---|---|
| [Swevo.AutoBus](https://www.nuget.org/packages/Swevo.AutoBus) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoBus.svg)](https://www.nuget.org/packages/Swevo.AutoBus) | Free, MIT-licensed in-process message bus for  |
| [Swevo.AutoBus.RabbitMQ](https://www.nuget.org/packages/Swevo.AutoBus.RabbitMQ) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoBus.RabbitMQ.svg)](https://www.nuget.org/packages/Swevo.AutoBus.RabbitMQ) | RabbitMQ transport for AutoBus |
| [Swevo.AutoAssert](https://www.nuget.org/packages/Swevo.AutoAssert) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoAssert.svg)](https://www.nuget.org/packages/Swevo.AutoAssert) | Free, MIT-licensed fluent assertions for  |
| [Swevo.AutoAuth](https://www.nuget.org/packages/Swevo.AutoAuth) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoAuth.svg)](https://www.nuget.org/packages/Swevo.AutoAuth) | A free, MIT-licensed fluent configuration wrapper around OpenIddict for building OAuth2/OIDC token servers in ASP |
| [Swevo.AutoAudit](https://www.nuget.org/packages/Swevo.AutoAudit) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoAudit.svg)](https://www.nuget.org/packages/Swevo.AutoAudit) | Compile-time audit field generation for EF Core entities using Roslyn source generators |
| [Swevo.AutoResult](https://www.nuget.org/packages/Swevo.AutoResult) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoResult.svg)](https://www.nuget.org/packages/Swevo.AutoResult) | Compile-time Result<T> monad for  |
| [Swevo.AutoGuard](https://www.nuget.org/packages/Swevo.AutoGuard) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoGuard.svg)](https://www.nuget.org/packages/Swevo.AutoGuard) | Compile-time guard clauses for  |
| [Swevo.AutoFeatureFlag](https://www.nuget.org/packages/Swevo.AutoFeatureFlag) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoFeatureFlag.svg)](https://www.nuget.org/packages/Swevo.AutoFeatureFlag) | Compile-time feature flag stubs for  |
| [Swevo.AutoTestData](https://www.nuget.org/packages/Swevo.AutoTestData) | [![Downloads](https://img.shields.io/nuget/dt/Swevo.AutoTestData.svg)](https://www.nuget.org/packages/Swevo.AutoTestData) | Compile-time test data builders for  |

---

## License

MIT
