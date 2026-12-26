using System.Diagnostics;

using Cueline.Artifacts;
using Cueline.Cli;
using Cueline.Cli.Commands;
using Cueline.Render;
using Cueline.Render.Scan;

namespace Cueline.Tests;

/// <summary>
/// The scan for secrets in a finished film: what counts as one, that its report never prints one
/// whole, and that it runs where it can and says so where it cannot. Every value here is fake — the
/// documentation examples of AWS, the test card numbers card networks publish, made-up addresses.
/// </summary>
public sealed class SecretScanTests : IDisposable
{
    private readonly string root = Path.Combine(
        Path.GetTempPath(), "cueline-tests", Guid.NewGuid().ToString("N"));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>
    /// Why: an e-mail address on screen is the most common thing a film should not show — and the
    /// addresses at domains reserved for examples, and file names OCR misread, are the most common
    /// things it may. Both halves matter: a report full of noise is one nobody reads.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_email_addresses_but_not_example_domains_or_file_names()
    {
        Assert.Equal([new SecretMatch(SecretDetectors.Email, "jane.doe@contoso-demo.net")], SecretDetectors.Find("Signed in as jane.doe@contoso-demo.net"));
        Assert.Single(SecretDetectors.Find("Kontakt: biuro@firma-testowa.com.pl"));

        Assert.Empty(SecretDetectors.Find("Write to support@example.com or help@docs.example.org"));
        Assert.Empty(SecretDetectors.Find("user@app.test and admin@intranet.localhost"));
        Assert.Empty(SecretDetectors.Find("frames/st@p-01.png"));
    }

    /// <summary>
    /// Why: tokens and keys are what costs money when leaked. Each listed kind — JWT,
    /// bearer, AWS, Azure, GitHub, Google — has to be recognised by its shape, including the way
    /// Windows' OCR misreads a capital I as a lower-case l in a key.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_tokens_and_keys_by_their_shape()
    {
        Kind(SecretDetectors.Jwt, "token eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiJkZW1vLXVzZXIifQ.ZmFrZS1zaWduYXR1cmUtMTIz");
        Kind(SecretDetectors.Bearer, "Authorization: Bearer abcDEF123456ghiJKL789xyz");
        Kind(SecretDetectors.AwsKey, "AWS key AKIAIOSFODNN7EXAMPLE");
        Kind(SecretDetectors.AwsKey, "AWS key AKIAlOSFODNN7EXAMPLE");
        Kind(SecretDetectors.GitHubToken, "ghp_" + new string('a', 18) + new string('B', 18));
        Kind(SecretDetectors.GoogleKey, "key=AIza" + new string('x', 20) + "Y7-_" + new string('z', 11));
        Kind(SecretDetectors.AzureKey, "DefaultEndpointsProtocol=https;AccountName=demo;AccountKey=ZmFrZWtleWZha2VrZXlmYWtla2V5ZmFrZWtleQ==");
        Kind(SecretDetectors.PrivateKey, "-----BEGIN RSA PRIVATE KEY-----");
        Kind(SecretDetectors.HighEntropy, "id: q7Xk2Lm9Vb4Nc8Zr1Tw6Hy3Pd5");
    }

    /// <summary>
    /// Why: a password is a label and a value; the value is the secret. A field that shows dots or
    /// stars is hiding its value — that is the safe case and must not be reported, also as OCR reads
    /// a row of dots it does not know (one character repeated). "Token: Generate" is a button.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_a_password_after_its_label_but_not_a_hidden_one()
    {
        Assert.Equal([new SecretMatch(SecretDetectors.Password, "Hunter2-fake!")], SecretDetectors.Find("password: Hunter2-fake!"));
        Assert.Equal("Tajne123", SecretDetectors.Find("Hasło = Tajne123").Single().Value);
        Assert.Empty(SecretDetectors.Find("Password: ••••••••"));
        Assert.Empty(SecretDetectors.Find("Password: ********"));
        Assert.Empty(SecretDetectors.Find("Password: ........"));
        Assert.Empty(SecretDetectors.Find("Password: eeeeeeee"));
        Assert.Empty(SecretDetectors.Find("Token: Generate"));
        Assert.Empty(SecretDetectors.Find("Secret: hidden"));
        Assert.Single(SecretDetectors.Find("Token: x7Kd93mQ"));
    }

