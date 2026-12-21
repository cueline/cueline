using Cueline.Render.Scan;

using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Cueline.Ocr.Windows;

/// <summary>
/// Reads the text in a picture with <c>Windows.Media.Ocr</c>, the OCR engine every Windows 10 and 11
/// has. It reads the languages whose OCR pack is installed — usually the languages of the user's
/// own Windows — and nothing else is needed.
/// </summary>
internal sealed class WindowsTextReader : ITextReader
{
    private readonly OcrEngine _engine;

    private WindowsTextReader(OcrEngine engine, string language)
    {
        _engine = engine;
        Name = $"Windows OCR ({language})";
    }

    /// <inheritdoc />
    public string Name { get; }

    /// <summary>
    /// A reader for <paramref name="language"/> when Windows has its OCR pack, otherwise for the user's
    /// own languages, otherwise for any language Windows has. Fails, saying how to add one, when
    /// Windows has none at all.
    /// </summary>
    public static ITextReader Create(string? language)
    {
        if (language is not null && Pick(language) is { } wanted && OcrEngine.TryCreateFromLanguage(wanted) is { } exact)
            return new WindowsTextReader(exact, wanted.LanguageTag);

        if (OcrEngine.TryCreateFromUserProfileLanguages() is { } profile)
            return new WindowsTextReader(profile, profile.RecognizerLanguage.LanguageTag);

        if (OcrEngine.AvailableRecognizerLanguages is [var any, ..] && OcrEngine.TryCreateFromLanguage(any) is { } first)
            return new WindowsTextReader(first, any.LanguageTag);

        throw new InvalidOperationException(
            "Windows has no OCR language installed. Add one in Settings › Time & language › Language & region " +
            "(a language's options › Optical character recognition), or as an administrator: " +
            "Add-WindowsCapability -Online -Name \"Language.OCR~~~en-US~0.0.1.0\"");
    }

    /// <summary>The OCR languages Windows has installed, by their tags.</summary>
    public static IReadOnlyList<string> Languages()
        => [.. OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag)];

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> ReadLinesAsync(string imagePath, CancellationToken cancellationToken)
    {
        var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath)).AsTask(cancellationToken);
        using IRandomAccessStream stream = await file.OpenAsync(FileAccessMode.Read).AsTask(cancellationToken);
        var decoder = await BitmapDecoder.CreateAsync(stream).AsTask(cancellationToken);
        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied).AsTask(cancellationToken);

        if (bitmap.PixelWidth > OcrEngine.MaxImageDimension || bitmap.PixelHeight > OcrEngine.MaxImageDimension)
            throw new InvalidOperationException(
                $"{imagePath} is {bitmap.PixelWidth}x{bitmap.PixelHeight}; Windows' OCR reads pictures up to {OcrEngine.MaxImageDimension} pixels a side.");

        var result = await _engine.RecognizeAsync(bitmap).AsTask(cancellationToken);

        return [.. result.Lines.Select(l => l.Text)];
    }

    /// <summary>The installed OCR language that matches <paramref name="language"/>: <c>pl</c> matches <c>pl</c> and <c>pl-PL</c>.</summary>
    private static Language? Pick(string language)
    {
        var primary = language.Split('-', '_')[0];

        return OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => string.Equals(l.LanguageTag, language, StringComparison.OrdinalIgnoreCase))
            ?? OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => string.Equals(l.LanguageTag.Split('-')[0], primary, StringComparison.OrdinalIgnoreCase));
    }
}
