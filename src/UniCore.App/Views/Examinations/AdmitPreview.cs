using System.Globalization;
using System.Net;


namespace UniCore.App.Views.Examinations;

internal sealed class AdmitPreview : ContentPage
{
    internal AdmitPreview(ExaminationWorkspace.Card card, string time, string venue, string institutionHeader)
    {
        var view = new Microsoft.Maui.Controls.WebView();
        var close = new Button { Text = "Close", CornerRadius = 8 };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var save = new Button { Text = "Save PDF", CornerRadius = 8, IsEnabled = false,
            BackgroundColor = Color.FromArgb("#2563EB"), TextColor = Colors.White };
        var status = new Label { Text = "Preparing admit card...", VerticalOptions = LayoutOptions.Center };
        var bar = new Grid { ColumnSpacing = 10, ColumnDefinitions = {
            new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto },
            new ColumnDefinition { Width = GridLength.Auto } } };
        bar.Add(status, 0, 0);
        bar.Add(save, 1, 0);
        bar.Add(close, 2, 0);
        var grid = new Grid { Padding = 14, RowSpacing = 10, RowDefinitions = {
            new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = GridLength.Star } } };
        grid.Add(bar, 0, 0);
        grid.Add(view, 0, 1);
        Content = grid;
        view.Navigated += (_, e) =>
        {
#if WINDOWS
            save.IsEnabled = e.Result == WebNavigationResult.Success;
            status.Text = save.IsEnabled ? "Examination admit card" : "Admit card preview failed.";
#else
            status.Text = "PDF export is available on Windows.";
#endif
        };
#if WINDOWS
        save.Clicked += async (_, _) =>
        {
            save.IsEnabled = close.IsEnabled = false;
            string? temp = null;
            try
            {
                if (view.Handler?.PlatformView is not Microsoft.UI.Xaml.Controls.WebView2 native ||
                    native.CoreWebView2 is not { } core) throw new InvalidOperationException();
                var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (string.IsNullOrWhiteSpace(docs)) throw new IOException();
                var dir = Path.Combine(docs, "UniCore", "AdmitCards");
                Directory.CreateDirectory(dir);
                temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pdf");
                if (!await core.PrintToPdfAsync(temp, null)) throw new IOException();
                var bytes = await File.ReadAllBytesAsync(temp);
                if (bytes.Length < 500 || System.Text.Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-") throw new IOException();
                var path = Path.Combine(dir, $"Admit-{card.Id:N}-{Guid.NewGuid():N}.pdf");
                File.Move(temp, path);
                temp = null;
                status.Text = "Saved in Documents / UniCore / AdmitCards";
                if (await DisplayAlertAsync("Admit card saved", path, "Open", "Close"))
                    await Launcher.Default.OpenAsync(new OpenFileRequest("Examination admit card", new ReadOnlyFile(path)));
            }
            catch (Exception) { await DisplayAlertAsync("Admit card", "Check the AdmitCards folder, write permissions and WebView2 runtime.", "OK"); }
            finally
            {
                if (temp != null) { try { File.Delete(temp); } catch (Exception) { } }
                save.IsEnabled = close.IsEnabled = true;
            }
        };
#else
        save.IsVisible = false;
#endif
        static string H(string s) => WebUtility.HtmlEncode(s);
        var tag = Environment.GetEnvironmentVariable("UNICORE_ADMIT_DEMO") == "1" ? "TEST COPY · " : "";
        view.Source = new HtmlWebViewSource { Html = $$"""
            <!doctype html><html><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:">
            <style>
            @page { size:A4; margin:18mm }
            body{font:15px 'Segoe UI',sans-serif;color:#14233d;margin:24px auto;max-width:710px;padding:0 12px;overflow-wrap:anywhere}
            header{border-top:6px solid #2248ae;padding-top:20px;font-weight:700;font-size:24px;color:#2248ae}
            h1{margin:28px 0 6px;font-size:32px}small{color:#485974;letter-spacing:1px}
            table{width:100%;border-collapse:collapse;margin:28px 0;table-layout:fixed}
            td,th{text-align:left;padding:12px 0;border-bottom:1px solid #dce3ed}
            th{color:#485974;width:34%;font-weight:500}strong{color:#1645ae;font-size:24px}
            footer{border-top:1px solid #aebdd2;margin-top:36px;padding-top:14px;color:#475569;font-size:12px}
            @media print{body{margin:0;padding:0}tr{break-inside:avoid} }
            </style></head><body>
            <header>{{institutionHeader}}</header><h1>Examination admit card</h1>
            <small>{{tag}}MANUAL AUTHORIZATION REQUIRED</small>
            <table>
            <tr><th>Student</th><td>{{H(card.FullName)}} &nbsp; / &nbsp; {{H(card.StudentNumber)}}</td></tr>
            <tr><th>Batch</th><td>{{H(card.Batch)}}</td></tr>
            <tr><th>Examination</th><td>{{H(card.Title)}}</td></tr>
            <tr><th>Course</th><td>{{H(card.CourseCode)}} &nbsp; {{H(card.CourseName)}}</td></tr>
            <tr><th>Date</th><td>{{card.ExamDate.ToString("dd MMMM yyyy", CultureInfo.InvariantCulture)}}</td></tr>
            <tr><th>Time</th><td>{{H(time.Length == 0 ? "________________" : time)}}</td></tr>
            <tr><th>Venue</th><td>{{H(venue.Length == 0 ? "________________" : venue)}}</td></tr>
            </table>
            <div style="display:flex;align-items:end;justify-content:space-between;break-inside:avoid">
            <div style="border:1px dashed #64748b;width:105px;line-height:125px;text-align:center">Photo</div>
            <div style="border-top:1px solid;padding:8px">Student signature</div>
            <div style="border-top:1px solid;padding:8px">Authorizing signature</div></div>
            <footer>Valid only with an authorized signature. Exam ID &nbsp; {{card.Id}}</footer>
            </body></html>
            """ };
    }
}