    /// <summary>
    /// Why: sixteen digits are a card number only when the Luhn check passes and they start like a
    /// card. Without the check every order number and timestamp in a film would be reported.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_card_numbers_only_when_the_luhn_check_passes()
    {
        Assert.True(SecretDetectors.Luhn("4111111111111111"));
        Assert.False(SecretDetectors.Luhn("4111111111111112"));
        Assert.True(SecretDetectors.Luhn("79927398713"));

        Kind(SecretDetectors.Card, "Card 4111 1111 1111 1111");
        Kind(SecretDetectors.Card, "5555-5555-5555-4444");
        Kind(SecretDetectors.Card, "378282246310005");

        Assert.Empty(SecretDetectors.Find("Order 4111 1111 1111 1112"));
        Assert.Empty(SecretDetectors.Find("Order 1234 5678 9012 3452"));
    }

    /// <summary>
    /// Why: an IBAN is checked by mod-97 — the published examples pass, the same with one digit
    /// changed does not — with or without the spaces it is usually printed with, with a currency
    /// after it, and as a Polish account number written without its "PL".
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_ibans_only_when_their_check_digits_are_right()
    {
        Assert.True(SecretDetectors.IsIban("PL61 1090 1014 0000 0712 1981 2874"));
        Assert.True(SecretDetectors.IsIban("GB82WEST12345698765432"));
        Assert.False(SecretDetectors.IsIban("PL61 1090 1014 0000 0712 1981 2875"));

        Kind(SecretDetectors.Iban, "IBAN PL61 1090 1014 0000 0712 1981 2874");
        Assert.Equal("PL61 1090 1014 0000 0712 1981 2874", SecretDetectors.Find("PL61 1090 1014 0000 0712 1981 2874 PLN").Single().Value);
        Assert.Equal(SecretDetectors.Iban, SecretDetectors.Find("DE89 3704 0044 0532 0130 00 EUR").Single().Kind);
        Assert.Equal(SecretDetectors.Iban, SecretDetectors.Find("Konto: 61 1090 1014 0000 0712 1981 2874").Single().Kind);
        Assert.Empty(SecretDetectors.Find("IBAN PL61 1090 1014 0000 0712 1981 2875"));
    }

    /// <summary>
    /// Why: PESEL and NIP are Polish personal and tax numbers, each with a check digit; PESEL also
    /// carries a date of birth that has to exist. Eleven or ten digits alone are not enough.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Finds_pesel_and_nip_only_when_their_checksums_are_right()
    {
        Assert.True(SecretDetectors.IsPesel("44051401359"));
        Assert.True(SecretDetectors.IsPesel("02270803624"));
        Assert.False(SecretDetectors.IsPesel("44051401358"));
        Assert.False(SecretDetectors.IsPesel("44053201353"));

        Assert.True(SecretDetectors.IsNip("123-456-32-18"));
        Assert.True(SecretDetectors.IsNip("1234563218"));
        Assert.False(SecretDetectors.IsNip("123-456-32-19"));
        Assert.False(SecretDetectors.IsNip("0000000000"));

        Kind(SecretDetectors.Pesel, "PESEL: 44051401359");
        Kind(SecretDetectors.Nip, "NIP 123-456-32-18");
        Kind(SecretDetectors.Nip, "NIP: 1234563218");
        Assert.Empty(SecretDetectors.Find("PESEL: 44051401358"));

        // Ten bare digits without the label are as likely a timestamp or a phone number.
        Assert.Empty(SecretDetectors.Find("id 1234563218"));
    }

    /// <summary>
    /// Why: ordinary interface text must pass untouched — sentences, addresses of pages, dates and
    /// times, version numbers. A scan that cries wolf on every film is switched off.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Leaves_ordinary_interface_text_alone()
    {
        string[] ordinary =
        [
            "Welcome to the demo",
            "https://example.com/help/getting-started",
            "Saved at 2026-11-09 13:45:12",
            "Version 10.0.102 · build 20261109",
            "PART 4 · FILES AND COMMANDS",
            "frames/step-02-control.png",
            "Kraków, ul. Długa 12/3, 31-147",
            "Total: 1 234 567,89 zł",
        ];

        Assert.All(ordinary, line => Assert.Empty(SecretDetectors.Find(line)));
    }

