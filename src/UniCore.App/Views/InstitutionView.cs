#if WINDOWS
using NativeMarshal = global::System.Runtime.InteropServices.Marshal;
using Imaging = global::Windows.Graphics.Imaging;
#endif
using Microsoft.Extensions.DependencyInjection;
using UniCore.App.Services.Api;

namespace UniCore.App.Views;

internal sealed record InstitutionProfile(string Name, string ShortName, string Address, string Phone,
    string Email, string Website, string Session, string Logo, Guid Version)
{
    internal const string Route = "api/institution/";
    internal static IAuthenticatedApiClient Client(VisualElement view) =>
        view.Handler!.MauiContext!.Services.GetRequiredService<IAuthenticatedApiClient>();

    internal static async Task<string> Header(VisualElement view)
    {
        var profile = await Client(view).GetAsync<InstitutionProfile>(Route);
        if (view.Window == null) throw new InvalidOperationException();
        return profile.Html();
    }

    internal string Html()
    {
        static string H(string text) => System.Net.WebUtility.HtmlEncode(text);
        var name = Name + (ShortName.Length == 0 ? "" : $" ({ShortName})");
        var contact = string.Join(" · ", new[] { Phone, Email, Website }.Where(x => !string.IsNullOrWhiteSpace(x)));
        var lines = new[] { Address, contact, Session.Length == 0 ? "" : "Current session " + Session };
        var details = string.Join("<br>", lines.Where(x => x.Length > 0).Select(H));
        var image = Logo.Length == 0 ? "" : $"<img alt='Logo' style='width:54px;height:54px;object-fit:contain' src='data:image/png;base64,{H(Logo)}'>";
        return $"<div style='display:flex;align-items:center;gap:14px;letter-spacing:normal'>{image}<div style='min-width:0;font-size:20px'>{H(name)}<div style='font-size:12px;font-weight:400;color:#43536a'>{details}</div></div></div>";
    }
}

internal sealed class InstitutionView : ContentView
{
    private readonly VerticalStackLayout body = new() { Padding = 16, Spacing = 9 };
    private readonly Label status = new() { FontSize = 14 };
    private readonly Image logo = new() { HeightRequest = 72, WidthRequest = 90, HorizontalOptions = LayoutOptions.Start };
    private readonly List<Entry> fields = new();
    private readonly bool edit;
    private string png = "";
    private Guid version;
    private bool ready;
    private bool busy;

    private readonly Action<string> applied;
    internal InstitutionView(bool edit, Action<string> applied)
    {
        this.edit = edit;
        this.applied = applied;
        var actions = new HorizontalStackLayout { Spacing = 8 };
        Button ActionButton(string text, Func<Task> action)
        {
            var button = new Button { Text = text, CornerRadius = 8 };
            button.Clicked += async (_, _) => await Run(action, text);
            return button;
        }
        actions.Children.Add(ActionButton("Reload", LoadProfile));
        if (edit) actions.Children.Add(ActionButton("Save changes", SaveProfile));
        var top = new VerticalStackLayout { Spacing = 6, Padding = 12 };
        top.Children.Add(new Label { Text = "Institution settings", FontSize = 22, FontAttributes = FontAttributes.Bold });
        top.Children.Add(new Label { Text = edit ? "Changes apply to newly generated documents for all users." : "Only a SuperAdmin can change these details." });
        top.Children.Add(actions);
        top.Children.Add(status);
        body.Children.Add(logo);
        if (edit)
        {
            body.Children.Add(new Label { Text = "On Windows, choose a PNG or JPEG up to 10 MB. Large images resize automatically." });
            var controls = new HorizontalStackLayout { Spacing = 8 };
            controls.Children.Add(ActionButton("Choose logo", Pick));
            controls.Children.Add(ActionButton("Remove logo", () => { SetLogo(""); status.Text = "Logo cleared. Select Save changes."; return Task.CompletedTask; }));
            body.Children.Add(controls);
#if WINDOWS
            pathBox.Text = "";
            body.Children.Add(pathBox);
            var import = ActionButton("Load from path", ImportPath);
            import.HorizontalOptions = LayoutOptions.Start;
            body.Children.Add(import);
#endif
        }
        foreach (var (label,max) in new[] { ("Institution name (required)",100), ("Short name",24),
            ("Address",160), ("Phone",32), ("Email",100), ("Website including https://",120), ("Current academic session",30) })
        {
            body.Children.Add(new Label { Text = label, FontAttributes = FontAttributes.Bold });
            var field = new Entry { MaxLength = max, IsReadOnly = !edit };
            fields.Add(field);
            body.Children.Add(field);
        }
        var grid = new Grid { RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Star } } };
        grid.Add(top,0,0);
        grid.Add(new ScrollView { Content = body },0,1);
        Content = grid;
        Loaded += async (_, _) => { if (!ready) await Run(LoadProfile, "Reload"); };
    }

    private async Task Run(Func<Task> action, string operation)
    {
        if (busy) return;
        busy = true;
        body.IsEnabled = false;
        status.Text = "";
        try { await action(); }
        catch (ApiException ex)
        {
            status.Text = operation + " failed. " + (ex.StatusCode switch
            {
                System.Net.HttpStatusCode.Conflict => "Another save changed this profile. Reload before editing.",
                System.Net.HttpStatusCode.BadRequest => "Check email, website and logo format.",
                System.Net.HttpStatusCode.Unauthorized => "Please sign in again.",
                System.Net.HttpStatusCode.Forbidden => "SuperAdmin access required.",
                _ => ex.Message
            });
        }
        catch (Exception ex)
        {
            var hint = operation == "Choose logo" ? "Try Load from path." :
                operation == "Load from path" ? "Check local file access and image format." : "Reload and try again.";
            status.Text = $"{operation} failed ({ex.GetType().Name}, 0x{ex.HResult:X8}). {hint}";
        }
        finally { busy = false; body.IsEnabled = ready; }
    }

    private void SetLogo(string value)
    {
        png = value;
        logo.Source = null;
        logo.IsVisible = png.Length > 0;
        logo.Source = png.Length == 0 ? null : ImageSource.FromStream(() => new MemoryStream(Convert.FromBase64String(value)));
    }

    private readonly Entry pathBox = new() { Placeholder = "Or paste a local PNG or JPEG file path" };

