using System.Globalization;
using System.Net;
using UniCore.App.Services.Users;

namespace UniCore.App.Views.Students;

internal sealed class TranscriptPreview : ContentPage
{
    internal TranscriptPreview(TranscriptData data, string institutionHeader)
    {
        var view = new Microsoft.Maui.Controls.WebView();
        var close = new Button { Text = "Close", CornerRadius = 8 };
        close.Clicked += async (_, _) => await Navigation.PopModalAsync();
        var save = new Button { Text = "Save PDF", CornerRadius = 8, IsEnabled = false,
            BackgroundColor = Color.FromArgb("#2563EB"), TextColor = Colors.White };
        var status = new Label { Text = "Preparing transcript...", VerticalOptions = LayoutOptions.Center };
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
            status.Text = save.IsEnabled ? "Academic transcript" : "Transcript preview failed.";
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
                var dir = Path.Combine(docs, "UniCore", "Transcripts");
                Directory.CreateDirectory(dir);
                temp = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".pdf");
                if (!await core.PrintToPdfAsync(temp, null)) throw new IOException();
                var bytes = await File.ReadAllBytesAsync(temp);
                if (bytes.Length < 500 || System.Text.Encoding.ASCII.GetString(bytes, 0, 5) != "%PDF-") throw new IOException();
                var path = Path.Combine(dir, $"Transcript-{Guid.NewGuid():N}.pdf");
                File.Move(temp, path);
                temp = null;
                status.Text = "Saved in Documents / UniCore / Transcripts";
                if (await DisplayAlertAsync("Transcript saved", path, "Open", "Close"))
                    await Launcher.Default.OpenAsync(new OpenFileRequest("Academic transcript", new ReadOnlyFile(path)));
            }
            catch (Exception) { await DisplayAlertAsync("Transcript", "Check the Transcripts folder, write permissions and WebView2 runtime.", "OK"); }
            finally
            {
                if (temp != null) { try { File.Delete(temp); } catch (Exception) { } }
                save.IsEnabled = close.IsEnabled = true;
            }
        };
#else
        save.IsVisible = false;
#endif
        static string H(string? value) => WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(value) ? "—" : value);
        static string Number(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        static string Points(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture);
        static string Average(StudentAverage value) => $"{Points(value.Average)} / {Number(value.Scale)}";
        var test = Environment.GetEnvironmentVariable("UNICORE_TRANSCRIPT_DEMO") == "1" ? "TEST COPY · " : "";
        var summary = data.Progress;
        var cumulative = summary.Cumulative is { } cg
            ? $"CGPA through semester {summary.Through} · {Average(cg)} · {Number(cg.Earned)} of {Number(cg.Attempted)} credits earned"
            : "CGPA pending · Requires consecutive complete semesters from semester 1 on the same scale.";
        var blocks = new System.Text.StringBuilder();
        foreach (var term in summary.Terms.OrderBy(t => t.Semester))
        {
            var gpa = term.Gpa is { } avg ? $"GPA {Average(avg)} · {Number(avg.Earned)}/{Number(avg.Attempted)} credits earned" : "GPA unavailable";
            blocks.Append($"<section><h2>Semester {term.Semester} · {H(term.State)}</h2><div>{gpa}</div>");
            if (term.Required > 0)
            {
                blocks.Append("<table><thead><tr><th>Course</th><th>Credits</th><th>Grade</th><th>Point</th><th>Outcome</th></tr></thead><tbody>");
                foreach (var c in data.Courses.Where(c => c.Semester == term.Semester))
                {
                    var mark = c.Count == 1 ? H(c.Letter) : "—";
                    var point = c.Count == 1 && c.Point.HasValue ? Points(c.Point.Value) : "—";
                    var outcome = c.Count switch { 0 => "Pending", 1 => c.Passed switch { true => "Pass", false => "Fail", _ => "Review" }, _ => "Review" };
                    blocks.Append($"<tr><td><b>{H(c.Code)}</b> &nbsp; {H(c.Name)}</td><td>{Number(c.Credits)}</td><td>{mark}</td><td>{point}</td><td>{outcome}</td></tr>");
                }
                blocks.Append("</tbody></table>");
            }
            blocks.Append("</section>");
        }
        view.Source = new HtmlWebViewSource { Html = $$"""
            <!doctype html><html><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; img-src data:">
            <style>
            @page { size:A4; margin:15mm }
            body{font:14px/1.4 'Segoe UI',sans-serif;color:#172b45;margin:24px auto;max-width:830px;overflow-wrap:anywhere}
            header{border-top:5px solid #204bad;padding-top:12px;font-weight:700;letter-spacing:1px;color:#204bad}
            h1{margin:10px 0;font-size:27px}h2{font-size:17px;margin:0 0 4px;color:#1645ae}
            article{border-left:4px solid #204bad;padding:6px 12px;font-weight:600}
            section{margin:20px 0;break-inside:avoid}table{width:100%;border-collapse:collapse;margin-top:8px}
            td,th{border-bottom:1px solid #ccd6e5;text-align:right;padding:6px 4px}
            th:first-child,td:first-child{text-align:left;width:52%}tr{break-inside:avoid}
            p{color:#455773} @media print{body{margin:0;font-size:10pt} }
            </style></head><body>
            <header>{{institutionHeader}}<div style="font-size:12px;margin-top:8px">{{test}}UNOFFICIAL STUDENT COPY</div></header><h1>Academic transcript preview</h1>
            <b>{{H(data.Name)}} · {{H(data.StudentNumber)}}</b><br>{{H(data.Program)}} · {{H(data.Department)}}<br>
            Batch {{H(data.Batch)}} &nbsp; / &nbsp; Session {{H(data.AcademicSession)}}
            <p>Current active credit courses through the current semester. A single published exam may be non-final.
            Missing results are pending. Multiple results require review. GPA and CGPA are estimates.</p>
            <article>{{H(cumulative)}}</article>{{blocks.ToString()}}
            <p>Generated {{DateTime.UtcNow.ToString("dd MMM yyyy HH:mm", CultureInfo.InvariantCulture)}} UTC · Contact the registrar for a certified record.</p>
            </body></html>
            """ };
    }
}