    /// <summary>
    /// Why: the report must never print a secret whole — not to the console, not to a CI log. The
    /// first and last two characters of a long value, the last two of a shorter one, nothing of a
    /// short one, and nothing of a PESEL or NIP, whose first digits are a date of birth.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_report_never_prints_a_secret_whole()
    {
        Assert.Equal("ja…et (25 chars)", SecretDetectors.Mask("jane.doe@contoso-demo.net"));
        Assert.Equal("…e! (13 chars)", SecretDetectors.Mask("Hunter2-fake!"));
        Assert.Equal("••• (3 chars)", SecretDetectors.Mask("abc"));
        Assert.Equal("••••••• (7 chars)", SecretDetectors.Mask("Tajne12"));
        Assert.Equal("•••••••• (11 chars)", SecretDetectors.Mask("44051401359", SecretDetectors.Pesel));

        var secrets = new[] { "jane.doe@contoso-demo.net", "AKIAIOSFODNN7EXAMPLE", "Hunter2-fake!", "4111 1111 1111 1111" };
        var scan = new SecretScan(new FakeReader([]));
        var (findings, _) = scan.Find([(42_000, ["Signed in as jane.doe@contoso-demo.net", "AWS key AKIAIOSFODNN7EXAMPLE"]), (45_000, ["password: Hunter2-fake!", "Card 4111 1111 1111 1111"])]);
        var lines = new SecretReport("film.mp4", "test", 2, findings, 0).Lines();

        Assert.Equal(4, findings.Count);
        Assert.Contains(lines, l => l.StartsWith("frame 00:42  visible e-mail address: ja…et (25 chars)", StringComparison.Ordinal));
        Assert.All(lines, line => Assert.DoesNotContain(secrets, s => line.Contains(s, StringComparison.Ordinal)));
    }

    /// <summary>
    /// Why: the same address on screen for a minute is one thing to look at, not twenty — reported
    /// once, from the moment it first showed; and what the project allows is let through, counted.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Reports_each_thing_once_from_when_it_first_showed_and_lets_the_allowed_through()
    {
        var scan = new SecretScan(new FakeReader([]), [@"demo@acme\.io", "AKIAIOSFODNN7EXAMPLE"]);
        var (findings, allowed) = scan.Find(
        [
            (0, ["Welcome"]),
            (3_000, ["jane.doe@contoso-demo.net", "demo@acme.io"]),
            (6_000, ["jane.doe@contoso-demo.net", "AKIAIOSFODNN7EXAMPLE"]),
            (9_000, ["jane.doe@contoso-demo.net"]),
        ]);

        var only = Assert.Single(findings);

        Assert.Equal((3_000, 9_000, 2, 3), (only.FirstMs, only.LastMs, only.Frame, only.Frames));
        Assert.Equal(2, allowed);
        Assert.True(scan.Allows("DEMO@ACME.IO"));
        Assert.False(scan.Allows("x-demo@acme.io"));

        var error = Assert.Throws<RenderException>(() => SecretScan.Compile(["demo@(acme"]));

        Assert.Contains("\"encoding.secretScan.allow\" has \"demo@(acme\"", error.Message);
    }

    /// <summary>
    /// Why: the values an editor offers for "encoding.secretScan.mode" must be exactly the ones the
    /// render accepts, and the default the schema states must be what happens without the key: warn.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void The_schema_offers_exactly_the_modes_the_render_accepts()
    {
        var mode = ConfigSchema.Nodes()["encoding.secretScan.mode"];
        var offered = mode.GetProperty("enum").EnumerateArray().Select(e => e.GetString()!).ToList();

        Assert.Equal(["off", "warn", "fail"], offered);
        Assert.All(offered, m => Assert.Equal(m, Scan.Mode(m)));
        Assert.Equal(Scan.Warn, Scan.Mode(new ProjectConfig().Encoding.SecretScan.Mode));
        Assert.Equal("warn", mode.GetProperty("default").GetString());
        Assert.Throws<RenderException>(() => Scan.Mode("strict"));
    }

    /// <summary>
    /// Why: where there is no OCR — Linux, macOS — the scan says "OCR scan unavailable on this OS"
    /// and is not a failure, even when the project asked for "fail": the film is still made, and
    /// the film itself is left exactly where it was.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Without_ocr_the_scan_says_so_and_is_not_a_failure()
    {
        Directory.CreateDirectory(root);

        var film = Path.Combine(root, "film.mp4");
        var output = new StringWriter();

        File.WriteAllText(film, "not really a film");

        await Scan.AfterCutAsync(
            Scan.Fail, new SecretScanEntry { Mode = Scan.Fail }, film, Path.Combine(root, "film.rejected.mp4"), "en", root,
            output, _ => (null, TextReaders.UnavailableOnThisOs));

        Assert.Contains("skipped — OCR scan unavailable on this OS", output.ToString());
        Assert.True(File.Exists(film));

        if (!OperatingSystem.IsWindows())
        {
            Assert.Null(TextReaders.ForThisMachine("en", out var why));
            Assert.Equal(TextReaders.UnavailableOnThisOs, why);
        }
    }