#if WINDOWS
    // Unicode common dialog. Keep all unmanaged buffers alive until the dialog closes.
    private static class LogoDialog
    {
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct OpenFile
        {
            public uint Size;
            public IntPtr Owner, Instance, Filter, CustomFilter;
            public uint MaxCustomFilter, FilterIndex;
            public IntPtr File;
            public uint MaxFile;
            public IntPtr FileTitle;
            public uint MaxTitle;
            public IntPtr InitialDir, Title;
            public uint Flags;
            public ushort FileOffset, ExtensionOffset;
            public IntPtr DefaultExtension, CustomData, Hook, Template, Reserved;
            public uint ReservedValue, FlagsEx;
        }

        [System.Runtime.InteropServices.DllImport("comdlg32.dll", ExactSpelling = true)]
        private static extern int GetOpenFileNameW(ref OpenFile dialog);

        [System.Runtime.InteropServices.DllImport("comdlg32.dll", ExactSpelling = true)]
        private static extern uint CommDlgExtendedError();

        internal static string? Select(IntPtr owner)
        {
            var dialog = new OpenFile
            {
                Size = (uint)NativeMarshal.SizeOf<OpenFile>(),
                Owner = owner, FilterIndex = 1, MaxFile = 32768,
                // Explorer UI, existing file and path, hide read-only, preserve working directory, no recent files.
                Flags = 0x00080000 | 0x1000 | 0x0800 | 0x4 | 0x8 | 0x02000000
            };
            try
            {
                dialog.File = NativeMarshal.AllocHGlobal(checked((int)dialog.MaxFile * 2));
                NativeMarshal.WriteInt16(dialog.File, 0);
                dialog.Title = NativeMarshal.StringToHGlobalUni("Choose institution logo");
                dialog.Filter = NativeMarshal.StringToHGlobalUni("PNG or JPEG images\0*.png;*.jpg;*.jpeg\0\0");
                var sample = Environment.GetEnvironmentVariable("UNICORE_TEST_LOGO");
                if (File.Exists(sample))
                    dialog.InitialDir = NativeMarshal.StringToHGlobalUni(Path.GetDirectoryName(sample));
                if (GetOpenFileNameW(ref dialog) != 0)
                    return NativeMarshal.PtrToStringUni(dialog.File);
                var code = CommDlgExtendedError();
                if (code == 0) return null;
                throw new IOException($"Windows file dialog error 0x{code:X8}.");
            }
            finally
            {
                NativeMarshal.FreeHGlobal(dialog.File);
                NativeMarshal.FreeHGlobal(dialog.Filter);
                NativeMarshal.FreeHGlobal(dialog.Title);
                NativeMarshal.FreeHGlobal(dialog.InitialDir);
            }
        }
    }
#endif

    private async Task Pick()
    {
#if WINDOWS
        if (Window?.Handler?.PlatformView is not Microsoft.UI.Xaml.Window owner)
            throw new InvalidOperationException();
        string? selected;
        try
        {
            selected = LogoDialog.Select(global::WinRT.Interop.WindowNative.GetWindowHandle(owner));
        }
        catch (IOException error) { status.Text = error.Message; return; }
        if (string.IsNullOrWhiteSpace(selected))
        { status.Text = "Selection cancelled. Current logo kept."; return; }
        pathBox.Text = selected;
        try { await ImportPath(); }
        catch (Exception ex)
        {
            status.Text = $"Image import failed after selection ({ex.GetType().Name}, 0x{ex.HResult:X8}). Try a local PNG or JPEG.";
        }
#else
        var file = await FilePicker.Default.PickAsync(new PickOptions { FileTypes = FilePickerFileType.Images });
        if (file == null) return;
        await using var stream = await file.OpenReadAsync();
        var bytes = new byte[131073];
        var count = await stream.ReadAtLeastAsync(bytes,bytes.Length,throwOnEndOfStream:false);
        if (count is < 45 or > 131072 || Convert.ToHexString(bytes,0,8) != "89504E470D0A1A0A")
        { status.Text = "Choose a PNG up to 128 KB."; return; }
        SetLogo(Convert.ToBase64String(bytes,0,count));
        status.Text = "Logo selected. Select Save changes.";
#endif
    }