    /// <summary>
    /// Why: doctor says whether cueline scan can read here — the OCR languages Windows has, a warning
    /// when it has none, that another system has no OCR — and never counts it as a thing to sort out:
    /// the scan is opt-in and a film comes out without it.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public void Doctor_says_whether_the_scan_can_read_here_without_making_it_a_fix()
    {
        Assert.Equal("ocr              Windows OCR reads en-US, pl (cueline scan)", Doctor.Ocr(HostOs.Windows, ["en-US", "pl"], "off"));
        Assert.Contains("WARNING — Windows has no OCR language installed", Doctor.Ocr(HostOs.Windows, [], "warn"));
        Assert.Contains("not available on this OS", Doctor.Ocr(HostOs.Linux, null, null));
        Assert.Contains("\"encoding.secretScan.mode\" is \"fail\", so it is skipped after each render", Doctor.Ocr(HostOs.MacOS, null, "fail"));
    }

    /// <summary>
    /// Why: frames are taken at each scene change and at least every few seconds, each with the
    /// moment it shows in the film — the report's "frame 00:42" is only as true as that. "warn"
    /// keeps a film that shows something; "fail" sets it aside so nothing picks it up as finished.
    /// Needs ffmpeg; the text is read by a stand-in, so this runs on any system.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Samples_at_scene_changes_and_every_few_seconds_and_acts_as_the_mode_says()
    {
        Assert.SkipUnless(Runs("ffmpeg"), "ffmpeg is not on this machine.");

        Directory.CreateDirectory(root);

        var film = Path.Combine(root, "film.mp4");

        // Seven seconds of grey, then a cut to white: frames at 0, 3 and 6 by the clock, at the cut, the first after
        // the fade from black and the last.
        await Ffmpeg(
            ["-f", "lavfi", "-i", "color=c=gray:s=320x200:d=7:r=10", "-f", "lavfi", "-i", "color=c=white:s=320x200:d=2:r=10",
             "-filter_complex", "[0][1]concat=n=2:v=1", "-pix_fmt", "yuv420p", film]);

        var reader = new FakeReader(["Signed in as jane.doe@contoso-demo.net"]);
        var report = await new SecretScan(reader).ScanAsync(film, root, Ct);

        Assert.Equal(reader.Read, report.FramesRead);
        Assert.Equal(6, report.FramesRead);
        Assert.Equal(0, report.Findings.Single().FirstMs);
        Assert.InRange(report.Findings.Single().LastMs, 7_000, 8_900);

        var warned = new StringWriter();

        await Scan.AfterCutAsync(Scan.Warn, new SecretScanEntry(), film, Path.Combine(root, "set-aside.mp4"), "en", root, warned, _ => (reader, null));
        Assert.True(File.Exists(film));

        var error = await Assert.ThrowsAsync<RenderException>(() => Scan.AfterCutAsync(
            Scan.Fail, new SecretScanEntry(), film, Path.Combine(root, "set-aside.mp4"), "en", root, new StringWriter(), _ => (reader, null)));

        Assert.False(File.Exists(film));
        Assert.True(File.Exists(Path.Combine(root, "set-aside.mp4")));
        Assert.Contains("visible e-mail address: ja…et (25 chars)", error.Message);
        Assert.DoesNotContain("jane.doe@contoso-demo.net", error.Message);
        Assert.Empty(Directory.GetDirectories(root, "cueline-scan-*"));

        // A reader that breaks costs a "warn" render nothing; under "fail" the unread film is set aside.
        File.Move(Path.Combine(root, "set-aside.mp4"), film);

        await Scan.AfterCutAsync(Scan.Warn, new SecretScanEntry(), film, Path.Combine(root, "set-aside.mp4"), "en", root, new StringWriter(), _ => (new BrokenReader(), null));
        Assert.True(File.Exists(film));

        var broken = await Assert.ThrowsAsync<RenderException>(() => Scan.AfterCutAsync(
            Scan.Fail, new SecretScanEntry(), film, Path.Combine(root, "set-aside.mp4"), "en", root, new StringWriter(), _ => (new BrokenReader(), null)));

        Assert.Contains("could not be scanned", broken.Message);
        Assert.False(File.Exists(film));
    }