#if WINDOWS
    private async Task ImportPath()
    {
        var path = (pathBox.Text ?? "").Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path) || path.Length < 3 || path[1] != ':' ||
            Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg") || !File.Exists(path))
        { status.Text = "Enter an existing local PNG or JPEG path, including its drive letter."; return; }
        if (new FileInfo(path).Length is <= 0 or > 10485760)
        { status.Text = "Select a nonempty image up to 10 MB."; return; }
        var file = await global::Windows.Storage.StorageFile.GetFileFromPathAsync(path);
        using var input = await file.OpenReadAsync();
        var decoder = await Imaging.BitmapDecoder.CreateAsync(input);
        if (decoder.DecoderInformation.CodecId != Imaging.BitmapDecoder.PngDecoderId &&
            decoder.DecoderInformation.CodecId != Imaging.BitmapDecoder.JpegDecoderId)
        { status.Text = "Only PNG and JPEG images are supported."; return; }
        if ((long)decoder.PixelWidth * decoder.PixelHeight > 25000000 || decoder.FrameCount != 1)
        { status.Text = "Choose a single image under 25 megapixels."; return; }
        foreach (var edge in new[] { 320, 224, 160 })
        {
            double scale = Math.Min(1d, (double)edge / Math.Max(decoder.OrientedPixelWidth,decoder.OrientedPixelHeight));
            uint width = (uint)Math.Max(1, Math.Round(decoder.OrientedPixelWidth * scale));
            uint height = (uint)Math.Max(1, Math.Round(decoder.OrientedPixelHeight * scale));
            var transform = new Imaging.BitmapTransform { ScaledWidth=width, ScaledHeight=height,
                InterpolationMode=Imaging.BitmapInterpolationMode.Fant };
            using var bitmap = await decoder.GetSoftwareBitmapAsync(Imaging.BitmapPixelFormat.Bgra8,
                Imaging.BitmapAlphaMode.Premultiplied, transform, Imaging.ExifOrientationMode.RespectExifOrientation,
                Imaging.ColorManagementMode.ColorManageToSRgb);
            using var output = new global::Windows.Storage.Streams.InMemoryRandomAccessStream();
            var encoder = await Imaging.BitmapEncoder.CreateAsync(Imaging.BitmapEncoder.PngEncoderId,output);
            encoder.SetSoftwareBitmap(bitmap);
            await encoder.FlushAsync();
            if (output.Size > 131072) continue;
            using var reader = new global::Windows.Storage.Streams.DataReader(output.GetInputStreamAt(0));
            var length = (uint)output.Size;
            if (await reader.LoadAsync(length) != length) throw new IOException();
            var bytes = new byte[length];
            reader.ReadBytes(bytes);
            SetLogo(Convert.ToBase64String(bytes));
            status.Text = $"Preview ready ({bitmap.PixelWidth} x {bitmap.PixelHeight}). Select Save changes.";
            return;
        }
        status.Text = "Unable to compress this image to 128 KB. Try a smaller image.";
    }
#endif

    private async Task LoadProfile()
    {
        var p = await InstitutionProfile.Client(this).GetAsync<InstitutionProfile>(InstitutionProfile.Route);
        var values = new[] { p.Name,p.ShortName,p.Address,p.Phone,p.Email,p.Website,p.Session };
        for (var i=0; i<fields.Count; i++) fields[i].Text = values[i];
        version = p.Version;
        SetLogo(p.Logo);
        applied(p.Logo);
        ready = true;
        status.Text = "Institution profile loaded.";
    }

    private async Task SaveProfile()
    {
        if (!ready || !edit) return;
        var v = fields.Select(f => f.Text?.Trim() ?? "").ToArray();
        if (v[0].Length == 0) { status.Text = "Enter the institution name."; return; }
        if (Window?.Page is not Page page || !await page.DisplayAlertAsync("Save institution profile?",v[0],"Save","Cancel")) return;
        var request = new InstitutionProfile(v[0],v[1],v[2],v[3],v[4],v[5],v[6],png,version);
        var saved = await InstitutionProfile.Client(this).PostAsync<InstitutionProfile>(InstitutionProfile.Route,request);
        version = saved.Version;
        var confirmed = await InstitutionProfile.Client(this).GetAsync<InstitutionProfile>(InstitutionProfile.Route);
        if (confirmed != saved || confirmed.Logo != request.Logo)
        {
            status.Text = "Saved profile differs from the requested changes. Reload to check.";
            return;
        }
        SetLogo(confirmed.Logo);
        applied(confirmed.Logo);
        status.Text = "Institution profile saved.";
    }
}