    /// <summary>
    /// Why: the one claim no stand-in can settle — that Windows' own OCR, loaded the way the tool loads
    /// it, reads text rendered into a picture well enough to find an address in it. Windows only, and
    /// only where Windows has an OCR language.
    /// This test must not be changed without the owner's consent.
    /// </summary>
    [Fact]
    public async Task Windows_ocr_reads_text_rendered_into_a_picture()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Windows' OCR exists only on Windows.");
        // A tool without its ocr/ folder is the packaging failure this test is for: never skipped.
        Assert.True(
            File.Exists(Path.Combine(AppContext.BaseDirectory, TextReaders.Folder, TextReaders.AssemblyName + ".dll")),
            "The Windows OCR assembly is not in the ocr/ folder beside the tool.");
        Assert.NotNull(TextReaders.Languages());
        Assert.SkipWhen(TextReaders.Languages() is { Count: 0 }, "Windows has no OCR language installed here.");

        Directory.CreateDirectory(root);

        var picture = Path.Combine(root, "text.png");
        var draw = Process.Start(new ProcessStartInfo("powershell.exe")
        {
            ArgumentList =
            {
                "-NoProfile", "-NonInteractive", "-Command",
                "Add-Type -AssemblyName System.Drawing; " +
                "$b = New-Object Drawing.Bitmap 1400, 240; $g = [Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::White); " +
                "$g.TextRenderingHint = 'AntiAliasGridFit'; $f = New-Object Drawing.Font 'Arial', 30; " +
                "$g.DrawString('Signed in as jane.doe@contoso-demo.net', $f, [Drawing.Brushes]::Black, 20, 30); " +
                "$g.DrawString('Welcome to the demo', $f, [Drawing.Brushes]::Black, 20, 130); " +
                $"$b.Save('{picture.Replace("'", "''", StringComparison.Ordinal)}', [Drawing.Imaging.ImageFormat]::Png)",
            },
            UseShellExecute = false,
        })!;

        await draw.WaitForExitAsync(Ct);

        Assert.True(File.Exists(picture), "PowerShell did not draw the picture.");

        var reader = TextReaders.ForThisMachine("en", out var why);

        Assert.True(reader is not null, why);

        var lines = await reader.ReadLinesAsync(picture, Ct);

        Assert.Contains(lines, l => l.Contains("Welcome to the demo", StringComparison.Ordinal));
        Assert.Contains(lines.SelectMany(SecretDetectors.Find), m => m.Kind == SecretDetectors.Email && m.Value == "jane.doe@contoso-demo.net");
    }

    private static void Kind(string kind, string line)
        => Assert.Contains(SecretDetectors.Find(line), m => m.Kind == kind);

    private static bool Runs(string tool)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(tool, "-version") { RedirectStandardOutput = true, UseShellExecute = false })!;

            process.StandardOutput.ReadToEnd();
            process.WaitForExit();

            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return false;
        }
    }

    private static readonly string[] Quiet = ["-hide_banner", "-v", "error", "-y"];

    private static async Task Ffmpeg(IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo("ffmpeg") { UseShellExecute = false, RedirectStandardError = true };

        foreach (var argument in Quiet.Concat(arguments))
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var error = await process.StandardError.ReadToEndAsync(Ct);

        await process.WaitForExitAsync(Ct);
        Assert.True(process.ExitCode == 0, error);
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
            Directory.Delete(root, recursive: true);
    }

    /// <summary>Fails the way a WinRT call does.</summary>
    private sealed class BrokenReader : ITextReader
    {
        public string Name => "a broken reader";

        public Task<IReadOnlyList<string>> ReadLinesAsync(string imagePath, CancellationToken cancellationToken)
            => throw new System.Runtime.InteropServices.COMException("The component cannot be found.");
    }

    /// <summary>Reads the same lines off every picture, and counts the pictures.</summary>
    private sealed class FakeReader(IReadOnlyList<string> lines) : ITextReader
    {
        public int Read { get; private set; }

        public string Name => "a stand-in";

        public Task<IReadOnlyList<string>> ReadLinesAsync(string imagePath, CancellationToken cancellationToken)
        {
            Assert.True(File.Exists(imagePath));
            Read++;

            return Task.FromResult(lines);
        }
    }
}
